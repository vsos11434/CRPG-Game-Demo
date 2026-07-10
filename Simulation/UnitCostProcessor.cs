using System;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[Serializable]
public struct CostPair
{
    public ActionResourceType actionResourceType;
    public byte costAmount;

    public CostPair(ActionResourceType type, byte amount)
    {
        actionResourceType = type;
        costAmount = amount;
    }
}

public static class UnitCostProcessor
{
    private static bool IsInCombat()
    {
        bool result = false;
        CheckCombatManaged(ref result);
        return result;
    }

    [BurstDiscard]
    private static void CheckCombatManaged(ref bool result)
    {
        result = TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat;
    }

    public static void SpendActionPoints(ref UnitState state, int cost)
    {
        if (!IsInCombat()) return;
        state.actionPoints = Mathf.Max(0, state.actionPoints - cost);
    }

    public static bool TrySpendActionPoints(in BattleState battleState, int battleID, int cost)
    {
        if (!battleState.IsValidBattleID(battleID)) { return false; }
        ref UnitState state = ref battleState.GetUnitState(battleID);
        if (IsInCombat() && state.actionPoints < cost) { return false; }
        state.actionPoints = Mathf.Max(0, state.actionPoints - cost);
        if (!battleState.isSimulation) { CombatEvent.TriggerUnitStateChanged(UnitRegistry.GetAvatarByBattleID(battleID)); }
        return true;
    }

    public static void SpendBonusActionPoints(ref UnitState state, int cost)
    {
        if (!IsInCombat()) return;
        state.bonusActionPoints = Mathf.Max(0, state.bonusActionPoints - cost);
    }

    public static bool TrySpendBonusActionPoints(in BattleState battleState, int battleID, int cost)
    {
        if (!battleState.IsValidBattleID(battleID)) { return false; }
        ref UnitState state = ref battleState.GetUnitState(battleID);
        if (IsInCombat() && state.bonusActionPoints < cost) { return false; }
        state.bonusActionPoints = Mathf.Max(0, state.bonusActionPoints - cost);
        if (!battleState.isSimulation) { CombatEvent.TriggerUnitStateChanged(UnitRegistry.GetAvatarByBattleID(battleID)); }
        return true;
    }

    public static void SpendMovePoints(ref UnitState state, int cost)
    {
        if (!IsInCombat()) return;
        state.currentMovePoints = Mathf.Max(0, state.currentMovePoints - cost);
    }

    public static bool TrySpendMovePoints(in BattleState battleState, int battleID, int cost)
    {
        if (!battleState.IsValidBattleID(battleID)) { return false; }
        ref UnitState state = ref battleState.GetUnitState(battleID);
        if (IsInCombat() && state.currentMovePoints < cost) { return false; }
        state.currentMovePoints = Mathf.Max(0, state.currentMovePoints - cost);
        if (!battleState.isSimulation) { CombatEvent.TriggerUnitStateChanged(UnitRegistry.GetAvatarByBattleID(battleID)); }
        return true;
    }

    [BurstCompile]
    public static bool HasEnoughResources(in UnitState state, ActionID actionID)
    {
        if (!IsInCombat()) return true;
        if (!BitMath.IsSingleBit((uint)actionID)) { return false; }

        switch (actionID)
        {
            case ActionID.MainHandAttack:
                return state.actionPoints > 0;

            case ActionID.Consume:
                return state.bonusActionPoints > 0;

            case ActionID.Throw:
                return state.actionPoints > 0;

            case ActionID.Dip:
                return state.bonusActionPoints > 0;

            case ActionID.Push:
                return state.bonusActionPoints > 0;

            case ActionID.Help:
                return state.actionPoints > 0;

            case ActionID.SpellCast:
                return state.actionPoints > 0;

            case ActionID.Dash:
                return state.actionPoints > 0;

            case ActionID.Defend:
                return state.actionPoints > 0;

            case ActionID.Disengage:
                return state.actionPoints > 0;

            default:
                return false;
        }
    }

    public static void SpendResourcesForAction(ref BattleState battleState, in ActionPayload actionPayload)
    {
        int battleID = actionPayload.SourceUnitID;
        if (!battleState.IsValidBattleID(battleID)) { return; }
        ref UnitState unitState = ref battleState.GetUnitState(battleID);

        ActionID actionID = actionPayload.ActionID;

        if (!BitMath.IsSingleBit((uint)actionID)) { return; }

        switch (actionID)
        {
            case ActionID.MainHandAttack:
            case ActionID.Throw:
            case ActionID.Help:
            case ActionID.SpellCast:
            case ActionID.Dash:
            case ActionID.Defend:
            case ActionID.Disengage:
                SpendActionPoints(ref unitState, 1);
                break;

            case ActionID.Consume:
            case ActionID.Dip:
            case ActionID.Push:
            case ActionID.Jump:
                SpendBonusActionPoints(ref unitState, 1);
                break;
        }
    }

    public static bool ValidateAndSpendForEquip(ref BattleState battleState, EquipIntent intent, in SharedItemDB itemDB)
    {
        if (!battleState.IsValidBattleID(intent.TargetBattleID)) return false;
        if (!battleState.IsValidBattleID(intent.InitiatorBattleID)) return false;
        if (battleState.IsInCombat(intent.InitiatorBattleID) &&
            (!battleState.currentActiveBlockIDs.Contains(intent.InitiatorBattleID) ||
            battleState.unitsFinishedThisBlockIDs.Contains(intent.InitiatorBattleID))) return false;

        Debug.Log(
            $"[安检] 验证装备意图：发起者 BattleID={intent.InitiatorBattleID}, " +
            $"目标 BattleID={intent.TargetBattleID}, " +
            $"背包索引={intent.SourceInventoryIndex}, " +
            $"目标部位掩码={intent.TargetSlot}," +
            $"是否处于战斗：{battleState.IsInCombat(intent.InitiatorBattleID)}" +
            $"是否处于当前的同动池且仍然能行动：{battleState.currentActiveBlockIDs.Contains(intent.InitiatorBattleID)}" +
            $"是否已经处于当前同动池结束的部分： {battleState.unitsFinishedThisBlockIDs.Contains(intent.InitiatorBattleID)}");

        ref UnitState initiator = ref battleState.GetUnitState(intent.InitiatorBattleID);
        if (initiator.actionPoints < 1) return false;

        int index = intent.SourceInventoryIndex;
        if (index < 0 || index >= initiator.backpackSlots.Length) return false;

        var itemUUID = initiator.backpackSlots[index].itemUUID;
        if (!RuntimeItemManager.TryGetEquip(in itemDB, itemUUID, out EquipComponent component))
        {
            return false;
        }

        if ((component.EquipmentSlotFlag & intent.TargetSlot) == 0)
        {
            return false;
        }

        SpendActionPoints(ref initiator, 1);
        return true;
    }

    private static bool TrySpendAPIfInCombat(ref BattleState state, int initiatorID, int cost)
    {
        if (!IsInCombat()) return true;

        ref UnitState initiator = ref state.GetUnitState(initiatorID);
        if (initiator.actionPoints < cost)
            return false;
        UnitCostProcessor.SpendActionPoints(ref initiator, cost);
        return true;
    }

    public static bool ValidateAndSpendForUnequip(ref BattleState battleState, UnequipIntent intent)
    {
        if (!battleState.IsValidBattleID(intent.TargetBattleID)) return false;
        if (!battleState.IsValidBattleID(intent.InitiatorBattleID)) return false;
        if (battleState.IsInCombat(intent.InitiatorBattleID) &&
            (!battleState.currentActiveBlockIDs.Contains(intent.InitiatorBattleID) ||
            battleState.unitsFinishedThisBlockIDs.Contains(intent.InitiatorBattleID))) return false;

        return TrySpendAPIfInCombat(ref battleState, intent.InitiatorBattleID, 1);
    }

    public static bool ValidateAndSpendForEquipSwap(ref BattleState battleState, EquipSwapIntent intent, in SharedItemDB itemDB, out EquipSwapMode mode)
    {
        mode = EquipSwapMode.DirectMove;
        if (!battleState.IsValidBattleID(intent.TargetBattleID)) return false;
        if (!battleState.IsValidBattleID(intent.InitiatorBattleID)) return false;
        if (battleState.IsInCombat(intent.InitiatorBattleID) &&
            (!battleState.currentActiveBlockIDs.Contains(intent.InitiatorBattleID) ||
            battleState.unitsFinishedThisBlockIDs.Contains(intent.InitiatorBattleID))) return false;

        if (!battleState.IsValidBattleID(intent.SourceBattleID) || !battleState.IsValidBattleID(intent.TargetBattleID)) return false;

        ref UnitState srcState = ref battleState.GetUnitState(intent.SourceBattleID);
        int srcEquipUUID = CombatItemProcessor.GetEquipmentID(ref srcState, intent.SourceEquipmentIndex);
        if (srcEquipUUID == 0) return false;

        if (RuntimeItemManager.TryGetEquip(in itemDB, srcEquipUUID, out EquipComponent comp))
        {
            if ((comp.EquipmentSlotFlag & intent.TargetSlotMask) == 0) return false;
        }

        ref UnitState dstState = ref battleState.GetUnitState(intent.TargetBattleID);
        int dstEquipUUID = CombatItemProcessor.GetEquipmentID(ref dstState, intent.TargetEquipmentIndex);

        int requiredAP = 1;
        if (dstEquipUUID <= 0)
        {
            mode = EquipSwapMode.DirectMove;
        }
        else
        {
            EquipmentSlot srcSlotMask = EquipmentSystem.GetSlotEnumFromIndex(intent.SourceEquipmentIndex);

            if (RuntimeItemManager.TryGetEquip(in itemDB, dstEquipUUID, out EquipComponent dstComp) &&
                (dstComp.EquipmentSlotFlag & srcSlotMask) != 0)
            {
                mode = EquipSwapMode.TrueSwap;
            }
            else
            {
                mode = EquipSwapMode.PushToBackpack;
                requiredAP = 2;
                if (InventoryProcessor.FindEmptySlotIndex(ref dstState.backpackSlots) == -1)
                {
                    Debug.LogWarning("[拦截] 目标背包已满，无法退回旧装备，交易取消！");
                    return false;
                }
            }
        }

        if (TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat)
        {
            ref UnitState initiator = ref battleState.GetUnitState(intent.InitiatorBattleID);
            if (initiator.actionPoints < requiredAP)
            {
                Debug.LogWarning($"[拦截] AP不足！当前操作模式 [{mode}] 需要 {requiredAP} AP。");
                return false;
            }
            SpendActionPoints(ref initiator, requiredAP);
        }

        return true;
    }
}