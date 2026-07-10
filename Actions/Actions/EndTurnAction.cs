using System;
using System.Collections.Generic;
using Unity.Collections;

public class EndTurnAction : BaseAction
{
    public EndTurnAction()
    {
        actionID = ActionID.EndTurn;
    }

    protected override void Awake()
    {
        base.Awake();
        showInMainBottomUIPanel = false;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.None;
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

        payload.ActionID = ActionID.EndTurn;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        validNodes.Add(unitNode);

        return validNodes;
    }

    public override int GetActionPointCost()
    {
        return 0;
    }
}