using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public class WaitAction : BaseAction
{
    protected override void Awake()
    {
        base.Awake();
        showInMainBottomUIPanel = false;
        actionID = ActionID.Wait;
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

        payload.ActionID = ActionID.Wait;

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

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (!battleState.IsValidBattleID(payload.SourceUnitID)) { return false; }

        ref UnitState unitState = ref battleState.GetUnitState(payload.SourceUnitID);

        if (unitState.hasWaitedThisRound)
        {
            Debug.Log("无法等待：本轮已等待过。");
            return false;
        }
        return base.HasEnoughResources(ref battleState, payload);
    }
}