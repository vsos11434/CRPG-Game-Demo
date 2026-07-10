using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Grid2D : MonoBehaviour
{
    public static TurnManager Instance;

    [Header("Grid Settings")]
    public Vector2 gridWorldSize;

    public float nodeRadius;

    public LayerMask unitLayerMask;

    [Header("Tilemaps Setup")]
    public Tilemap[] groundLayers;

    public Tilemap[] highObstacleLayers; public Tilemap[] lowObstacleLayers;
    public Tilemap[] verticalWallLayers; public Tilemap[] edgeLayers; public Tilemap[] voidLayers;
    public TerrainType[] terrainLayers;
    public List<Node2D> path;

    public Node2D[,] gridNodes;

    private float nodeDiameter;
    public int gridSizeX, gridSizeY;

    [Header("Visual Height Settings")]
    public int[] floorHeightDeltas;

    [System.Serializable]
    public class TerrainType
    {
        public string name;
        public Tilemap[] tilemapsByFloor;
        public int movementPenalty;
    }

    private void Awake()
    {
        nodeDiameter = nodeRadius * 2;
        gridSizeX = Mathf.RoundToInt(gridWorldSize.x / nodeDiameter);
        gridSizeY = Mathf.RoundToInt(gridWorldSize.y / nodeDiameter);

        SurfaceRegistry.Initialize();
        CreateGrid();

        InitializeLadders();
    }

    private void OnDestroy()
    {
        GridPositionProcessor.DisposeGrid();
    }

    private void InitializeLadders()
    {
        LadderLink[] ladders = FindObjectsByType<LadderLink>(FindObjectsSortMode.None);

        foreach (var ladder in ladders)
        {
            ladder.InitializeLink(this);
        }
    }

    public int GetTotalLayerHeight(int targetFloor)
    {
        int totalHeight = 0;

        for (int i = 0; i < targetFloor; i++)
        {
            if (i < floorHeightDeltas.Length)
            {
                totalHeight += floorHeightDeltas[i];
            }
        }
        return totalHeight;
    }

    private void CreateGrid()
    {
        gridNodes = new Node2D[gridSizeX, gridSizeY];
        Vector3 worldBottomLeft = transform.position - Vector3.right * gridWorldSize.x / 2 - Vector3.up * gridWorldSize.y / 2;

        int maxCheckHeight = groundLayers != null ? groundLayers.Length - 1 : 0;

        int[] floorAbsoluteHeights = new int[maxCheckHeight + 1];
        for (int z = 0; z <= maxCheckHeight; z++)
        {
            floorAbsoluteHeights[z] = GetTotalLayerHeight(z);
        }

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int y = 0; y < gridSizeY; y++)
            {
                Vector3 flatWorldPoint = worldBottomLeft + Vector3.right * (x * nodeDiameter + nodeRadius) + Vector3.up * (y * nodeDiameter + nodeRadius);

                Node2DStaticState nodeState = new Node2DStaticState
                {
                    gridX = x,
                    gridY = y,
                    type = NodeType.Void,
                    isEdge = false,
                    worldPosition = flatWorldPoint,
                    floorHeight = 0,
                    nodeHeight = 0,
                    ladderTargetIndex = -1
                };

                for (int z = maxCheckHeight; z >= 0; z--)
                {
                    if (TryGetNodeInfo(flatWorldPoint, z, out NodeType detectedType, out bool isEdge))
                    {
                        nodeState.type = detectedType;
                        nodeState.isEdge = isEdge;
                        nodeState.floorHeight = z;
                        nodeState.nodeHeight = floorAbsoluteHeights[z];
                        break;
                    }
                }

                gridNodes[x, y] = new Node2D(nodeState);
            }
        }

        GridPositionProcessor.InitializeGrid(gridNodes, gridSizeX, gridSizeY, floorHeightDeltas);
    }

    private bool TryGetNodeInfo(Vector3 flatWorldPos, int z, out NodeType detectedType, out bool isEdge)
    {
        detectedType = NodeType.None;
        isEdge = false;

        if (CheckTileInLayer(verticalWallLayers, z, flatWorldPos)) detectedType = NodeType.VerticalWall;
        else if (CheckTileInLayer(highObstacleLayers, z, flatWorldPos)) detectedType = NodeType.HighObstacle;
        else if (CheckTileInLayer(lowObstacleLayers, z, flatWorldPos)) detectedType = NodeType.LowObstacle;
        else if (CheckTileInLayer(edgeLayers, z, flatWorldPos))
        {
            detectedType = NodeType.None;
            isEdge = true;
        }
        else if (CheckTileInLayer(groundLayers, z, flatWorldPos)) detectedType = NodeType.Ground;
        else if (CheckTileInLayer(voidLayers, z, flatWorldPos)) detectedType = NodeType.Void;
        else return false;
        return true;
    }

    private Node2D CheckNode(Vector3 flatWorldPos, int gridX, int gridY, int z, int absoluteHeight)
    {
        NodeType detectedType = NodeType.None;
        bool isEdge = false;

        if (CheckTileInLayer(verticalWallLayers, z, flatWorldPos)) detectedType = NodeType.VerticalWall;
        else if (CheckTileInLayer(highObstacleLayers, z, flatWorldPos)) detectedType = NodeType.HighObstacle;
        else if (CheckTileInLayer(lowObstacleLayers, z, flatWorldPos)) detectedType = NodeType.LowObstacle;
        else if (CheckTileInLayer(edgeLayers, z, flatWorldPos))
        {
            detectedType = NodeType.None;
            isEdge = true;
        }
        else if (CheckTileInLayer(groundLayers, z, flatWorldPos)) detectedType = NodeType.Ground;
        else if (CheckTileInLayer(voidLayers, z, flatWorldPos)) detectedType = NodeType.Void;
        else return null;

        Node2D newNode = new Node2D(detectedType, isEdge, flatWorldPos, gridX, gridY, 0, z, absoluteHeight);

        return newNode;
    }

    private bool CheckTileInLayer(Tilemap[] layers, int z, Vector3 worldPos)
    {
        if (layers == null || z < 0 || z >= layers.Length || layers[z] == null)
            return false;

        Tilemap targetMap = layers[z];

        Vector3Int cellPos = targetMap.WorldToCell(worldPos);

        return targetMap.HasTile(cellPos);
    }

    public Node2D NodeFromWorldPoint(Vector3 worldPosition)
    {
        float relX = worldPosition.x - transform.position.x + gridWorldSize.x / 2;
        float relY = worldPosition.y - transform.position.y + gridWorldSize.y / 2;

        float percentX = relX / gridWorldSize.x;
        float percentY = relY / gridWorldSize.y;

        percentX = Mathf.Clamp01(percentX);
        percentY = Mathf.Clamp01(percentY);

        int x = Mathf.FloorToInt(gridSizeX * percentX);
        int y = Mathf.FloorToInt(gridSizeY * percentY);

        if (x == gridSizeX) x--;
        if (y == gridSizeY) y--;

        return gridNodes[x, y];
    }

    public Node2D GetNode(int x, int y)
    {
        return PathfindingUtility.GetNode(gridNodes, x, y);
    }

    public Vector3 GetWorldPositionFromGrid(int gridX, int gridY)
    {
        Vector3 worldBottomLeft = transform.position
                          - Vector3.right * gridWorldSize.x / 2
                          - Vector3.up * gridWorldSize.y / 2;

        Vector3 flatWorldPoint = worldBottomLeft
                         + Vector3.right * (gridX * nodeDiameter + nodeRadius)
                         + Vector3.up * (gridY * nodeDiameter + nodeRadius);

        Vector3 visualWorldPos = flatWorldPoint;

        return visualWorldPos;
    }
}