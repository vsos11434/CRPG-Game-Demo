using SaveSystem;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum GameState
{
    Exploration,
    Combat
}

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance;

    private bool isSystemBusy = false; private bool isTransitioningToExploration = false;

    [Header("真实世界沙盘")]
    public BattleState RealBattleState;

    public Grid2D grid;
    public GameState currentState = GameState.Exploration;

    [Header("参与者")]
    public List<Unit> allUnitsInBattle = new List<Unit>();

    private int pendingCombatExp = 0;

    [ShowInInspector]
    public Unit currentUnit
    {
        get
        {
#if UNITY_EDITOR
            Sirenix.Utilities.Editor.GUIHelper.RequestRepaint();
#endif

            return RealBattleState.currentTurnUnitID != -1
                ? GetAvatarByBattleID(RealBattleState.currentTurnUnitID)
                : null;
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
    }

    private void OnEnable()
    {
        CombatEvent.OnUnitDied += OnUnitDead;
        EventManager.OnSystemBusyStateChanged += HandleSystemBusyStateChanged;
    }

    private void OnDisable()
    {
        CombatEvent.OnUnitDied -= OnUnitDead;
        EventManager.OnSystemBusyStateChanged -= HandleSystemBusyStateChanged;
    }

    private void OnDestroy()
    {
        if (RealBattleState.IsAllocated)
        {
            RealBattleState.Dispose();
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SetNodeOccupant(int x, int y, int unitID)
    {
        var state = RealBattleState.GetDynamicState(x, y);
        state.occupyingUnitID = unitID;
        RealBattleState.SetDynamicState(x, y, state);
    }

    public int GetNodeOccupant(int x, int y)
    {
        if (!RealBattleState.dynamicGridStates.IsCreated) return -1;
        return RealBattleState.GetDynamicState(x, y).occupyingUnitID;
    }

    private void HandleSystemBusyStateChanged(bool isBusy)
    {
        isSystemBusy = isBusy;
    }

    private void OnUnitDead(DeathEventContext context)
    {
        if (currentState == GameState.Exploration) return;
        if (context.Context.isSimulation || !context.Context.IsValidBattleID(context.DeadUnitID)) { return; }

        Unit deadUnit = GetAvatarByBattleID(context.DeadUnitID);
        if (deadUnit != null && deadUnit.controller != UnitController.Player)
        {
            pendingCombatExp += deadUnit.characterSheet.KillExperience;
            Debug.Log($"<color=cyan>[战利品]</color> 击杀 {deadUnit.unitName}，获得经验: {deadUnit.characterSheet.KillExperience}。当前池: {pendingCombatExp}");
        }

        CheckBattleOver();

        if (currentUnit != null && currentUnit.battleID == context.DeadUnitID)
        {
            Debug.Log($"<color=red>[大判官执法]</color> {currentUnit.unitName} 在自己的回合内暴毙，立刻终止其回合！");
            EndTurn(currentUnit);
        }
    }

    private void CheckBattleOver()
    {
        if (isTransitioningToExploration) return;

        int playerAliveCount = allUnitsInBattle.Count(u =>
            u != null &&
            (u.controller == UnitController.Player || u.controller == UnitController.AllyAI) &&
            !u.GetStateRef().isDead);

        int enemyAliveCount = allUnitsInBattle.Count(u =>
            u != null &&
            (u.controller != UnitController.Player && u.controller != UnitController.AllyAI && u.controller != UnitController.NeutralAI) &&
            !u.GetStateRef().isDead);

        if (playerAliveCount == 0)
        {
            Debug.Log("<color=red>战斗失败！全军覆没。</color>");

            RealBattleState.initiativeSortedIDs.Clear();
            RealBattleState.activeQueueIDs.Clear();
            RealBattleState.currentActiveBlockIDs.Clear();

            CombatEvent.TriggerCombatEnded();

            currentState = GameState.Exploration;

            StartCoroutine(GameOverTransitionRoutine());

            return;
        }
        else if (enemyAliveCount == 0)
        {
            Debug.Log("<color=yellow>战斗胜利！</color>");
        }
        else
        {
            return;
        }

        TurnLifecycleProcessor.ScavengeCorpses(ref RealBattleState);

        UnitLifecycleProcessor.ReviveDeadPlayerPartyMembers();

        if (playerAliveCount == 0 || enemyAliveCount == 0)
        {
            isTransitioningToExploration = true;
            StartCoroutine(EndBattleTransitionRoutine());
        }
    }

    private IEnumerator GameOverTransitionRoutine()
    {
        yield return new WaitForSeconds(2.5f);

        Debug.Log("<color=red>[TurnManager]</color> 等待结束，呼叫全局转场返回主菜单！");
        CombatEvent.TriggerGameOver();
    }

    private IEnumerator EndBattleTransitionRoutine()
    {
        if (CombatDirector.Instance != null)
        {
            yield return new WaitWhile(() => CombatDirector.Instance.IsPlayingSequence);
        }

        ProcessCombatRewards();

        RealBattleState.initiativeSortedIDs.Clear();
        RealBattleState.activeQueueIDs.Clear();
        RealBattleState.currentActiveBlockIDs.Clear();

        CombatEvent.TriggerCombatEnded();

        Debug.Log("<color=yellow>演出队列清空，正式回归探索模式！</color>");
        currentState = GameState.Exploration;

        int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
        Unit leaderUnit = allUnitsInBattle.Find(u => u.globalID == leaderID);

        if (leaderUnit != null && !leaderUnit.GetStateRef().isDead)
        {
            RealBattleState.currentTurnUnitID = leaderUnit.battleID;
            leaderUnit.isTurnActive = true;

            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = currentUnit,
                CurrentUnit = leaderUnit
            });
            Debug.Log($"<color=cyan>[探索模式]</color> 脱战恢复，焦点已自动切回给领队：{leaderUnit.unitName}");
        }
        else
        {
            RealBattleState.currentTurnUnitID = -1;
        }

        isTransitioningToExploration = false;

        StopAllCoroutines();
    }

    private void ProcessCombatRewards()
    {
        if (pendingCombatExp <= 0) return;

        GlobalStateRegistry.AddExperience(pendingCombatExp);
        Debug.Log($"<color=green>战斗结算：队伍总经验增加 {pendingCombatExp}</color>");
        pendingCombatExp = 0;
        int currentPartyExp = GlobalStateRegistry.PartyRoster.PartyState.totalExperience;
        List<Unit> leveledUpUnits = new List<Unit>();

        foreach (int globalID in GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs)
        {
            Unit partyMember = UnitRegistry.GetAvatar(globalID);

            if (partyMember != null && !partyMember.GetStateRef().isDead)
            {
                int levelsGained = UnitProgressionUtility.ProcessLevelUp(
    ref partyMember.characterSheet,
    currentPartyExp,
    partyMember.levelCurve
);

                if (levelsGained > 0)
                {
                    leveledUpUnits.Add(partyMember);
                }
            }
        }

        if (leveledUpUnits.Count > 0 && CombatDirector.Instance != null)
        {
            Debug.Log($"<color=yellow>[导演系统]</color> 触发全体升级演出！");
            CombatDirector.Instance.RequestGroupLevelUpSequence(CombatDirector.SequenceChoice.Main, leveledUpUnits);
        }
    }

    public void InitializeWorldSandbox()
    {
        if (RealBattleState.IsAllocated)
        {
            RealBattleState.Dispose();
        }

        RealBattleState = BattleState.CreateRealWorldSnapshot();
        Debug.Log("<color=cyan>[物理沙盘]</color> 世界底层网格与数据快照已分配完毕。");
    }

    public void RegisterUnitToSandbox(Unit unit)
    {
        if (!RealBattleState.IsAllocated) return;
        if (unit.battleID != -1) return;
        if (unit.globalID == 0)
        {
            unit.ForceRegisterIfNeeded();
        }

        ref UnitState registryState = ref UnitRegistry.GetState(unit.globalID);

        UnitState initialState = UnitRegistry.GetState(unit.globalID).Clone();

        int bID = RealBattleState.SpawnUnit(initialState);
        unit.battleID = bID;
        unit.GenerateRawState();

        Node2D startNode = grid.NodeFromWorldPoint(unit.GetCurrentLogicalPosition());
        unit.EnterGrid(startNode);

        if (!allUnitsInBattle.Contains(unit))
        {
            allUnitsInBattle.Add(unit);
        }
    }

    public void StartGlobalCombatEngine()
    {
        Debug.Log("<color=red>=== 局部战斗触发！引擎打火 ===</color>");
        currentState = GameState.Combat;

        BattleStateUtility.RebuildAllStatsAndRefillResources(ref RealBattleState);

        CombatEvent.TriggerCombatStarted();

        TurnLifecycleProcessor.StartNewRound(ref RealBattleState);

        int initialFocusID = RealBattleState.currentTurnUnitID;
        if (initialFocusID != -1)
        {
            Unit firstUnit = GetAvatarByBattleID(initialFocusID);
            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = null,
                CurrentUnit = firstUnit
            });

            if (RealBattleState.currentActiveBlockIDs.Length > 0)
            {
                int firstIdInBlock = RealBattleState.currentActiveBlockIDs[0];
                UnitState firstState = RealBattleState.GetUnitState(firstIdInBlock);
                if (!firstState.IsEmpty && firstState.controller != UnitController.Player)
                {
                    FactionAIDirector.Instance.StartFactionTurn(RealBattleState.currentActiveBlockIDs);
                }
            }
        }
    }

    public void AddUnitToOngoingCombat(Unit unit)
    {
        if (currentState != GameState.Combat || unit == null) return;
        if (RealBattleState.IsInCombat(unit.battleID)) return;
        Debug.Log($"<color=red>[进战管线]</color> 时空割裂！实体 {unit.unitName} 被卷入进行中的战斗！");

        var payload = new InitiativeRollPayload { isSurprised = false };
        RollPayload payloadWrapper = new RollPayload { Initiative = payload };
        RollIntent initIntent = new RollIntent(unit.battleID, RollType.InitiativeRoll, payloadWrapper);

        RollPipeline.ProcessStandardRoll(ref RealBattleState, initIntent);

        ref UnitState uState = ref RealBattleState.GetUnitState(unit.battleID);
        if (!uState.IsEmpty)
        {
            uState.initiative = initIntent.FinalTotalScore;
            if (uState.faction == UnitFaction.PlayerParty) { uState.initiative += 100; }
        }

        TurnLifecycleProcessor.AddUnitToOngoingCombat(ref RealBattleState, unit.battleID);

        CombatEvent.TriggerAddUnitToOngoingCombat(unit.GetStateRef().battleID);
    }

    public void EndTurn(Unit caller, bool isWait = false)
    {
        if (caller == null) return;

        if (currentUnit != caller)
        {
            Debug.LogWarning($"<color=orange>{caller.unitName} 对 {currentUnit.unitName} 结束回合被拦截。</color>");
            return;
        }

        if (UnitActionSystem.Instance != null) ActionHistorySystem.Instance.ClearHistory();

        StartCoroutine(ProcessTurnActionRoutine(caller, isWait));
    }

    private IEnumerator ProcessTurnActionRoutine(Unit caller, bool isWait)
    {
        yield return new WaitWhile(() => isSystemBusy);

        int prevFocusID = RealBattleState.currentTurnUnitID;
        int prevRound = RealBattleState.currentRoundIndex;

        Unit prevUnitSnapshot;

        if (RealBattleState.IsValidBattleID(prevFocusID))
        {
            prevUnitSnapshot = GetAvatarByBattleID(prevFocusID);
        }
        else
        {
            prevUnitSnapshot = null;
        }

        if (isWait)
        {
            TurnLifecycleProcessor.WaitTurn(ref RealBattleState, caller.battleID);
        }
        else
        {
            TurnLifecycleProcessor.EndTurn(ref RealBattleState, caller.battleID);
        }

        int newFocusID = RealBattleState.currentTurnUnitID;
        int newRound = RealBattleState.currentRoundIndex;
        Unit nextUnitSnapshot;
        if (RealBattleState.IsValidBattleID(newFocusID))
        {
            nextUnitSnapshot = GetAvatarByBattleID(newFocusID);
        }
        else
        {
            nextUnitSnapshot = null;
        }

        if (caller != null) CombatEvent.TriggerTurnEnded(caller);

        if (newRound > prevRound)
        {
            CombatEvent.TriggerRoundStarted(newRound);
        }

        if (RealBattleState.IsValidBattleID(newFocusID))
        {
            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = prevUnitSnapshot,
                CurrentUnit = nextUnitSnapshot
            });
        }

        if (RealBattleState.currentActiveBlockIDs.Length > 0)
        {
            int firstIdInBlock = RealBattleState.currentActiveBlockIDs[0];
            UnitState firstState = RealBattleState.GetUnitState(firstIdInBlock);

            if (!firstState.IsEmpty && firstState.controller != UnitController.Player)
            {
                FactionAIDirector.Instance.StartFactionTurn(RealBattleState.currentActiveBlockIDs);
            }
        }
    }

    public void CycleActiveUnit(int direction)
    {
        if (currentUnit == null || currentUnit.controller != UnitController.Player) return;
        Unit prevUnitSnapshot = currentUnit;

        var blockIDs = RealBattleState.currentActiveBlockIDs;
        int blockCount = blockIDs.Length;
        if (blockCount <= 1) return;

        int currentIndex = -1;
        for (int i = 0; i < blockCount; i++)
        {
            if (blockIDs[i] == currentUnit.battleID)
            {
                currentIndex = i;
                break;
            }
        }
        if (currentIndex == -1) return;

        int attempts = 0;
        int newIndex = currentIndex;

        while (attempts < blockCount)
        {
            newIndex = (newIndex + direction) % blockCount;
            if (newIndex < 0) newIndex += blockCount;

            int candidateID = blockIDs[newIndex];

            bool hasFinished = false;
            for (int i = 0; i < RealBattleState.unitsFinishedThisBlockIDs.Length; i++)
            {
                if (RealBattleState.unitsFinishedThisBlockIDs[i] == candidateID)
                {
                    hasFinished = true;
                    break;
                }
            }

            if (!hasFinished)
            {
                ref UnitState state = ref RealBattleState.GetUnitState(candidateID);
                if (!state.IsEmpty && !state.isDead && state.currentHP > 0)
                {
                    if (TurnLifecycleProcessor.TryManualSwitchFocus(ref RealBattleState, candidateID))
                    {
                        if (candidateID == prevUnitSnapshot.battleID) return;

                        CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                        {
                            PrevUnit = prevUnitSnapshot,
                            CurrentUnit = GetAvatarByBattleID(candidateID)
                        });
                        return;
                    }
                }
            }
            attempts++;
        }
    }

    public void ResumeBattleFromSave(GameState savedState, int savedRoundIndex, int savedTurnUnitID)
    {
        Debug.Log("<color=yellow>[TurnManager]</color> 收到心脏起搏信号，正在重连游戏主循环...");

        this.currentState = savedState;
        RealBattleState.currentRoundIndex = savedRoundIndex;
        RealBattleState.currentTurnUnitID = savedTurnUnitID;

        RealBattleState.globalStatDirtyMask = 0;

        if (currentState == GameState.Exploration)
        {
            int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
            Unit leaderUnit = allUnitsInBattle.Find(u => u.globalID == leaderID);

            if (leaderUnit != null && !leaderUnit.GetStateRef().isDead)
            {
                RealBattleState.currentTurnUnitID = leaderUnit.battleID;
                leaderUnit.isTurnActive = true;

                CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                {
                    PrevUnit = null,
                    CurrentUnit = leaderUnit
                });
            }

            Debug.Log("<color=green>[TurnManager]</color> 探索模式已恢复！");
            return;
        }

        if (currentState == GameState.Combat)
        {
            CombatEvent.TriggerCombatStarted();

            CombatEvent.TriggerRoundStarted(savedRoundIndex);

            Unit activeUnit = null;
            if (RealBattleState.IsValidBattleID(savedTurnUnitID))
            {
                activeUnit = GetAvatarByBattleID(savedTurnUnitID);
            }

            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = null,
                CurrentUnit = activeUnit
            });

            if (RealBattleState.currentActiveBlockIDs.Length > 0)
            {
                int firstIdInBlock = RealBattleState.currentActiveBlockIDs[0];
                UnitState firstState = RealBattleState.GetUnitState(firstIdInBlock);

                if (!firstState.IsEmpty && firstState.controller != UnitController.Player)
                {
                    Debug.Log("<color=yellow>[TurnManager]</color> 轮到敌人行动，正在唤醒 AI 导演...");
                    FactionAIDirector.Instance.StartFactionTurn(RealBattleState.currentActiveBlockIDs);
                }
            }

            Debug.Log("<color=green>[TurnManager]</color> 战斗模式重连成功！植物人苏醒！");
        }
    }

    public Unit GetAvatarByBattleID(int bID)
    {
        for (int i = 0; i < allUnitsInBattle.Count; i++)
        {
            if (allUnitsInBattle[i].battleID == bID) return allUnitsInBattle[i];
        }
        return null;
    }

    public List<SavedUnitData> CollectCurrentUnits()
    {
        List<SavedUnitData> unitDatas = new List<SavedUnitData>();
        foreach (Unit unit in allUnitsInBattle)
        {
            if (unit != null)
            {
                if (unit.characterSheet.TemplateID == 0)
                {
                    Debug.LogError($"[保存系统] 发现未注册模板的单位 {unit.unitName}，无法保存其数据！");
                    continue;
                }
                if (unit.GetStateRef().IsEmpty)
                {
                    Debug.LogError($"[保存系统] 发现战斗ID无效的单位 {unit.unitName}，无法保存其数据！");
                    continue;
                }
                SavedUnitData savedUnitData = new SavedUnitData(unit, RealBattleState.GetUnitStateReadOnly(unit.battleID));
                unitDatas.Add(savedUnitData);
            }
        }

        return unitDatas;
    }
}