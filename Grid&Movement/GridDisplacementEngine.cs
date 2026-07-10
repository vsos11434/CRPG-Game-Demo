using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Mathematics;

public struct DisplacementResult
{
    public FixedList64Bytes<int2> PathSteps;

    public int2 FinalGrid;

    public int FinalFloor;

    public bool IsInstantKilled;

    public int2 ObstacleGrid;

    public void Initialize(int2 startGrid, int startFloor)
    {
        PathSteps = new FixedList64Bytes<int2>();
        FinalGrid = startGrid;
        FinalFloor = startFloor;
        IsInstantKilled = false;
        ObstacleGrid = new int2(-1, -1);
    }
}

public static class GridDisplacementEngine
{
    private static bool IsValidUnitOnGrid(ref BattleState context, int gridX, int gridY, int pusherID)
    {
        Node2DDynamicState dynState = context.GetDynamicState(gridX, gridY);

        int occID = dynState.occupyingUnitID;

        if (occID == -1 || occID == 0 || occID == pusherID)
            return false;

        ref UnitState occUnit = ref context.GetUnitState(occID);
        if (Unsafe.IsNullRef(ref occUnit) || occUnit.IsEmpty || occUnit.isDead)
            return false;

        return true;
    }

    public static DisplacementResult CalculatePushTrajectory(ref BattleState context, int pusherID, int2 startGrid, int2 direction, in SharedGridData gridData)
    {
        DisplacementResult result = new DisplacementResult();

        Node2DStaticState startStatic = GridPositionProcessor.GetStaticState(in gridData, startGrid.x, startGrid.y);
        int startFloor = startStatic.floorHeight;

        result.Initialize(startGrid, startFloor);

        int checkX = startGrid.x + direction.x;
        int checkY = startGrid.y + direction.y;

        bool isOccupiedByOther = IsValidUnitOnGrid(ref context, checkX, checkY, pusherID);

        if (isOccupiedByOther)
        {
            result.ObstacleGrid = new int2(checkX, checkY);
            return result;
        }

        Node2DStaticState checkStatic = GridPositionProcessor.GetStaticState(in gridData, checkX, checkY);

        if (checkStatic.isHighObstacle || checkStatic.isVerticalWall || checkStatic.isLowObstacle || (checkStatic.isEdge && checkStatic.floorHeight > startFloor))
        {
            result.ObstacleGrid = new int2(checkX, checkY);
            return result;
        }

        if (checkStatic.isWalkable && !checkStatic.isEdge)
        {
            result.FinalGrid = new int2(checkX, checkY);
            result.FinalFloor = checkStatic.floorHeight;
            result.PathSteps.Add(result.FinalGrid);
            return result;
        }

        if (checkStatic.isVoid)
        {
            result.FinalGrid = new int2(checkX, checkY);
            result.FinalFloor = checkStatic.floorHeight;
            result.IsInstantKilled = true;
            result.PathSteps.Add(result.FinalGrid);
            return result;
        }

        if (checkStatic.isEdge)
        {
            int2 checkPos = new int2(checkX, checkY);
            result.PathSteps.Add(checkPos);

            int2 lastEdgePos = CalculateEdgeSlidePath(checkPos, direction, startFloor, ref result.PathSteps, out Node2DStaticState breakNode, in gridData);

            if (breakNode.floorHeight == startFloor)
            {
                int2 breakPos = new int2(breakNode.gridX, breakNode.gridY);
                if (breakNode.isHighObstacle || breakNode.isLowObstacle || (breakNode.isVerticalWall && breakNode.floorHeight > checkStatic.floorHeight))
                {
                    result.FinalGrid = lastEdgePos;
                    result.ObstacleGrid = breakPos;
                    result.IsInstantKilled = true; return result;
                }
                else if (breakNode.isWalkable)
                {
                    result.FinalGrid = breakPos;
                    result.FinalFloor = breakNode.floorHeight;
                    result.PathSteps.Add(breakPos);
                    return result;
                }
            }

            int nextFloor = startFloor - 1;
            int heightYOffset = GridPositionProcessor.GetFloorHeightDifference(in gridData, startFloor, nextFloor);

            int finalX = lastEdgePos.x + direction.x;
            int finalY = lastEdgePos.y + direction.y - heightYOffset;

            RecursiveFallCheck(ref context, finalX, finalY, startFloor - 1, direction, ref result, startFloor, pusherID, in gridData);
        }

        return result;
    }

    private static void RecursiveFallCheck(ref BattleState context, int x, int y, int checkFloor, int2 dir, ref DisplacementResult currentResult, int startFloor, int pusherID, in SharedGridData gridData)
    {
        if (checkFloor < 0)
        {
            Node2DStaticState bottomStatic = GridPositionProcessor.GetStaticState(in gridData, x, y);

            currentResult.IsInstantKilled = true;
            currentResult.FinalGrid = new int2(x, y);
            if (bottomStatic.isVoid) currentResult.PathSteps.Add(currentResult.FinalGrid);
            return;
        }

        Node2DStaticState landingStatic = GridPositionProcessor.GetStaticState(in gridData, x, y);

        if (landingStatic.isVerticalWall)
        {
            RecursiveFallCheck(ref context, x + dir.x, y + dir.y, checkFloor, dir, ref currentResult, startFloor, pusherID, in gridData);
            return;
        }

        if (landingStatic.floorHeight == checkFloor)
        {
            if (landingStatic.isVoid || landingStatic.isHighObstacle || landingStatic.isLowObstacle)
            {
                currentResult.IsInstantKilled = true;
                currentResult.FinalGrid = new int2(x, y);
                currentResult.FinalFloor = landingStatic.floorHeight;
                currentResult.PathSteps.Add(currentResult.FinalGrid);
                return;
            }
            else if (landingStatic.isEdge)
            {
                currentResult.PathSteps.Add(new int2(x, y));
                int2 nextEdgePos = CalculateEdgeSlidePath(new int2(x, y), dir, landingStatic.floorHeight, ref currentResult.PathSteps, out Node2DStaticState breakNode, in gridData);

                int currentFloor = landingStatic.floorHeight;
                int nextFloor = currentFloor - 1;
                int heightYOffset = GridPositionProcessor.GetFloorHeightDifference(in gridData, currentFloor, nextFloor);

                int nextFallX = nextEdgePos.x + dir.x;
                int nextFallY = nextEdgePos.y + dir.y - heightYOffset;

                RecursiveFallCheck(ref context, nextFallX, nextFallY, landingStatic.floorHeight - 1, dir, ref currentResult, startFloor, pusherID, in gridData);
                return;
            }
            else if (landingStatic.isWalkable)
            {
                currentResult.FinalGrid = new int2(x, y);
                currentResult.FinalFloor = landingStatic.floorHeight;
                currentResult.PathSteps.Add(currentResult.FinalGrid);

                if (IsValidUnitOnGrid(ref context, x, y, pusherID))
                {
                    currentResult.ObstacleGrid = new int2(x, y);
                }
                return;
            }
        }

        RecursiveFallCheck(ref context, x, y, checkFloor - 1, dir, ref currentResult, startFloor, pusherID, in gridData);
    }

    private static int2 CalculateEdgeSlidePath(int2 startEdgePos, int2 direction, int edgeFloor, ref FixedList64Bytes<int2> pathSteps, out Node2DStaticState breakNode, in SharedGridData gridData)
    {
        int2 currentPos = startEdgePos;

        while (true)
        {
            int nextX = currentPos.x + direction.x;
            int nextY = currentPos.y + direction.y;

            Node2DStaticState nextStatic = GridPositionProcessor.GetStaticState(in gridData, nextX, nextY);

            if (nextStatic.isEdge && nextStatic.floorHeight == edgeFloor && !nextStatic.isHighObstacle && !nextStatic.isVerticalWall)
            {
                int2 nextPos = new int2(nextX, nextY);
                if (pathSteps.Length < pathSteps.Capacity)
                {
                    pathSteps.Add(nextPos);
                }
                currentPos = nextPos;
            }
            else
            {
                breakNode = nextStatic;
                break;
            }
        }
        return currentPos;
    }
}