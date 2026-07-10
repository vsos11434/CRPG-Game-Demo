using UnityEngine;

public class SurfaceDebugPlacer : MonoBehaviour
{
    [Header("Debug Settings")]
    public SurfaceType surfaceToPlace = SurfaceType.Fire;

    [Range(1, 10)]
    public int duration = 3;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Vector3 targetWorldPos;

            targetWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            targetWorldPos.z = 0f;

            PlaceSurfaceAt(targetWorldPos);
        }

        if (Input.GetMouseButtonDown(1))
        {
            Vector3 targetWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            targetWorldPos.z = 0f;

            SurfaceType temp = surfaceToPlace;
            surfaceToPlace = SurfaceType.None;
            PlaceSurfaceAt(targetWorldPos);
            surfaceToPlace = temp;
        }
    }

    private void PlaceSurfaceAt(Vector3 worldPos)
    {
        if (TurnManager.Instance == null || TurnManager.Instance.grid == null)
        {
            Debug.LogWarning("TurnManager 或 Grid 未初始化！");
            return;
        }

        Node2D node = TurnManager.Instance.grid.NodeFromWorldPoint(worldPos);

        if (node == null) return;
        if (!node.isWalkable)
        {
            Debug.Log($"节点 ({node.gridX}, {node.gridY}) 不可行走，无法放置地表。");
            return;
        }

        SurfaceType oldSurface = node.currentSurface; node.currentSurface = surfaceToPlace;
        node.surfaceDuration = duration;

        SurfaceChangeContext context = new SurfaceChangeContext
        {
            Node = node,
            OldSurface = oldSurface,
            NewSurface = surfaceToPlace
        };

        CombatEvent.TriggerNodeSurfaceChanged(context);

        Debug.Log($"【Debug】已在格子 ({node.gridX}, {node.gridY}) 放置地表: {surfaceToPlace}，持续回合: {duration}");
    }
}