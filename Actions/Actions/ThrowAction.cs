using System;
using System.Collections.Generic;
using Unity.Collections;

public class ThrowAction : BaseAction
{
    private InventorySystem inventorySystem;
    public override bool RequiresItemPayload => true;

    protected override void Awake()
    {
        base.Awake();
        inventorySystem = GetComponent<InventorySystem>();
        actionID = ActionID.Throw;
    }

    public override ActionResourceType GetActionResourceType() => ActionResourceType.Action;

    public override int GetActionPointCost() => 1;

    private int GetSlotIndexFromPayload(ActionPayload payload)
    {
        if (inventorySystem == null || inventorySystem.inventoryData == null || payload.ItemUUID == 0) return -1;
        for (int i = 0; i < inventorySystem.inventoryData.capacity; i++)
        {
            if (inventorySystem.inventoryData.slots[i].itemUUID == payload.ItemUUID) return i;
        }
        return -1;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (payload.ItemUUID == 0)
        {
            bool hasAP = unit.actionPoints >= GetActionPointCost();
            bool hasItems = InventoryProcessor.GeneratePayloadsByLogic<ThrowLogic>(ref battleState, payload.SourceUnitID).Count > 0;
            return hasAP && hasItems;
        }

        return unit.actionPoints >= GetActionPointCost();
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();
        int slotIndex = GetSlotIndexFromPayload(payload);

        if (HasEnoughResources(ref battleState, payload) && slotIndex != -1)
        {
            ItemInstance itemInst = inventorySystem.inventoryData.slots[slotIndex].GetItemInstance();
            ThrowLogic logic = itemInst.data.GetLogic<ThrowLogic>();
            if (logic != null)
            {
                int baseMaxThrowRng = StatQueryPipeline.GetStat(ref battleState, payload.SourceUnitID, StatQueryPhase.MaxThrowRange);
                int weightClass = CombatItemProcessor.GetItemWeightClass(itemInst.instanceID);
                int finalMaxRng = CombatItemProcessor.CalculateFinalThrowRange(baseMaxThrowRng, weightClass);

                validNodes.AddRange(PathfindingUtility.GetNodesInCombatRange(
                    GridPositionProcessor.GlobalGrid, unitNode, finalMaxRng, 0, true, true, RangePattern.Diamond));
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

        payload.ActionID = ActionID.Throw;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }

    public override List<ActionPayload> GeneratePossiblePayloads()
    {
        List<ActionPayload> payloads = new List<ActionPayload>();
        if (inventorySystem == null || inventorySystem.inventoryData == null) return payloads;

        foreach (var slot in inventorySystem.inventoryData.slots)
        {
            if (!slot.IsEmpty && slot.GetItemInstance().data.GetLogic<ThrowLogic>() != null)
            {
                payloads.Add(new ActionPayload(unit, null, slot.itemUUID));
            }
        }
        return payloads;
    }
}