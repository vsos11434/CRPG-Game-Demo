using UnityEngine;

public class PartyExplorationManager : MonoBehaviour
{
    private void OnEnable()
    {
        EventManager.OnExplorationFormationToggleRequested += HandleFormationToggleRequested;

        ExplorationEvent.OnExplorationNodeReached += HandleGlobalNodeReached;

        CombatEvent.OnCombatStarted += HandleCombatStarted;

        EventManager.OnPortraitClicked += HandlePortraitClicked;

        ExplorationEvent.OnWorldSystemsWakeUpRequested += SyncInitialState;

        ExplorationEvent.OnExplorationLeaderChanged += HandleExplorationLeaderChanged;
    }

    private void OnDisable()
    {
        EventManager.OnExplorationFormationToggleRequested -= HandleFormationToggleRequested;
        ExplorationEvent.OnExplorationNodeReached -= HandleGlobalNodeReached;
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
        EventManager.OnPortraitClicked -= HandlePortraitClicked;
        ExplorationEvent.OnWorldSystemsWakeUpRequested -= SyncInitialState;
        ExplorationEvent.OnExplorationLeaderChanged -= HandleExplorationLeaderChanged;
    }

    private void Start()
    {
    }

    private void HandleCombatStarted()
    {
        if (GlobalStateRegistry.PartyRoster.CurrentFormation != PartyFormationMode.Split)
        {
            Debug.Log("<color=red>[阵型系统]</color> 侦测到局部战斗爆发！锁定阵型，全员强制散开！");
            SetFormationMode(PartyFormationMode.Split);
        }
    }

    private void HandlePortraitClicked(int globalID)
    {
        Unit targetUnit = UnitRegistry.GetAvatar(globalID);
        if (targetUnit == null) return;

        int oldLeaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;

        GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID = globalID;

        ExplorationEvent.TriggerExplorationLeaderChanged(oldLeaderID, globalID);

        EventManager.TriggerCameraFocusRequested(targetUnit.GetStateRef().battleID);

        if (TurnManager.Instance != null && TurnManager.Instance.RealBattleState.IsAllocated)
        {
            if (TurnManager.Instance.currentState == GameState.Combat &&
                TurnManager.Instance.RealBattleState.IsInCombat(targetUnit.battleID))
            {
                if (TurnLifecycleProcessor.TryManualSwitchFocus(ref TurnManager.Instance.RealBattleState, targetUnit.battleID))
                {
                    CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                    {
                        PrevUnit = TurnManager.Instance.currentUnit,
                        CurrentUnit = targetUnit
                    });
                }
            }
            else if (TurnManager.Instance.currentState == GameState.Exploration)
            {
                TurnManager.Instance.RealBattleState.currentTurnUnitID = targetUnit.battleID;

                CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                {
                    PrevUnit = TurnManager.Instance.currentUnit,
                    CurrentUnit = targetUnit
                });
            }
        }

        Debug.Log($"<color=cyan>[控制权交接]</color> 玩家点击侧边栏，当前主角已切换至: {targetUnit.unitName}");
    }

    private void HandleGlobalNodeReached(int globalID, Node2D node)
    {
        ref var roster = ref GlobalStateRegistry.PartyRoster;

        if (roster.CurrentFormation == PartyFormationMode.Regrouping && roster.IsLeader(globalID))
        {
            if (IsPartyCompact())
            {
                Debug.Log("<color=green>[阵型系统]</color> 全员归队，自动切换为贪吃蛇模式！");
                SetFormationMode(PartyFormationMode.Grouped);
            }
        }
    }

    private bool IsPartyCompact()
    {
        ref PartyRosterState roster = ref GlobalStateRegistry.PartyRoster;
        Unit leader = UnitRegistry.GetAvatar(roster.CurrentLeaderGlobalID);
        if (leader == null) return false;

        for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
        {
            int memberID = roster.ActivePartyGlobalIDs[i];
            if (roster.IsLeader(memberID)) continue;

            Unit member = UnitRegistry.GetAvatar(memberID);
            if (member == null) continue;

            int rank = roster.GetFollowerRank(memberID);
            int dist = PathfindingUtility.GetTileDistance(member.GetCurrentLogicalNode(), leader.GetCurrentLogicalNode());

            if (dist > rank + 1) return false;
        }
        return true;
    }

    private void SetFormationMode(PartyFormationMode newMode)
    {
        ref var roster = ref GlobalStateRegistry.PartyRoster;
        var oldMode = roster.CurrentFormation;
        if (oldMode == newMode) return;

        roster.CurrentFormation = newMode;
        UpdateExplorationTargets(newMode, roster); ExplorationEvent.TriggerFormationModeChanged(oldMode, newMode);
    }

    private void HandleFormationToggleRequested()
    {
        if (TurnManager.Instance == null || TurnManager.Instance.currentState != GameState.Exploration)
            return;

        ToggleFormation();
    }

    private void ToggleFormation()
    {
        ref PartyRosterState roster = ref GlobalStateRegistry.PartyRoster;
        PartyFormationMode oldMode = roster.CurrentFormation;
        PartyFormationMode newMode = oldMode;

        newMode = (oldMode == PartyFormationMode.Grouped) ? PartyFormationMode.Split : PartyFormationMode.Grouped;

        roster.CurrentFormation = newMode;

        UpdateExplorationTargets(newMode, in roster);

        ExplorationEvent.TriggerFormationModeChanged(oldMode, newMode);

        Debug.Log($"<color=cyan>[探索管线]</color> 小队阵型切换: {oldMode} -> {newMode}");
    }

    public void HandleExplorationLeaderChanged(int oldLeaderID, int newLeaderID)
    {
        UpdateExplorationTargets(GlobalStateRegistry.PartyRoster.CurrentFormation, in GlobalStateRegistry.PartyRoster);
    }

    private void UpdateExplorationTargets(PartyFormationMode mode, in PartyRosterState roster)
    {
        ref ExplorationTargetRegistryState targets = ref GlobalStateRegistry.ExplorationTargets;

        targets.ClearAll();

        if (mode == PartyFormationMode.Grouped || mode == PartyFormationMode.Regrouping)
        {
            if (roster.CurrentLeaderGlobalID != -1)
            {
                targets.AddTarget(roster.CurrentLeaderGlobalID);

                Debug.Log($"<color=magenta>[Debug-1靶标]</color> 阵型:{mode}，队长 {roster.CurrentLeaderGlobalID} 已被设为靶标！");
            }
        }
        else if (mode == PartyFormationMode.Split)
        {
            for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
            {
                targets.AddTarget(roster.ActivePartyGlobalIDs[i]);

                Debug.Log($"<color=magenta>[Debug-1靶标]</color> 阵型:{mode}，队员 {roster.ActivePartyGlobalIDs[i]} 已被设为靶标！");
            }
        }
    }

    public void SyncInitialState()
    {
        ref var roster = ref GlobalStateRegistry.PartyRoster;
        UpdateExplorationTargets(roster.CurrentFormation, in roster);
        Debug.Log($"<color=cyan>[探索管线]</color> 初始靶标已强制同步！当前队长ID: {roster.CurrentLeaderGlobalID}");
    }
}