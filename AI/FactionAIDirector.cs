using System.Collections;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

public class FactionAIDirector : MonoBehaviour
{
    public static FactionAIDirector Instance;

    private System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<string>> _turnActionHistory = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<string>>();

    [Header("AI 战术大脑配置")]
    public int beamWidth = 15;

    public int maxDepth = 2;
    private AIEvaluationConfig aiEvaluationConfig;
    public AIEvaluationConfigSO aiEvaluationConfigSO;

    private Coroutine _hiveMindRoutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    public void StartFactionTurn(FixedList512Bytes<int> activeBlockIDs)
    {
        if (_hiveMindRoutine != null) StopCoroutine(_hiveMindRoutine);
        _hiveMindRoutine = StartCoroutine(HiveMindRoutine(activeBlockIDs));
    }

    private IEnumerator HiveMindRoutine(FixedList512Bytes<int> activeBlockIDs)
    {
        if (AIEvaluationConfigRegistry.AIConfigMap.TryGetValue(aiEvaluationConfigSO.configID, out AIEvaluationConfig config))
        {
            aiEvaluationConfig = config;
        }
        else
        {
            UnityEngine.Debug.LogError($"<color=red>[配置错误]</color> 无法在 AIEvaluationConfigRegistry 中找到 {aiEvaluationConfigSO} 的配置，使用默认配置代替！");
            aiEvaluationConfig = new AIEvaluationConfig();
        }

        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
            );

        UnityEngine.Debug.LogError($"<color=cyan>[蜂巢主脑启航]</color> 阵营同动池接管完成，进入异步多核超算模式...");

        AIBattleStatePool.Instance.ResetArena();

        while (true)
        {
            if (TurnManager.Instance.currentState == GameState.Exploration)
            {
                yield break;
            }

            bool hasAnyoneCanAct = false;
            string debugStatusStr = "";

            for (int i = 0; i < activeBlockIDs.Length; i++)
            {
                int id = activeBlockIDs[i];

                if (!TurnManager.Instance.RealBattleState.IsValidBattleID(id)) { continue; }

                UnitState uState = TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(id);
                Unit avatar = TurnManager.Instance.GetAvatarByBattleID(id);
                string uName = avatar != null ? avatar.unitName : $"Unknown_{id}";

                debugStatusStr += $"[{uName} -> 空:{uState.IsEmpty} 死:{uState.isDead} 激活:{uState.isTurnActive} 失能:{UnitFactProcessor.HasTag(in uState, UnitFactTag.Incapacitated, in UnitFactRegistry.GlobalFactDataMap)}] ";

                if (!uState.IsEmpty &&
                    !uState.isDead &&
                    uState.isTurnActive &&
                    !UnitFactProcessor.HasTag(in uState, UnitFactTag.Incapacitated, in UnitFactRegistry.GlobalFactDataMap))
                {
                    hasAnyoneCanAct = true;
                }
            }

            UnityEngine.Debug.LogError($"<color=magenta>[AI死循环排查]</color> 循环触发! " +
                $"当前全局状态: {TurnManager.Instance.currentState} | " +
                $"当前池内状态 -> {debugStatusStr}");

            if (!hasAnyoneCanAct)
            {
                UnityEngine.Debug.LogError($"<color=green>[蜂巢主脑]</color> 当前阵营所有单位 AP 耗尽或死亡，交出指挥权。");

                Unit focusUnit = TurnManager.Instance.currentUnit;
                if (focusUnit != null) TurnManager.Instance.EndTurn(focusUnit, false);

                yield break;
            }

            SharedGridData currentGridData = GridPositionProcessor.CachedSharedData;
            SharedItemDB currentItemDB = RuntimeItemManager.ItemDB;
            NativeHashMap<int, UnitFactData> currentFactMap = UnitFactRegistry.GlobalFactDataMap;
            NativeArray<SurfaceData> currentSurfaceLookup = SurfaceRegistry.SurfaceLookup;

            UnitFaction aiFaction = TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(activeBlockIDs[0]).faction;

            NativeList<AINode> currentBeam = new NativeList<AINode>(Allocator.Persistent);
            NativeList<AINode> terminalNodes = new NativeList<AINode>(Allocator.Persistent);

            BattleState rootState = AIBattleStatePool.Instance.RentShell();
            TurnManager.Instance.RealBattleState.CopyTo(ref rootState, true);

            AINode rootNode = new AINode
            {
                state = rootState,
                score = AIBoardEvaluator.GetAdvantageScore(TurnManager.Instance.RealBattleState, aiFaction, in currentFactMap, in currentItemDB, in aiEvaluationConfig),
                actionHistory = new FixedList512Bytes<ActionPayload>(),
                isTerminal = false
            };
            currentBeam.Add(rootNode);

            int depth = 0;
            float startTime = Time.realtimeSinceStartup;
            AITelemetry telemetry = new AITelemetry();

            while (currentBeam.Length > 0 && depth < maxDepth)
            {
                depth++;
                telemetry.MaxDepthReached = depth;

                Stopwatch phaseTimer = new Stopwatch();

                phaseTimer.Restart();
                NativeStream actionStream = new NativeStream(currentBeam.Length, Allocator.Persistent);

                JobHandle gatherHandle = ScheduleGatherJob(currentBeam, currentGridData, currentItemDB, currentSurfaceLookup, currentFactMap, actionStream.AsWriter());

                while (!gatherHandle.IsCompleted) yield return null;
                gatherHandle.Complete();

                long timeGather = phaseTimer.ElapsedMilliseconds;

                phaseTimer.Restart();
                NativeList<ActionPayload> flatActions = new NativeList<ActionPayload>(Allocator.Persistent);
                NativeList<int> actionParentIndices = new NativeList<int>(Allocator.Persistent);

                NativeStream.Reader reader = actionStream.AsReader();
                for (int i = 0; i < currentBeam.Length; i++)
                {
                    int count = reader.BeginForEachIndex(i);

                    if (count == 0)
                    {
                        AINode tempNode = currentBeam[i];
                        tempNode.isTerminal = true;
                        currentBeam[i] = tempNode;
                        terminalNodes.Add(tempNode);
                    }
                    for (int j = 0; j < count; j++)
                    {
                        flatActions.Add(reader.Read<ActionPayload>());
                        actionParentIndices.Add(i);
                    }
                    reader.EndForEachIndex();
                }
                actionStream.Dispose();

                long timeStream = phaseTimer.ElapsedMilliseconds;

                if (depth == 1) telemetry.InitialValidActions = flatActions.Length;
                telemetry.TotalEvaluatedNodes += flatActions.Length;

                if (flatActions.Length == 0)
                {
                    flatActions.Dispose();
                    actionParentIndices.Dispose();
                    break;
                }

                phaseTimer.Restart();

                NativeArray<AINode> outputNodes = new NativeArray<AINode>(flatActions.Length, Allocator.Persistent);

                for (int i = 0; i < outputNodes.Length; i++)
                {
                    AINode node = outputNodes[i];
                    node.state = AIBattleStatePool.Instance.RentShell(); outputNodes[i] = node;
                }

                long timeRentShell = phaseTimer.ElapsedMilliseconds;

                NativeArray<long> telemetryTicks = new NativeArray<long>(flatActions.Length * 4, Allocator.Persistent);

                phaseTimer.Restart();
                JobHandle execHandle = ScheduleExecJob(
currentBeam,
actionParentIndices.AsArray(),
flatActions.AsArray(),
in globalData,
aiFaction,
outputNodes,
telemetryTicks);

                while (!execHandle.IsCompleted) yield return null;
                execHandle.Complete();

                long timeExecJob = phaseTimer.ElapsedMilliseconds;

                long copyTicks = 0, executeTicks = 0, scoreTicks = 0;
                System.Collections.Generic.HashSet<ActionID> validBaseActions = new System.Collections.Generic.HashSet<ActionID>
                {
                    ActionID.Move, ActionID.MainHandAttack, ActionID.OffHandAttack, ActionID.Dash,
                    ActionID.Defend, ActionID.Disengage, ActionID.Push, ActionID.Consume,
                    ActionID.Jump, ActionID.Help, ActionID.Dip, ActionID.Throw,
                    ActionID.EndTurn, ActionID.Wait, ActionID.SpellCast
                };

                System.Collections.Generic.Dictionary<ActionID, long> actionTimeDict = new System.Collections.Generic.Dictionary<ActionID, long>();
                System.Collections.Generic.Dictionary<ActionID, int> actionCountDict = new System.Collections.Generic.Dictionary<ActionID, int>();

                long validTotalTicks = 0;
                int validTotalCount = 0;

                for (int i = 0; i < flatActions.Length; i++)
                {
                    copyTicks += telemetryTicks[i * 4 + 0];
                    long execT = telemetryTicks[i * 4 + 1];
                    executeTicks += execT;
                    scoreTicks += telemetryTicks[i * 4 + 2];

                    ActionID actID = (ActionID)telemetryTicks[i * 4 + 3];

                    if (!validBaseActions.Contains(actID))
                    {
                        continue;
                    }

                    if (!actionTimeDict.ContainsKey(actID))
                    {
                        actionTimeDict[actID] = 0;
                        actionCountDict[actID] = 0;
                    }
                    actionTimeDict[actID] += execT;
                    actionCountDict[actID]++;

                    validTotalTicks += execT;
                    validTotalCount++;
                }
                telemetryTicks.Dispose();

                double msPerTick = 1000.0 / Stopwatch.Frequency;

                System.Text.StringBuilder actionReport = new System.Text.StringBuilder();
                actionReport.AppendLine($"<color=cyan>【各动作耗时深度拆解 (总执行 {flatActions.Length} 次)】</color>");

                double globalTotalMs = validTotalTicks * msPerTick;
                actionReport.AppendLine($"有效动作总耗时: <color=yellow>{globalTotalMs:F2} ms</color>");
                actionReport.AppendLine("-----------------------------------------");

                foreach (var kvp in actionTimeDict)
                {
                    ActionID actID = kvp.Key;
                    int count = actionCountDict[actID];
                    double totalMs = kvp.Value * msPerTick;
                    double avgMs = totalMs / math.max(1, count);
                    actionReport.AppendLine($"- 动作 [<color=white>{actID}</color>]: 总计 <color=red>{totalMs:F2} ms</color> | 次数: {count} | 单次均值: <b>{avgMs:F3} ms</b>");
                }

                UnityEngine.Debug.LogError(actionReport.ToString());

                double copyMs = copyTicks * msPerTick;
                double executeMs = executeTicks * msPerTick;
                double scoreMs = scoreTicks * msPerTick;

                flatActions.Dispose();
                actionParentIndices.Dispose();

                phaseTimer.Restart();
                NativeList<AINode> nextCandidates = new NativeList<AINode>(outputNodes.Length, Allocator.Temp);

                for (int i = 0; i < outputNodes.Length; i++)
                {
                    if (outputNodes[i].score != float.MinValue) nextCandidates.Add(outputNodes[i]);
                }
                outputNodes.Dispose();

                nextCandidates.Sort();

                long timeSortDispose = phaseTimer.ElapsedMilliseconds;

                UnityEngine.Debug.LogError($"<color=orange>[真凶定位雷达]</color> 第{depth}层阶段耗时统计:\n" +
                    $"1. 多核收集动作 (等待Job): {timeGather} ms\n" +
                    $"2. 主线程解析 Stream: {timeStream} ms\n" +
                    $"3. 主线程狂刷 RentShell: {timeRentShell} ms\n" +
                    $"4. 多核推演执行 (等待Job): {timeExecJob} ms\n" +
                    $"5. 主线程 Sort排序与内存置换: {timeSortDispose} ms");

                UnityEngine.Debug.LogError($"<color=yellow>[Job内部 算力消耗分布]</color> 节点数:{nextCandidates.Length}\n" +
                    $"1. 状态 CopyTo 总耗时: {copyMs:F2} ms\n" +
                    $"2. 动作 Execute 总耗时: {executeMs:F2} ms\n" +
                    $"3. 盘面 Score 打分总耗时: {scoreMs:F2} ms");

                currentBeam.Clear();

                for (int i = 0; i < nextCandidates.Length; i++)
                {
                    if (i < beamWidth)
                    {
                        AINode promotedNode = nextCandidates[i];

                        BattleState persistentState = AIBattleStatePool.Instance.RentShell();
                        promotedNode.state.CopyTo(ref persistentState, true);

                        promotedNode.state = persistentState;
                        currentBeam.Add(promotedNode);
                    }
                }
                nextCandidates.Dispose();
            }

            float bestScore = float.MinValue;
            FixedList512Bytes<ActionPayload> bestHistory = new FixedList512Bytes<ActionPayload>();

            for (int i = 0; i < currentBeam.Length; i++)
            {
                if (!currentBeam[i].isTerminal) terminalNodes.Add(currentBeam[i]);
            }

            for (int i = 0; i < terminalNodes.Length; i++)
            {
                if (terminalNodes[i].score > bestScore)
                {
                    bestScore = terminalNodes[i].score;
                    bestHistory = terminalNodes[i].actionHistory;
                }
            }

            if (bestHistory.Length > 0)
            {
                System.Text.StringBuilder mindReader = new System.Text.StringBuilder();
                mindReader.AppendLine($"<color=cyan>【主脑读心术】</color> 核心决策已锁定！当前序列总深度: {bestHistory.Length} 步，预期的未来盘面绝对得分: <color=yellow>{bestScore:F2}</color>");
                mindReader.AppendLine("================ AI 脑中的完美未来蓝图 ================");

                for (int i = 0; i < bestHistory.Length; i++)
                {
                    ActionPayload act = bestHistory[i];
                    Unit actorUnit = TurnManager.Instance.GetAvatarByBattleID(act.SourceUnitID);
                    string uName = actorUnit != null ? actorUnit.unitName : $"Entity_{act.SourceUnitID}";
                    string itemInfo = act.ItemUUID != 0 ? $" [物品/技能 UUID:{act.ItemUUID}]" : "";

                    mindReader.AppendLine($" ├─ 第 {i + 1} 步 ➔ [{uName}] 计划执行 <color=orange>{act.ActionID}</color>");
                    mindReader.AppendLine($" │    (轨迹: S:{act.SourceGridPos.x},{act.SourceGridPos.y} ➔ T:{act.TargetGridPos.x},{act.TargetGridPos.y}){itemInfo}");
                }
                mindReader.AppendLine("======================================================");
                mindReader.AppendLine($"<color=red>注意：</color> 现实中我只会先执行第 1 步 ({bestHistory[0].ActionID})，后面的只是我的幻想。");

                UnityEngine.Debug.LogError(mindReader.ToString());
            }

            terminalNodes.Sort();

            System.Text.StringBuilder beamReport = new System.Text.StringBuilder();
            int displayCount = math.min(50, terminalNodes.Length);
            beamReport.AppendLine($"<color=magenta>【波束搜索终局切片 (Top {displayCount})】</color>");

            for (int i = 0; i < displayCount; i++)
            {
                AINode node = terminalNodes[i];
                if (node.actionHistory.Length > 0)
                {
                    ActionPayload firstStep = node.actionHistory[0];
                    Unit actorUnit = TurnManager.Instance.GetAvatarByBattleID(firstStep.SourceUnitID);
                    string uName = actorUnit != null ? actorUnit.unitName : $"Entity_{firstStep.SourceUnitID}";

                    beamReport.AppendLine($"[Top {i + 1}] 最终盘面分: {node.score:F2} | 领衔发起者: <color=yellow>{uName} (ID:{firstStep.SourceUnitID})</color> | 首步动作: {firstStep.ActionID} | 坐标: S({firstStep.SourceGridPos.x},{firstStep.SourceGridPos.y}) ➔ T({firstStep.TargetGridPos.x},{firstStep.TargetGridPos.y})");
                }
                else
                {
                    beamReport.AppendLine($"[Top {i + 1}] 最终盘面分: {node.score:F2} | [空历史 - 无动作]");
                }
            }
            UnityEngine.Debug.LogError(beamReport.ToString());

            currentBeam.Dispose();
            terminalNodes.Dispose();
            telemetry.BestScore = bestScore;

            float costTime = (Time.realtimeSinceStartup - startTime) * 1000f;
            UnityEngine.Debug.LogError("============== 即将输出战报 ==============");
            UnityEngine.Debug.LogError($"<color=green>[多核超算完毕]</color> 耗时 <b>{costTime:F2}ms</b> | 初始池: {telemetry.InitialValidActions} | 探勘节点: {telemetry.TotalEvaluatedNodes} | 深度: {telemetry.MaxDepthReached}");

            if (bestHistory.Length == 0)
            {
                System.Text.StringBuilder slackTracker = new System.Text.StringBuilder();
                slackTracker.AppendLine("<color=orange>【AI 下班核查雷达】</color> 主脑准备退出，清点全员剩余资产及行动轨迹：");
                for (int idx = 0; idx < activeBlockIDs.Length; idx++)
                {
                    int id = activeBlockIDs[idx];
                    if (!TurnManager.Instance.RealBattleState.IsValidBattleID(id)) continue;

                    UnitState slackState = TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(id);
                    Unit slackAvatar = TurnManager.Instance.GetAvatarByBattleID(id);
                    string slackName = slackAvatar != null ? slackAvatar.unitName : $"Entity_{id}";

                    string historyStr = _turnActionHistory.ContainsKey(id) && _turnActionHistory[id].Count > 0
    ? string.Join(" ➔ ", _turnActionHistory[id])
    : "原地发呆 (无操作)";

                    slackTracker.AppendLine($"- [{slackName}] (ID:{id}) " +
                        $"| 死:{slackState.isDead} " +
                        $"| HP: {slackState.currentHP} " +
                        $"| <color=yellow>主动作(AP): {slackState.actionPoints}</color> " +
                        $"| <color=cyan>附赠动作(Bonus): {slackState.bonusActionPoints}</color> " +
                        $"| <color=green>移动力: {slackState.currentMovePoints}</color> " +
                        $"| 激活:{slackState.isTurnActive}" +
                        "              " +
                        $"| <color=red>轨迹: [{historyStr}] </color> ");
                }
                UnityEngine.Debug.LogError(slackTracker.ToString());

                for (int idx = 0; idx < activeBlockIDs.Length; idx++)
                {
                    _turnActionHistory.Remove(activeBlockIDs[idx]);
                }

                UnityEngine.Debug.LogError($"<color=green>[主脑指令]</color> 算力耗尽或无事可做，主脑正在正式提交结束回合请求...");

                Unit focusUnit = TurnManager.Instance.currentUnit;
                if (focusUnit != null)
                {
                    TurnManager.Instance.EndTurn(focusUnit, false);
                }
                else
                {
                    UnityEngine.Debug.LogError("<color=red>[异常]</color> 连焦点实体都没有，主脑强行自毁！");
                }

                yield break;
            }

            ActionPayload stepAction = bestHistory[0];
            TurnManager.Instance.RealBattleState.isSimulation = false;

            int actorID = stepAction.SourceUnitID;

            if (TurnManager.Instance.RealBattleState.currentTurnUnitID != actorID)
            {
                UnityEngine.Debug.LogError($"<color=yellow>[战术转移]</color> 主脑决定让实体 {actorID} 行动，正在切换焦点...");

                TurnLifecycleProcessor.TryManualSwitchFocus(ref TurnManager.Instance.RealBattleState, actorID);

                Unit nextUnit = TurnManager.Instance.GetAvatarByBattleID(actorID);
                CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                {
                    PrevUnit = TurnManager.Instance.currentUnit,
                    CurrentUnit = nextUnit
                });
            }

            UnitState unitState = TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(actorID);
            int2 currentPos = new int2(unitState.gridX, unitState.gridY);

            if (!currentPos.Equals(stepAction.SourceGridPos))
            {
                NativeList<PathStep> visualPath = new NativeList<PathStep>(Allocator.Persistent);

                try
                {
                    int maxJumpRange = StatQueryPipeline.GetStat(ref TurnManager.Instance.RealBattleState, in currentFactMap, actorID, StatQueryPhase.MaxJumpRange, in currentItemDB);

                    bool found = PathfindingUtility.FindMixedPath(
                        in currentGridData, in TurnManager.Instance.RealBattleState, in currentSurfaceLookup,
                        currentPos, stepAction.SourceGridPos,
                        unitState.currentMovePoints,
                        unitState.bonusActionPoints,
                        maxJumpRange, actorID, ref visualPath);

                    if (found && visualPath.Length > 1)
                    {
                        for (int stepIdx = 1; stepIdx < visualPath.Length; stepIdx++)
                        {
                            ActionPayload visualStepPayload = new ActionPayload(
                                actorID,
                                visualPath[stepIdx].position, visualPath[stepIdx - 1].position, 0,
                                visualPath[stepIdx].IsJump ? ActionID.Jump : ActionID.Move
                            );

                            FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
                            UnitActionPipeline.ProcessAction(
                                ref TurnManager.Instance.RealBattleState,
                                in visualStepPayload,
                                in globalData,
                                ref chances);

                            yield return new WaitUntil(() => CombatDirector.Instance.IsPlayingSequence == false);

                            if (!TurnManager.Instance.RealBattleState.IsValidBattleID(actorID) || TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(actorID).isDead)
                            {
                                break;
                            }
                        }
                    }
                }
                finally
                {
                    if (visualPath.IsCreated)
                    {
                        visualPath.Dispose();
                    }
                }
            }

            if (!TurnManager.Instance.RealBattleState.IsValidBattleID(actorID) || TurnManager.Instance.RealBattleState.GetUnitStateReadOnly(actorID).isDead)
            {
                continue;
            }

            if (stepAction.ActionID != ActionID.Move && stepAction.ActionID != ActionID.Jump)
            {
                FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
                UnitActionPipeline.ProcessAction(
                    ref TurnManager.Instance.RealBattleState,
                    in stepAction,
                    in globalData,
                    ref chances);

                yield return new WaitUntil(() => CombatDirector.Instance.IsPlayingSequence == false);
            }

            if (!_turnActionHistory.ContainsKey(actorID))
            {
                _turnActionHistory[actorID] = new System.Collections.Generic.List<string>();
            }

            string actionDetail = $"{stepAction.ActionID}[S:{stepAction.SourceGridPos.x},{stepAction.SourceGridPos.y}➔T:{stepAction.TargetGridPos.x},{stepAction.TargetGridPos.y}";

            if (stepAction.ItemUUID != 0)
            {
                actionDetail += $"|UUID:{stepAction.ItemUUID}";
            }
            actionDetail += "]";

            _turnActionHistory[actorID].Add(actionDetail);
        }
    }

    private unsafe JobHandle ScheduleGatherJob(
NativeList<AINode> currentBeam,
SharedGridData gridData, SharedItemDB itemDB, NativeArray<SurfaceData> surfaceLookup, NativeHashMap<int, UnitFactData> factMap,
NativeStream.Writer writer)
    {
        ActionGatheringJob gatherJob = new ActionGatheringJob
        {
            CurrentBeamNodes = (AINode*)currentBeam.GetUnsafePtr(),
            GridData = gridData,
            ItemDB = itemDB,
            SurfaceData = surfaceLookup,
            FactDataMap = factMap,
            ResultStream = writer,
        };
        return gatherJob.Schedule(currentBeam.Length, 1);
    }

    private unsafe JobHandle ScheduleExecJob(
        NativeList<AINode> currentBeam, NativeArray<int> actionParentIndices, NativeArray<ActionPayload> flatActions,
        in GlobalData globalData,
        UnitFaction aiFaction, NativeArray<AINode> outputNodes,
        NativeArray<long> telemetryTicks)
    {
        ActionExecutingJob execJob = new ActionExecutingJob
        {
            ParentNodes = (AINode*)currentBeam.GetUnsafePtr(),
            ActionToParentIndex = actionParentIndices,
            ActionsToExecute = flatActions,
            GlobalData = globalData,
            AIEvaluationConfig = aiEvaluationConfig,
            AIFaction = aiFaction,
            OutputNodes = (AINode*)outputNodes.GetUnsafePtr(),

            TelemetryTicks = telemetryTicks
        };
        return execJob.Schedule(flatActions.Length, 16);
    }
}