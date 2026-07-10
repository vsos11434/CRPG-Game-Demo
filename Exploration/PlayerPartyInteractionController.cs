using UnityEngine;

public class PlayerPartyInteractionController : MonoBehaviour
{
    private void OnEnable()
    {
        EventManager.OnPortraitClicked += HandlePortraitClicked;
    }

    private void OnDisable()
    {
        EventManager.OnPortraitClicked -= HandlePortraitClicked;
    }

    private void HandlePortraitClicked(int targetGlobalID)
    {
        Unit targetUnit = UnitRegistry.GetAvatar(targetGlobalID);
        if (targetUnit == null) return;

        EventManager.TriggerCameraFocusRequested(targetUnit.GetStateRef().battleID);

        if (TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat)
        {
            int bID = targetUnit.battleID;

            Unit prevUnit = TurnManager.Instance.currentUnit;

            if (bID != -1 && TurnLifecycleProcessor.TryManualSwitchFocus(ref TurnManager.Instance.RealBattleState, bID))
            {
                CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
                {
                    PrevUnit = prevUnit,
                    CurrentUnit = targetUnit
                });
                Debug.Log($"<color=yellow>[战斗指引]</color> 玩家通过队伍面板强制将焦点切换至: {targetUnit.unitName}");
            }
        }
        else
        {
            if (!GlobalStateRegistry.PartyRoster.IsLeader(targetGlobalID))
            {
                Unit oldLeader = TurnManager.Instance.currentUnit;
                int oldLeaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;

                GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID = targetGlobalID;

                RefreshExplorationTargets();

                if (TurnManager.Instance != null)
                {
                    TurnManager.Instance.RealBattleState.currentTurnUnitID = targetUnit.battleID;
                }

                ExplorationEvent.TriggerExplorationLeaderChanged(oldLeaderID, targetGlobalID);

                Debug.Log($"<color=cyan>[探索管线]</color> 队长交接完毕！当前领队: {targetUnit.unitName}");
            }
        }
    }

    private void RefreshExplorationTargets()
    {
        ref var roster = ref GlobalStateRegistry.PartyRoster;
        ref var targets = ref GlobalStateRegistry.ExplorationTargets;

        targets.ClearAll();

        switch (roster.CurrentFormation)
        {
            case PartyFormationMode.Grouped:
            case PartyFormationMode.Regrouping:
                targets.AddTarget(roster.CurrentLeaderGlobalID);
                break;

            case PartyFormationMode.Split:
                for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
                {
                    targets.AddTarget(roster.ActivePartyGlobalIDs[i]);
                }
                break;
        }
    }
}