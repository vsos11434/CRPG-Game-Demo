using System;
using System.Collections.Generic;
using Unity.Collections;

public class DisengageAction : BaseAction
{
    protected override void Awake()
    {
        base.Awake();
        actionID = ActionID.Disengage;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.Action;
    }

    public override int GetActionPointCost()
    {
        return 1;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        if (!battleState.IsValidBattleID(payload.SourceUnitID)) { return validNodes; }

        ref UnitState unitState = ref battleState.GetUnitState(payload.SourceUnitID);

        if (UnitFactProcessor.HasCondition(in unitState, 1004)) { return validNodes; }

        validNodes.Add(unitNode);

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

        payload.ActionID = ActionID.Disengage;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}