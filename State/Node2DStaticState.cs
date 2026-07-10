using System;
using UnityEngine;

[Serializable]
public struct Node2DStaticState
{
    public int gridX;
    public int gridY;

    public Vector3 worldPosition; public int floorHeight;
    public int nodeHeight;

    public NodeType type;
    public bool isEdge;

    public int ladderTargetIndex;

    public bool isWalkable => type == NodeType.Ground;
    public bool isHighObstacle => type == NodeType.HighObstacle;
    public bool isLowObstacle => type == NodeType.LowObstacle;
    public bool isVerticalWall => type == NodeType.VerticalWall;
    public bool isVoid => type == NodeType.Void;
}