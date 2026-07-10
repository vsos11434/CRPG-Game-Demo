using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public class PushAction : BaseAction
{
    [Header("Push Settings")]
    public int damageAmount = 2;

    public float pushSpeed = 10f; public float fallDuration = 0.5f; public float arcHeight = 1.0f;

    protected override void Awake()
    {
        base.Awake();
        actionID = ActionID.Push;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.BonusAction;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        Node2D[,] gridNodes = GridPositionProcessor.GlobalGrid;

        int[] xDirs = { 0, 0, 1, -1 };
        int[] yDirs = { 1, -1, 0, 0 };

        for (int i = 0; i < 4; i++)
        {
            int checkX = unitNode.gridX + xDirs[i];
            int checkY = unitNode.gridY + yDirs[i];

            Node2D neighbor = PathfindingUtility.GetNode(gridNodes, checkX, checkY);

            if (neighbor == null) continue;

            if (neighbor == unitNode) continue;

            if (neighbor.floorHeight != unitNode.floorHeight) continue;

            Node2DDynamicState dynState = battleState.GetDynamicState(neighbor.gridX, neighbor.gridY);

            if (dynState.occupyingUnitID != -1)
            {
                ref UnitState targetState = ref battleState.GetUnitState(dynState.occupyingUnitID);

                if (!targetState.IsEmpty)
                {
                    if (dynState.occupyingUnitID == payload.SourceUnitID) continue;

                    validNodes.Add(neighbor);
                }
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

        payload.ActionID = ActionID.Push;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
        return;
    }

    public override int GetActionPointCost()
    {
        return 1;
    }
}