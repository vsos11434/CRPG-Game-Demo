using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class MoveAction : BaseAction
{
    [Header("配置")]
    public float moveSpeed = 6.0f;

    protected override void Awake()
    {
        base.Awake();
        showInMainBottomUIPanel = false;
        actionID = ActionID.Move;
    }

    public override bool IsUndoable => true;

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.Move;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        ref UnitState sourceState = ref battleState.GetUnitState(payload.SourceUnitID);
        if (sourceState.IsEmpty) return false;

        return sourceState.currentMovePoints > 0;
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

        payload.ActionID = ActionID.Move;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
        return;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();
        ref UnitState sourceState = ref battleState.GetUnitState(payload.SourceUnitID);
        if (sourceState.IsEmpty) return validNodes;

        int moveRange = sourceState.currentMovePoints;
        HashSet<Node2D> reachable = PathfindingUtility.GetReachableNodes(GridPositionProcessor.GlobalGrid, unitNode, moveRange);

        foreach (var node in reachable)
        {
            if (node.occupyingUnit == null || node == unitNode)
            {
                if (node != unitNode) validNodes.Add(node);
            }
        }

        return validNodes;
    }

    public override int GetActionPointCost()
    {
        return 0;
    }
}

[System.Serializable]
public class MoveSnapshot
{
    public Unit actor;
    public Node2D previousNode; public int previousMovePoints; public bool triggeredOA;

    public MoveSnapshot(Unit actor, Node2D previousNode, int previousMovePoints, bool triggeredOA)
    {
        this.actor = actor;
        this.previousNode = previousNode;
        this.previousMovePoints = previousMovePoints;
        this.triggeredOA = triggeredOA;
    }
}

public struct MoveIntent
{
    public int moverID;

    public int2 sourcePos;

    public int2 targetPos;

    public bool isClimbing;

    public bool isPush;

    public bool isInterrupted;

    public MoveIntent(int moverID, int2 sourcePos, int2 targetPos, bool isClimbing = false, bool isPush = false)
    {
        this.moverID = moverID;
        this.sourcePos = sourcePos;
        this.targetPos = targetPos;
        this.isClimbing = isClimbing;
        this.isPush = isPush;
        this.isInterrupted = false;
    }
}