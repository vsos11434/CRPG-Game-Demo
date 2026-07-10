using System;
using System.Collections.Generic;
using Unity.Collections;

public class ConsumeAction : BaseAction
{
    private InventorySystem inventorySystem;
    public override bool RequiresItemPayload => true;

    protected override void Awake()
    {
        base.Awake();
        inventorySystem = GetComponent<InventorySystem>();
        actionID = ActionID.Consume;
    }

    public override ActionResourceType GetActionResourceType() => ActionResourceType.BonusAction;

    public override int GetActionPointCost() => 1;

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (payload.ItemUUID == 0)
        {
            bool hasAP = unit.bonusActionPoints >= GetActionPointCost();
            bool hasItems = InventoryProcessor.GeneratePayloadsByLogic<ConsumeLogic>(ref battleState, payload.SourceUnitID).Count > 0;
            return hasAP && hasItems;
        }

        return unit.bonusActionPoints >= GetActionPointCost();
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();
        if (HasEnoughResources(ref battleState, payload)) validNodes.Add(unitNode);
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

        payload.ActionID = ActionID.Consume;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }

    public override List<ActionPayload> GeneratePossiblePayloads()
    {
        List<ActionPayload> payloads = new List<ActionPayload>();
        if (inventorySystem == null || inventorySystem.inventoryData == null) return payloads;

        foreach (var slot in inventorySystem.inventoryData.slots)
        {
            if (!slot.IsEmpty && slot.GetItemInstance().data.GetLogic<ConsumeLogic>() != null)
            {
                payloads.Add(new ActionPayload(unit, null, slot.itemUUID));
            }
        }
        return payloads;
    }
}