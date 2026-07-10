using System;
using UnityEngine;

[Flags]
public enum SurfaceType : byte
{
    None = 0, Fire = 1 << 0, Acid = 1 << 1, Water = 1 << 2, Ice = 1 << 3, Poison = 1 << 4, ElectrifiedWater = 1 << 5, Blood = 1 << 6, Oil = 1 << 7
}

public enum NodeType
{
    Void, Ground, HighObstacle, LowObstacle, VerticalWall, None
}

public class Node2D
{
    public Node2DStaticState staticState;

    public Node2D(Node2DStaticState _staticState)
    {
        this.staticState = _staticState;
    }

    public Node2D(NodeType _type, bool _isEdge, Vector3 _worldPos, int _gridX, int _gridY, int _penalty, int _floorHeight, int _nodeHeight)
    {
        this.staticState = new Node2DStaticState
        {
            type = _type,
            isEdge = _isEdge,
            worldPosition = _worldPos,
            gridX = _gridX,
            gridY = _gridY,
            floorHeight = _floorHeight,
            nodeHeight = _nodeHeight,
            ladderTargetIndex = -1
        };
    }

    public int gridX => staticState.gridX;
    public int gridY => staticState.gridY;
    public Vector3 worldPosition => staticState.worldPosition;
    public int floorHeight => staticState.floorHeight;
    public int nodeHeight => staticState.nodeHeight;

    public NodeType type => staticState.type;
    public bool isEdge => staticState.isEdge;

    public bool isWalkable => (type == NodeType.Ground);
    public bool isHighObstacle => (type == NodeType.HighObstacle);
    public bool isLowObstacle => (type == NodeType.LowObstacle);
    public bool isVerticalWall => (type == NodeType.VerticalWall);
    public bool isVoid => (type == NodeType.Void);

    public Node2D ladderConnection
    {
        get
        {
            int targetIndex = staticState.ladderTargetIndex;
            if (targetIndex == -1) return null;

            int w = GridPositionProcessor.GridSizeX;
            return GridPositionProcessor.GetLogicalNode(targetIndex % w, targetIndex / w);
        }
        set
        {
            int targetIndex = (value != null) ? GridPositionProcessor.GetFlatIndex(value.gridX, value.gridY) : -1;

            int myIndex = GridPositionProcessor.GetFlatIndex(this.gridX, this.gridY);
            var state = GridPositionProcessor.GlobalStaticGrid[myIndex];
            state.ladderTargetIndex = targetIndex;
            GridPositionProcessor.GlobalStaticGrid[myIndex] = state;

            this.staticState.ladderTargetIndex = targetIndex;
        }
    }

    public int occupyingUnitID
    {
        get => TurnManager.Instance.GetNodeOccupant(gridX, gridY);
        set => TurnManager.Instance.SetNodeOccupant(gridX, gridY, value);
    }

    public Unit occupyingUnit
    {
        get
        {
            if (occupyingUnitID == -1) return null;
            if (TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat)
                return TurnManager.Instance.GetAvatarByBattleID(occupyingUnitID);
            return UnitRegistry.GetAvatar(occupyingUnitID);
        }
        set
        {
            if (value == null) { occupyingUnitID = -1; return; }
            if (TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat)
                occupyingUnitID = value.battleID;
            else
                occupyingUnitID = UnitRegistry.GetIdByAvatar(value);
        }
    }

    public SurfaceType currentSurface
    {
        get
        {
            var context = TurnManager.Instance?.RealBattleState;
            if (context == null || !context.Value.dynamicGridStates.IsCreated) return SurfaceType.None;
            return context.Value.GetDynamicState(gridX, gridY).currentSurface;
        }
        set
        {
            var context = TurnManager.Instance?.RealBattleState;
            if (context == null || !context.Value.dynamicGridStates.IsCreated) return;
            var state = context.Value.GetDynamicState(gridX, gridY);
            state.surfaceInstance.type = value;
            context.Value.SetDynamicState(gridX, gridY, state);
        }
    }

    public int surfaceDuration
    {
        get
        {
            var context = TurnManager.Instance?.RealBattleState;
            if (context == null || !context.Value.dynamicGridStates.IsCreated) return 0;
            return context.Value.GetDynamicState(gridX, gridY).surfaceDuration;
        }
        set
        {
            var context = TurnManager.Instance?.RealBattleState;
            if (context == null || !context.Value.dynamicGridStates.IsCreated) return;
            var state = context.Value.GetDynamicState(gridX, gridY);
            state.surfaceInstance.remainingDuration = (byte)value;
            context.Value.SetDynamicState(gridX, gridY, state);
        }
    }

    public bool IsWalkableAndEmpty() => isWalkable && occupyingUnitID == -1;

    public Vector2Int GetGridPos() => new Vector2Int(gridX, gridY);

    public Node2D Clone() => new Node2D(this.staticState);
}