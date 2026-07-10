using System.Collections.Generic;
using UnityEngine;

public class PathfindingSystem : MonoBehaviour
{
    public static PathfindingSystem Instance { get; private set; }

    public Grid2D grid;

    private void Awake()
    {
        if (Instance != null)
        {
            Debug.LogError("There's more than one PathfindingSystem! " + transform + " - " + Instance);
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (grid == null) grid = GetComponent<Grid2D>();
        if (grid == null) grid = FindFirstObjectByType<Grid2D>();
    }

    public List<Node2D> FindPath(Vector3 startPos, Vector3 targetPos, Transform seeker, bool canPassAllies, bool canPassEnemies, int threatPenaltyWeight = 0, int maxPhysicalCost = int.MaxValue, Node2D ignoreOccupantNode = null)
    {
        Unit seekerUnit = seeker.GetComponent<Unit>();
        PathfindingUtility.FindPath(ref TurnManager.Instance.RealBattleState, grid.NodeFromWorldPoint(startPos), grid.NodeFromWorldPoint(targetPos), seekerUnit.GetStateRef().battleID, threatPenaltyWeight, maxPhysicalCost, ignoreOccupantNode);
        return null;
    }

    public enum RangePattern
    {
        Diamond, Cross, Square
    }

    public List<Node2D> GetNodesInCombatRange(
Node2D startNode,
int maxRange,
int minRange = 0,
bool allowCrossFloor = true,
bool needsLineOfSight = true,
RangePattern pattern = RangePattern.Diamond
)
    {
        return PathfindingUtility.GetNodesInCombatRange(grid.gridNodes, startNode, maxRange, minRange, allowCrossFloor, needsLineOfSight, (global::RangePattern)pattern);
    }

    public HashSet<Node2D> GetReachableNodes(Node2D startNode, int moveRange)
    {
        return PathfindingUtility.GetReachableNodes(grid.gridNodes, startNode, moveRange);
    }
}