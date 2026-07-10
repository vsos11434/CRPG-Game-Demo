using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

public struct SharedGridData
{
    [NativeDisableContainerSafetyRestriction]
    public NativeArray<Node2DStaticState> StaticGrid;

    public int SizeX;
    public int SizeY;

    public FixedList32Bytes<int> FloorHeightDeltas;

    public bool IsAllocated => StaticGrid.IsCreated;
}

public static class GridPositionProcessor
{
    public static NativeArray<Node2DStaticState> GlobalStaticGrid;

    public static SharedGridData CachedSharedData;

    public static Node2D[,] GlobalGrid { get; private set; }
    public static int GridSizeX { get; private set; }
    public static int GridSizeY { get; private set; }

    public static int[] FloorHeightDeltas { get; private set; }

    public static FixedList32Bytes<int> GlobalFloorHeightDeltas;

    public static void InitializeGrid(Node2D[,] grid, int sizeX, int sizeY, int[] floorDeltas)
    {
        DisposeGrid();

        GlobalGrid = grid;

        CachedSharedData.SizeX = sizeX;
        CachedSharedData.SizeY = sizeY;
        GridSizeX = sizeX;
        GridSizeY = sizeY;
        FloorHeightDeltas = floorDeltas;

        CachedSharedData.FloorHeightDeltas = new FixedList32Bytes<int>();
        if (floorDeltas != null)
        {
            int maxCount = Mathf.Min(floorDeltas.Length, CachedSharedData.FloorHeightDeltas.Capacity);
            for (int i = 0; i < maxCount; i++)
            {
                CachedSharedData.FloorHeightDeltas.Add(floorDeltas[i]);
            }
        }

        if (GlobalStaticGrid.IsCreated)
        {
            GlobalStaticGrid.Dispose();
        }

        GlobalStaticGrid = new NativeArray<Node2DStaticState>(sizeX * sizeY, Allocator.Persistent);
        CachedSharedData.StaticGrid = GlobalStaticGrid;

        for (int x = 0; x < sizeX; x++)
        {
            for (int y = 0; y < sizeY; y++)
            {
                int index = GetFlatIndex(in CachedSharedData, x, y);
                if (grid[x, y] != null)
                {
                    GlobalStaticGrid[index] = grid[x, y].staticState;

                    CachedSharedData.StaticGrid[index] = grid[x, y].staticState;
                }
            }
        }
    }

    public static void DisposeGrid()
    {
        if (GlobalStaticGrid.IsCreated)
        {
            GlobalStaticGrid.Dispose();
        }

        GlobalStaticGrid = default;
        CachedSharedData.StaticGrid = default;
        GlobalGrid = null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsValid(in SharedGridData gridData, int x, int y)
    {
        return x >= 0 && x < gridData.SizeX && y >= 0 && y < gridData.SizeY;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetFlatIndex(int x, int y)
    {
        return y * GridSizeX + x;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetFlatIndex(in SharedGridData gridData, int x, int y)
    {
        return y * gridData.SizeX + x;
    }

    public static Node2DStaticState GetStaticState(int x, int y)
    {
        return GetStaticState(in CachedSharedData, x, y);
    }

    public static Node2DStaticState GetStaticState(in SharedGridData gridData, int x, int y)
    {
        if (!IsValid(in gridData, x, y)) return default;
        return gridData.StaticGrid[GetFlatIndex(in gridData, x, y)];
    }

    public static void UpdateLogicalPosition(ref BattleState context, int battleID, int newGridX, int newGridY)
    {
        if (!context.IsValidBattleID(battleID))
        {
            Debug.LogWarning($"Attempted to update position for invalid battleID: {battleID}");
            return;
        }
        ref UnitState state = ref context.GetUnitState(battleID);
        int oldX = state.gridX;
        int oldY = state.gridY;

        state.gridX = newGridX;
        state.gridY = newGridY;

        Node2DDynamicState oldDyn = context.GetDynamicState(oldX, oldY);
        if (oldDyn.occupyingUnitID == state.battleID)
        {
            FixedList32Bytes<int> occupants = new FixedList32Bytes<int>();
            int count = context.FindOccupyingUnit(oldX, oldY, ref occupants);

            if (count > 0)
            {
                oldDyn.occupyingUnitID = occupants[0];
            }
            else
            {
                oldDyn.occupyingUnitID = -1;
            }

            context.SetDynamicState(oldX, oldY, oldDyn);
        }

        Node2DDynamicState newDyn = context.GetDynamicState(newGridX, newGridY);
        ref UnitState prevState = ref context.GetUnitState(newDyn.occupyingUnitID);

        if (Unsafe.IsNullRef(ref prevState) || prevState.IsEmpty || prevState.isDead)
        {
            newDyn.occupyingUnitID = state.battleID;
            context.SetDynamicState(newGridX, newGridY, newDyn);
        }
    }

    public static Node2D GetLogicalNode(ref UnitState state)
    {
        if (state.IsEmpty) return null;

        return GetLogicalNode(state.gridX, state.gridY);
    }

    public static Node2D GetLogicalNode(int x, int y)
    {
        if (GlobalGrid == null) return null;

        int maxX = GlobalGrid.GetLength(0);
        int maxY = GlobalGrid.GetLength(1);

        if (x < 0 || x >= maxX || y < 0 || y >= maxY) return null;

        return GlobalGrid[x, y];
    }

    public static int GetFloorHeightDifference(in SharedGridData gridData, int floorA, int floorB)
    {
        if (gridData.FloorHeightDeltas.IsEmpty)
        {
            return 0;
        }

        int start = Mathf.Max(0, Mathf.Min(floorA, floorB));
        int end = Mathf.Max(0, Mathf.Max(floorA, floorB));

        end = Mathf.Min(end, gridData.FloorHeightDeltas.Length);

        int heightDifference = 0;
        for (int i = start; i < end; i++)
        {
            heightDifference += gridData.FloorHeightDeltas[i];
        }

        return heightDifference;
    }
}