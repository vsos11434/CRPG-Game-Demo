using System;
using System.Collections.Generic;
using Unity.Collections;

public class DipAction : BaseAction
{
    private InventorySystem inventorySystem;
    private EquipmentSystem equipmentSystem;

    public override bool RequiresItemPayload => false;

    public override bool HasOptionalItemPayload => true;

    protected override void Awake()
    {
        base.Awake();
        inventorySystem = GetComponent<InventorySystem>();
        equipmentSystem = GetComponent<EquipmentSystem>();
        actionID = ActionID.Dip;
    }

    public override ActionResourceType GetActionResourceType() => ActionResourceType.BonusAction;

    public override int GetActionPointCost() => 1;

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (!base.HasEnoughResources(ref battleState, payload)) return false;

        ItemInstance mainHandItem = equipmentSystem?.GetItemAt(EquipmentSystem.SLOT_MAIN_HAND);
        if (mainHandItem == null || (mainHandItem.GetSupportedAttackSources() & (DamageSourceFlags.Melee | DamageSourceFlags.RangedWeapon)) == 0)
        {
            return false;
        }

        return true;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();
        if (!HasEnoughResources(ref battleState, payload)) return validNodes;

        if (!(payload.ItemUUID == 0))
        {
            validNodes.Add(unitNode);
        }
        else
        {
            List<Node2D> potentialNodes = PathfindingSystem.Instance.GetNodesInCombatRange(
    unitNode, 1, minRange: 0, allowCrossFloor: false, needsLineOfSight: true, pattern: PathfindingSystem.RangePattern.Cross);

            foreach (var node in potentialNodes)
            {
                if (node.currentSurface != SurfaceType.None && node.surfaceDuration > 0)
                {
                    validNodes.Add(node);
                }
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
                if (!slot.IsEmpty && slot.GetItemInstance().data.GetLogic<CoatLogic>() != null)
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

        payload.ActionID = ActionID.Dip;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}