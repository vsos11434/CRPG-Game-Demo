using Unity.Collections;
using Unity.Mathematics;
using static ActionGatheringJob;
using static PathfindingUtility;

public static class ActionGatheringUtility
{
    public static void GetActionsForUnit(
ref BattleState battleState,
int unitID,
in GlobalData globalData,
ref NativeList<ActionPayload> outActions,
ref PathfindingWorkspace workspace,
ref ActionNodeBuffer actionNodeBuffer)
    {
        if (!battleState.IsAllocated) { return; }
        if (!battleState.IsValidBattleID(unitID)) return;
        actionNodeBuffer.PrepareForNewGathering();

        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(unitID);
        if (unitState.IsEmpty || unitState.isDead || !unitState.isTurnActive) return;

        int maxJumpRange = StatQueryPipeline.GetStat(ref battleState, in globalData.UnitFactMap, unitID, StatQueryPhase.MaxJumpRange, in globalData.ItemDB);

        ActionSimulationContext context = new ActionSimulationContext
        {
            BattleID = unitID,
            ValidNodes = actionNodeBuffer.TempValidNodes
        };

        FixedList32Bytes<int> layerSpans = PathfindingUtility.GetMixedReachableNodes(
    in globalData.GridData, in battleState, in globalData.SurfaceLookup,
    new int2(unitState.gridX, unitState.gridY),
    unitState.currentMovePoints, unitState.bonusActionPoints, maxJumpRange,
    unitID, ref actionNodeBuffer.TempSourceNodes, ref workspace);

        for (int i = 0; i < layerSpans.Length - 1; i++)
        {
            int startIdx = layerSpans[i];
            int length = layerSpans[i + 1] - layerSpans[i];
            if (length <= 0) continue;

            NativeSlice<int2> layerNodesSlice = new NativeSlice<int2>(actionNodeBuffer.TempSourceNodes, startIdx, length);

            UnitState dummyUnitState = unitState;
            dummyUnitState.bonusActionPoints = unitState.bonusActionPoints - i;

            FixedList512Bytes<ActionID> actionList = new FixedList512Bytes<ActionID>();
            BitMath.GetActiveFlags(unitState.availableActionFlags, ref actionList);

            for (int k = 0; k < actionList.Length; k++)
            {
                ActionID singleAction = actionList[k];
                context.ActionID = singleAction;

                if (!UnitCostProcessor.HasEnoughResources(in dummyUnitState, singleAction)) continue;

                ActionConfigUtility.ActionItemConfig(singleAction, out bool requiresItem, out bool hasOptionalItem);

                if (requiresItem || hasOptionalItem)
                {
                    for (int slotIdx = 0; slotIdx < unitState.backpackSlots.Length; slotIdx++)
                    {
                        if (unitState.backpackSlots[slotIdx].IsEmpty) continue;

                        context.ItemUUID = unitState.backpackSlots[slotIdx].itemUUID;

                        ActionSimulationUtility.GetValidActionNodesAtPosition(
                            in battleState,
                            in globalData,
                            ref context,
                            in layerNodesSlice,
                            ref outActions
                        );
                    }

                    if (requiresItem) continue;
                }

                context.ItemUUID = 0;

                ActionSimulationUtility.GetValidActionNodesAtPosition(
                            in battleState,
                            in globalData,
                            ref context,
                            in layerNodesSlice,
                            ref outActions
                        );
            }
        }
    }
}