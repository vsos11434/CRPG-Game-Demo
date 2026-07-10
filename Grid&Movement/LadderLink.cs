using UnityEngine;

public class LadderLink : MonoBehaviour
{
    [Header("连接设置")]
    public Vector2Int bottomTileCoords;

    public Vector2Int topTileCoords;

    [Header("调试/引用")]
    public Node2D bottomNode;

    public Node2D topNode;

    public void InitializeLink(Grid2D grid)
    {
        bottomNode = grid.GetNode(bottomTileCoords.x, bottomTileCoords.y);
        topNode = grid.GetNode(topTileCoords.x, topTileCoords.y);

        if (bottomNode != null)
            bottomNode.ladderConnection = topNode;

        if (topNode != null)
            topNode.ladderConnection = bottomNode;

        if (bottomNode != null)
        {
            transform.position = bottomNode.worldPosition;
        }
    }
}