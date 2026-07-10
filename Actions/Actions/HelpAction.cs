using System;
using System.Collections.Generic;
using Unity.Collections;

public class HelpAction : BaseAction
{
    private InventorySystem inventorySystem;

    public override bool RequiresItemPayload => false; public override bool HasOptionalItemPayload => true;

    protected override void Awake()
    {
        base.Awake();
        inventorySystem = GetComponent<InventorySystem>();
        actionID = ActionID.Help;
    }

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
        if (!battleState.IsValidBattleID(payload.SourceUnitID)) { return false; }
        ref UnitState sourceUnitState = ref battleState.GetUnitState(payload.SourceUnitID);

        if (payload.ItemUUID == 0)
        {
            bool hasAP = sourceUnitState.actionPoints >= GetActionPointCost();
            bool hasItems = GeneratePossiblePayloads().Count > 0;
            return hasAP && hasItems;
        }

        int slotIndex = GetSlotIndexFromPayload(payload);
        return slotIndex != -1 && sourceUnitState.actionPoints >= GetActionPointCost();
    }

    public override ActionResourceType GetActionResourceType() => ActionResourceType.Action;

    public override int GetActionPointCost() => 1;

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();
        ref UnitState helper = ref battleState.GetUnitState(payload.SourceUnitID);

        FixedList512Bytes<int> helpeeIDs = PathfindingUtility.GetUnitIDsInCombatRange(
    ref battleState, unitNode.gridX, unitNode.gridY, 1, 1, false, true, RangePattern.Cross, -1, true
);

        foreach (int helpeeID in helpeeIDs)
        {
            ref UnitState helpeeState = ref battleState.GetUnitState(helpeeID);
            if (!UnitFactionUtility.AreHostile(in helpeeState, in helper))
            {
                Node2D helpeeNode = GridPositionProcessor.GetLogicalNode(ref helpeeState);
                if (!helpeeNode.isWalkable) { continue; }
                validNodes.Add(helpeeNode);
            }
        }

        return validNodes;
    }

    public override List<ActionPayload> GeneratePossiblePayloads()
    {
        List<ActionPayload> payloads = new List<ActionPayload> { new ActionPayload(unit) };
        if (inventorySystem != null && inventorySystem.inventoryData != null)
        {
            foreach (var slot in inventorySystem.inventoryData.slots)
            {
                if (!slot.IsEmpty && slot.GetItemInstance().data.GetLogic<ConsumeLogic>() != null)
                {
                    payloads.Add(new ActionPayload(unit, null, slot.itemUUID));
                }
            }
        }
        return payloads;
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

        payload.ActionID = ActionID.Help;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}