using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class AITurnSimTester : MonoBehaviour
{
    [Header("测试目标")]
    public UnitFaction targetFaction = UnitFaction.Enemy;

    [ContextMenu("🔮 执行 AI 第一波推演切片测试")]
    public void RunAIWavePredictionTest()
    {
        if (TurnManager.Instance == null || !TurnManager.Instance.RealBattleState.IsAllocated)
        {
            Debug.LogError("[推演测试] RealBattleState 尚未分配，请在进入战斗后运行此测试。");
            return;
        }

        Debug.Log("<color=magenta>=== [AI 推演测试] 启动沙盘克隆与时间加速 ===</color>");
        float startTime = Time.realtimeSinceStartup;

        BattleState simState = TurnManager.Instance.RealBattleState.Clone(true, Allocator.TempJob);

        try
        {
            bool foundTargetBlock = SeekToNextFactionBlock(ref simState, targetFaction);

            if (!foundTargetBlock)
            {
                Debug.LogWarning("[推演测试] 推进了 100 次迭代仍未找到目标阵营，或者战斗已结束。");
                return;
            }

            Debug.Log($"<color=green>[推演测试] 成功抵达 {targetFaction} 阵营的回合，当前同动池活跃人数: {simState.currentActiveBlockIDs.Length}</color>");

            NativeList<ActionPayload> possibleActions = GatherAllActionsForBlock(ref simState);
            Debug.Log($"<color=cyan>[推演测试] 共收集到 {possibleActions.Length} 个潜在行动。正在主线程逐一执行并打分...</color>");

            if (possibleActions.Length > 0)
            {
                EvaluateActions(ref simState, possibleActions);
            }
            else
            {
                Debug.LogWarning("[推演测试] 目标同动池没有任何可执行的行动（可能被控、失能或AP耗尽）。");
            }

            possibleActions.Dispose();
        }
        finally
        {
            simState.Dispose();
            float costTime = (Time.realtimeSinceStartup - startTime) * 1000f;
            Debug.Log($"<color=magenta>=== [AI 推演测试] 测试结束，主线程总耗时: {costTime:F2} ms ===</color>");
        }
    }

    private bool SeekToNextFactionBlock(ref BattleState state, UnitFaction target)
    {
        int safetyCounter = 0;
        while (safetyCounter < 100)
        {
            if (state.currentActiveBlockIDs.Length > 0)
            {
                int firstID = state.currentActiveBlockIDs[0];
                ref UnitState firstUnit = ref state.GetUnitState(firstID);

                if (!firstUnit.IsEmpty && firstUnit.faction == target)
                {
                    return true;
                }
                else
                {
                    FixedList512Bytes<int> currentBlock = state.currentActiveBlockIDs;
                    for (int i = 0; i < currentBlock.Length; i++)
                    {
                        TurnLifecycleProcessor.EndTurn(ref state, currentBlock[i]);
                    }
                }
            }
            else
            {
                TurnLifecycleProcessor.StartNewRound(ref state);
            }

            if (CheckAllDead(ref state)) return false;

            safetyCounter++;
        }
        return false;
    }

    private bool CheckAllDead(ref BattleState state)
    {
        for (int i = 0; i < state.initiativeSortedIDs.Length; i++)
        {
            int id = state.initiativeSortedIDs[i];
            if (state.IsValidBattleID(id) && !state.GetUnitState(id).isDead)
                return false;
        }
        return true;
    }

    private NativeList<ActionPayload> GatherAllActionsForBlock(ref BattleState state)
    {
        NativeList<ActionPayload> totalActions = new NativeList<ActionPayload>(Allocator.Temp);

        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );

        int maxGridSize = globalData.GridData.SizeX * globalData.GridData.SizeY;
        int maxPossibleStates = maxGridSize * (Constants.Pathfinding.MaxPossibleJumps + 1);

        PathfindingUtility.PathfindingWorkspace pfWorkspace = new PathfindingUtility.PathfindingWorkspace();
        pfWorkspace.Initialize(maxPossibleStates, 128, maxGridSize, Constants.Pathfinding.MaxPossibleJumps, Allocator.Temp);

        ActionGatheringJob.ActionNodeBuffer actionNodeBuffer = new ActionGatheringJob.ActionNodeBuffer(128, 128, Allocator.Temp);

        try
        {
            for (int i = 0; i < state.currentActiveBlockIDs.Length; i++)
            {
                int unitID = state.currentActiveBlockIDs[i];
                NativeList<ActionPayload> unitActions = new NativeList<ActionPayload>(Allocator.Temp);

                ActionGatheringUtility.GetActionsForUnit(
                    ref state, unitID, in globalData,
                    ref unitActions, ref pfWorkspace, ref actionNodeBuffer);

                totalActions.AddRange(unitActions.AsArray());
                unitActions.Dispose();
            }
        }
        finally
        {
            pfWorkspace.Dispose();
            actionNodeBuffer.Dispose();
        }

        return totalActions;
    }

    private void EvaluateActions(ref BattleState baseState, NativeList<ActionPayload> actions)
    {
        AIEvaluationConfig config = FactionAIDirector.Instance != null && FactionAIDirector.Instance.aiEvaluationConfigSO != null
    ? AIEvaluationConfigRegistry.AIConfigMap[FactionAIDirector.Instance.aiEvaluationConfigSO.configID]
    : new AIEvaluationConfig();

        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );

        List<ActionEvaluationResult> results = new List<ActionEvaluationResult>(actions.Length);

        for (int i = 0; i < actions.Length; i++)
        {
            ActionPayload action = actions[i];

            BattleState testUniverse = baseState.Clone(true, Allocator.Temp);

            try
            {
                FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
                UnitActionPipeline.ProcessAction(
                    ref testUniverse,
                    in action,
                    in globalData,
                    ref chances);

                float score = AIBoardEvaluator.GetAdvantageScore(
    testUniverse,
    targetFaction,
    in globalData.UnitFactMap,
    in globalData.ItemDB,
    in config
);

                results.Add(new ActionEvaluationResult { Payload = action, Score = score });
            }
            finally
            {
                testUniverse.Dispose();
            }
        }

        results.Sort((a, b) => b.Score.CompareTo(a.Score));
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"<color=yellow>【第一层动作推演验尸报告 (展示 Top 20 / 共 {results.Count} 项)】</color>");
        int displayCount = math.min(20, results.Count);

        System.Text.StringBuilder txtBuilder = new System.Text.StringBuilder();

        txtBuilder.AppendLine($"{"Rank",-12} | {"Score",-10} | {"ActorName",-18} | {"ActorID",-8} | {"ActionID",-24} | {"TargetX",-12} | {"TargetY",-12}");
        txtBuilder.AppendLine(new string('-', 90));
        for (int i = 0; i < results.Count; i++)
        {
            ActionPayload payload = results[i].Payload;
            Unit actor = TurnManager.Instance.GetAvatarByBattleID(payload.SourceUnitID);
            string actorName = actor != null ? actor.unitName : $"Entity_{payload.SourceUnitID}";

            if (i < displayCount)
            {
                sb.AppendLine($"[Top {i + 1}] 盘面分: <b>{results[i].Score:F2}</b> | 发起者: <color=orange>{actorName}</color> | 动作: {payload.ActionID} | 目标网格: {payload.TargetGridPos}");
            }

            txtBuilder.AppendLine($"{i + 1,-12} | {results[i].Score,-10:F3} | {actorName,-18} | {payload.SourceUnitID,-8} | {payload.ActionID,-24} | {payload.TargetGridPos.x,-12} | {payload.TargetGridPos.y,-12}");
        }
        string filePath = Path.Combine(Application.dataPath, "AITurnSim_FullReport.txt");
        File.WriteAllText(filePath, txtBuilder.ToString());

        Debug.Log(sb.ToString());
        Debug.Log($"<color=cyan>[推演测试] 完美对齐的 TXT 战报已生成！</color>\n" +
                  $"总动作: {actions.Length}\n" +
                  $"<color=yellow>请使用记事本打开查看：{filePath}</color>");
    }

    private struct ActionEvaluationResult
    {
        public ActionPayload Payload;
        public float Score;
    }
}