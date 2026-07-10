using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using static Constants.EquipmentConfig;

public class OffHandAttackAction : BaseAction
{
    private Action onAttackComplete;
    private EquipmentSystem equipmentSystem;

    protected override void Awake()
    {
        base.Awake();
        equipmentSystem = GetComponent<EquipmentSystem>();
        actionID = ActionID.OffHandAttack;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.BonusAction;
    }

    public override int GetActionPointCost()
    {
        return 1;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (!base.HasEnoughResources(ref battleState, payload)) return false;

        ItemInstance offHandItem = equipmentSystem?.GetItemAt(EquipmentSlotIndex.OFF_HAND);
        if (offHandItem == null || offHandItem.data == null) return false;

        return true;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D gridPosition, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        int maxRange = 1; int minRange = 1;
        ItemInstance offHandItem = equipmentSystem?.GetItemAt(OffHand);
        if (offHandItem != null && offHandItem.data != null)
        {
            var equipLogic = offHandItem.data.GetLogic<EquipLogic>();
            if (equipLogic != null)
            {
                maxRange = Mathf.Max(1, equipLogic.maxRange);
                minRange = equipLogic.minRange;
            }
        }

        List<Node2D> rangeNodes = PathfindingUtility.GetNodesInCombatRange(
    GridPositionProcessor.GlobalGrid,
    gridPosition,
    maxRange,
    minRange,
    false,
    true,
    RangePattern.Cross
);

        foreach (Node2D node in rangeNodes)
        {
            if (node.occupyingUnit != null &&
    !UnitFactionUtility.AreAllies(in node.occupyingUnit.GetStateRef(), in unit.GetStateRef()) &&
    !node.occupyingUnit.GetStateRef().isDead)
            {
                validNodes.Add(node);
            }
        }

        return validNodes;
    }

    public override void TakeAction(ref BattleState battleState, ActionPayload payload, Action onActionComplete)
    {
        FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );

        payload.ActionID = ActionID.OffHandAttack;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}