using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using static Constants.Pathfinding;
using static PathfindingUtility;

[BurstCompile]
public struct ActionGatheringJob : IJobParallelFor
{
    [NativeDisableUnsafePtrRestriction]
    [ReadOnly]
    public unsafe AINode* CurrentBeamNodes;

    [ReadOnly] public SharedGridData GridData;
    [ReadOnly] public SharedItemDB ItemDB;
    [ReadOnly] public NativeArray<SurfaceData> SurfaceData;
    [ReadOnly] public NativeHashMap<int, UnitFactData> FactDataMap;

    public NativeStream.Writer ResultStream;

    public void Execute(int index)
    {
        ResultStream.BeginForEachIndex(index);

        unsafe
        {
            ref BattleState state = ref CurrentBeamNodes[index].state;
            GlobalData globalData = new GlobalData
            {
                GridData = GridData,
                ItemDB = ItemDB,
                SurfaceLookup = SurfaceData,
                UnitFactMap = FactDataMap
            };

            NativeList<ActionPayload> tempActions = new NativeList<ActionPayload>(Allocator.Temp);

            int maxGridSize = GridData.SizeX * GridData.SizeY;
            int maxPossibleStates = maxGridSize * (MaxPossibleJumps + 1);

            PathfindingWorkspace pfWorkspace = new PathfindingWorkspace();
            pfWorkspace.Initialize(maxPossibleStates, 128, maxGridSize, MaxPossibleJumps, Allocator.Temp);

            for (int p = 0; p < state.currentActiveBlockIDs.Length; p++)
            {
                int poolUnitID = state.currentActiveBlockIDs[p];
                tempActions.Clear();

                ActionNodeBuffer actionNodeBuffer = new ActionNodeBuffer(128, 128, Allocator.Temp);

                try
                {
                    ActionGatheringUtility.GetActionsForUnit(
ref state, poolUnitID, in globalData,
ref tempActions, ref pfWorkspace, ref actionNodeBuffer);

                    for (int a = 0; a < tempActions.Length; a++)
                    {
                        ResultStream.Write(tempActions[a]);
                    }
                }
                finally
                {
                    actionNodeBuffer.Dispose();
                }
            }

            pfWorkspace.Dispose();
            tempActions.Dispose();
        }

        ResultStream.EndForEachIndex();
    }

    public struct ActionNodeBuffer : IDisposable
    {
        public NativeList<int2> TempValidNodes;
        public NativeList<int2> TempSourceNodes;

        public bool IsCreated => TempSourceNodes.IsCreated && TempValidNodes.IsCreated;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Initialize(int validNodesCapacity, int sourceNodesCapacity, Allocator allocator)
        {
            if (!TempValidNodes.IsCreated) { TempValidNodes = new NativeList<int2>(validNodesCapacity, allocator); }
            if (!TempSourceNodes.IsCreated) { TempSourceNodes = new NativeList<int2>(sourceNodesCapacity, allocator); }
        }

        public ActionNodeBuffer(int validNodesCapacity = 128, int sourceNodesCapacity = 128, Allocator allocator = Allocator.Temp) : this()
        {
            Initialize(validNodesCapacity, sourceNodesCapacity, allocator);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void PrepareForNewGathering()
        {
            TempValidNodes.Clear();
            TempSourceNodes.Clear();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            if (TempSourceNodes.IsCreated) TempSourceNodes.Dispose();
            if (TempValidNodes.IsCreated) TempValidNodes.Dispose();
        }
    }
}