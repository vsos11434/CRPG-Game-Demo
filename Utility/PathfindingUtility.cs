using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using static Constants.BattleConfig;
using static Constants.Pathfinding;

public static class PathfindingUtility
{
    private const int BASE_MOVE_COST = 10;

    public static List<Node2D> FindPath(
        ref BattleState battleState,
        Node2D startNode,
        Node2D targetNode,
        int seekerBattleID,
        float threatPenaltyWeight = 0f,
        int maxMovePoints = int.MaxValue,
        Node2D ignoreOccupantNode = null)
    {
        List<Node2D> resultPath = new List<Node2D>();
        NativeList<int2> nativeResultPath = new NativeList<int2>(Allocator.Temp);

        try
        {
            if (startNode == null || targetNode == null)
            {
                Debug.LogError("FindPath: Invalid input parameters.");
                return resultPath;
            }

            int ignorableBattleID = 0;

            if (ignoreOccupantNode != null)
            {
                ignorableBattleID = battleState.GetDynamicState(ignoreOccupantNode.gridX, ignoreOccupantNode.gridY).occupyingUnitID;
            }

            FindPath(
                ref battleState,
                new int2(startNode.gridX, startNode.gridY),
                new int2(targetNode.gridX, targetNode.gridY),
                seekerBattleID,
                in GridPositionProcessor.CachedSharedData,
                in SurfaceRegistry.SurfaceLookup,
                ref nativeResultPath, threatPenaltyWeight,
                maxMovePoints,
                ignorableBattleID);

            for (int i = 0; i < nativeResultPath.Length; i++)
            {
                int2 pos = nativeResultPath[i];
                Node2D node = GridPositionProcessor.GetLogicalNode(pos.x, pos.y);
                if (node != null)
                {
                    resultPath.Add(node);
                }
            }
        }
        finally
        {
            if (nativeResultPath.IsCreated)
            {
                nativeResultPath.Dispose();
            }
        }

        return resultPath;
    }

    public struct PathNodeElement : IComparable<PathNodeElement>
    {
        public int flatIndex;
        public float priority;

        public int CompareTo(PathNodeElement other) => priority.CompareTo(other.priority);
    }

    public struct PathNodeState
    {
        public int parentIndex;
        public int gCost;
    }

    public struct PathNodeComparer : IComparer<PathNodeElement>
    {
        public int Compare(PathNodeElement x, PathNodeElement y)
        {
            return x.priority.CompareTo(y.priority);
        }
    }

    public static void FindPath(
ref BattleState battleState,
int2 startPos,
int2 targetPos,
int seekerBattleID,
in SharedGridData gridData,
in NativeArray<SurfaceData> surfaceLookUp,
ref NativeList<int2> resultPath,
float threatPenaltyWeight = 0f,
int maxMovePoints = int.MaxValue,
int ignorableBattleID = 0)
    {
        resultPath.Clear();
        int maxPhysicalCost = maxMovePoints * BaseMoveCost;
        int startFlat = startPos.y * gridData.SizeX + startPos.x;
        int targetFlat = targetPos.y * gridData.SizeX + targetPos.x;

        Node2DStaticState targetStaticNode = GridPositionProcessor.GetStaticState(in gridData, targetPos.x, targetPos.y);
        Node2DDynamicState targetDynamicNode = battleState.GetDynamicState(targetPos.x, targetPos.y, in gridData);

        if (!(targetStaticNode.type == NodeType.Ground)) return;

        if (battleState.IsValidBattleID(targetDynamicNode.occupyingUnitID))
        {
            return;
        }

        var openSet = new NativeHeap<PathNodeElement, PathNodeComparer>(Allocator.Temp, 128);
        var nodeStates = new NativeHashMap<int, PathNodeState>(128, Allocator.Temp);
        var closedSet = new NativeHashSet<int>(128, Allocator.Temp);
        var neighborIndices = new FixedList32Bytes<int>();

        try
        {
            ref UnitState seekerState = ref battleState.GetUnitState(seekerBattleID);

            nodeStates.Add(startFlat, new PathNodeState { parentIndex = -1, gCost = 0 });
            int initialH = GetTileDistance(startFlat, targetFlat, in gridData) * BASE_MOVE_COST;
            openSet.Insert(new PathNodeElement { flatIndex = startFlat, priority = initialH * 0.0001f });

            while (openSet.Count > 0)
            {
                PathNodeElement currentElement = openSet.Pop();
                int currentIndex = currentElement.flatIndex;

                if (closedSet.Contains(currentIndex)) continue;
                closedSet.Add(currentIndex);

                if (currentIndex == targetFlat)
                {
                    int curr = targetFlat;
                    while (curr != startFlat)
                    {
                        int cx = curr % gridData.SizeX;
                        int cy = curr / gridData.SizeX;
                        resultPath.Add(new int2(cx, cy));

                        curr = nodeStates[curr].parentIndex;
                    }

                    resultPath.Add(startPos);

                    for (int i = 0; i < resultPath.Length / 2; i++)
                    {
                        int2 temp = resultPath[i];
                        resultPath[i] = resultPath[resultPath.Length - 1 - i];
                        resultPath[resultPath.Length - 1 - i] = temp;
                    }
                    break;
                }

                PathNodeState currentState = nodeStates[currentIndex];

                GetNeighbors(currentIndex, in gridData, ref neighborIndices);

                for (int i = 0; i < neighborIndices.Length; i++)
                {
                    int neighborIndex = neighborIndices[i];

                    if (closedSet.Contains(neighborIndex)) continue;

                    Node2DStaticState neighborStatic = gridData.StaticGrid[neighborIndex];
                    if (neighborStatic.type != NodeType.Ground) continue;

                    int nx = neighborIndex % gridData.SizeX;
                    int ny = neighborIndex / gridData.SizeX;
                    Node2DDynamicState neighborDynamic = battleState.GetDynamicState(nx, ny);

                    if (neighborDynamic.occupyingUnitID != -1 && neighborDynamic.occupyingUnitID != ignorableBattleID)
                        continue;

                    int dynamicSurfacePenalty = surfaceLookUp[(int)neighborDynamic.currentSurface].movementPenalty;

                    int stepPhysicalCost = (GetTileDistance(currentIndex, neighborIndex, in gridData) * BASE_MOVE_COST) + dynamicSurfacePenalty;
                    int newMovementCost = currentState.gCost + stepPhysicalCost;

                    if (newMovementCost > maxPhysicalCost) continue;

                    bool isRecorded = nodeStates.TryGetValue(neighborIndex, out PathNodeState neighborState);

                    if (!isRecorded || newMovementCost < neighborState.gCost)
                    {
                        neighborState.parentIndex = currentIndex;
                        neighborState.gCost = newMovementCost;

                        if (isRecorded) nodeStates[neighborIndex] = neighborState;
                        else nodeStates.Add(neighborIndex, neighborState);

                        int hCost = GetTileDistance(neighborIndex, targetFlat, in gridData) * BASE_MOVE_COST;
                        float newPriority = newMovementCost + (hCost * 0.0001f);

                        openSet.Insert(new PathNodeElement { flatIndex = neighborIndex, priority = newPriority });
                    }
                }
            }
        }
        finally
        {
            openSet.Dispose();
            nodeStates.Dispose();
            closedSet.Dispose();
        }
    }

    public static int GetTileDistance(Node2D nodeA, Node2D nodeB)
    {
        int dstX = Mathf.Abs(nodeA.gridX - nodeB.gridX);
        int heightA = nodeA.nodeHeight;
        int heightB = nodeB.nodeHeight;
        int yOffset = heightB - heightA; int hDiff = Mathf.Abs(yOffset);

        int logicalY_B = nodeB.gridY - yOffset;

        int logicalDstY = Mathf.Abs(nodeA.gridY - logicalY_B);

        return dstX + logicalDstY + hDiff;
    }

    public static int GetTileDistance(int2 posA, int2 posB, in SharedGridData gridData)
    {
        Node2DStaticState stateA = gridData.StaticGrid[posA.y * gridData.SizeX + posA.x];
        Node2DStaticState stateB = gridData.StaticGrid[posB.y * gridData.SizeX + posB.x];

        int dstX = Mathf.Abs(posA.x - posB.x);

        int heightA = stateA.nodeHeight;
        int heightB = stateB.nodeHeight;
        int yOffset = heightB - heightA; int hDiff = Mathf.Abs(yOffset);

        int logicalY_B = posB.y - yOffset;

        int logicalDstY = Mathf.Abs(posA.y - logicalY_B);

        return dstX + logicalDstY + hDiff;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetTileDistance(int flatIndexA, int flatIndexB, in SharedGridData gridData)
    {
        Node2DStaticState stateA = gridData.StaticGrid[flatIndexA];
        Node2DStaticState stateB = gridData.StaticGrid[flatIndexB];

        int dstX = Mathf.Abs(stateA.gridX - stateB.gridX);

        int yOffset = stateB.nodeHeight - stateA.nodeHeight;
        int hDiff = Mathf.Abs(yOffset);

        int logicalY_B = stateB.gridY - yOffset;
        int logicalDstY = Mathf.Abs(stateA.gridY - logicalY_B);

        return dstX + logicalDstY + hDiff;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void GetSearchBoundingBox(
    int startX, int startY, int startHeight, int maxRange,
    int gridSizeX, int gridSizeY,
    out int minX, out int maxX, out int minY, out int maxY)
    {
        int searchRadiusX = maxRange + startHeight;
        int searchRadiusY = maxRange + (startHeight * 2);

        minX = math.max(0, startX - searchRadiusX);
        maxX = math.min(gridSizeX - 1, startX + searchRadiusX);
        minY = math.max(0, startY - searchRadiusY);
        maxY = math.min(gridSizeY - 1, startY + searchRadiusY);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool CheckEffectiveRange(
    int startX, int startY, int startHeight,
    int targetX, int targetY, int targetHeight,
    int maxRange, RangePattern pattern,
    out int manhattanDist, out int chebyshevDist)
    {
        int heightDiff = math.abs(targetHeight - startHeight);
        int effectiveMaxRange = maxRange;
        int virtualStartY = startY;

        if (targetHeight > startHeight)
        {
            effectiveMaxRange -= heightDiff;
            virtualStartY += heightDiff;
        }
        else if (targetHeight < startHeight)
        {
            effectiveMaxRange += heightDiff;
            virtualStartY -= heightDiff;
        }

        manhattanDist = math.abs(targetX - startX) + math.abs(targetY - virtualStartY);
        chebyshevDist = math.max(math.abs(targetX - startX), math.abs(targetY - virtualStartY));

        if (effectiveMaxRange < 0) return false;

        if (pattern == RangePattern.Diamond)
        {
            return manhattanDist <= effectiveMaxRange;
        }
        else if (pattern == RangePattern.Square)
        {
            return chebyshevDist <= effectiveMaxRange;
        }
        else if (pattern == RangePattern.Cross)
        {
            bool onAxis = (targetX == startX) || (targetY == virtualStartY);
            return onAxis && (manhattanDist <= effectiveMaxRange);
        }

        return false;
    }

    private static readonly int[] xDirs = { 0, 0, 1, -1 };
    private static readonly int[] yDirs = { 1, -1, 0, 0 };

    private static List<Node2D> GetNeighbors(Node2D[,] gridNodes, Node2D node)
    {
        List<Node2D> neighbors = new List<Node2D>();

        int width = gridNodes.GetLength(0);
        int height = gridNodes.GetLength(1);

        for (int i = 0; i < 4; i++)
        {
            int checkX = node.gridX + xDirs[i];
            int checkY = node.gridY + yDirs[i];

            if (checkX >= 0 && checkX < width && checkY >= 0 && checkY < height)
            {
                Node2D neighbor = gridNodes[checkX, checkY];
                neighbors.Add(neighbor);
            }
        }

        if (node.ladderConnection != null)
        {
            neighbors.Add(node.ladderConnection);
        }

        return neighbors;
    }

    public static void GetNodesInCombatRange(
in SharedGridData gridData,
in Node2DStaticState startState,
int maxRange,
ref NativeList<int2> result,
int minRange = 0,
bool allowCrossFloor = true,
bool needsLineOfSight = true,
RangePattern pattern = RangePattern.Diamond)
    {
        result.Clear();

        NativeArray<Node2DStaticState> staticGrid = gridData.StaticGrid;
        int gridSizeX = gridData.SizeX;
        int gridSizeY = gridData.SizeY;

        int startX = startState.gridX;
        int startY = startState.gridY;
        int startFloor = startState.floorHeight;
        int startHeight = startState.nodeHeight;

        GetSearchBoundingBox(startX, startY, startHeight, maxRange, gridSizeX, gridSizeY,
out int minX, out int maxX, out int minY, out int maxY);

        for (int y = minY; y <= maxY; y++)
        {
            int rowOffset = y * gridSizeX;
            for (int x = minX; x <= maxX; x++)
            {
                int flatIndex = rowOffset + x;
                Node2DStaticState targetState = staticGrid[flatIndex];

                if (targetState.type != NodeType.Ground) continue;
                if (!allowCrossFloor && targetState.floorHeight != startFloor) continue;

                if (!CheckEffectiveRange(startX, startY, startHeight, x, y, targetState.nodeHeight,
    maxRange, pattern, out int manhattanDist, out int chebyshevDist))
                {
                    continue;
                }

                if (minRange > 0)
                {
                    int distForMinRange = (pattern == RangePattern.Square) ? chebyshevDist : manhattanDist;
                    if (distForMinRange < minRange) continue;
                }

                if (needsLineOfSight)
                {
                    if (!CheckLineOfSight(gridData, startState, targetState)) continue;
                }

                result.Add(new int2(x, y));
            }
        }
    }

    public static bool CheckLineOfSight(
in SharedGridData gridData,
Node2DStaticState start,
Node2DStaticState end)
    {
        NativeArray<Node2DStaticState> staticGrid = gridData.StaticGrid;
        int gridSizeX = gridData.SizeX;
        int gridSizeY = gridData.SizeY;

        if (start.gridX == end.gridX && start.gridY == end.gridY) return true;

        int maxHeight = math.max(start.nodeHeight, end.nodeHeight);

        int x = start.gridX;
        int y = start.gridY;
        int endX = end.gridX;
        int endY = end.gridY;

        int stepX = (endX > x) ? 1 : -1;
        int stepY = (endY > y) ? 1 : -1;

        float startPosX = x + 0.5f;
        float startPosY = y + 0.5f;
        float endPosX = endX + 0.5f;
        float endPosY = endY + 0.5f;

        float dirX = endPosX - startPosX;
        float dirY = endPosY - startPosY;

        if (dirX == 0) dirX = 1e-6f;
        if (dirY == 0) dirY = 1e-6f;

        float tDeltaX = math.abs(1.0f / dirX);
        float tDeltaY = math.abs(1.0f / dirY);

        float tMaxX, tMaxY;

        if (stepX > 0) tMaxX = (math.floor(startPosX) + 1.0f - startPosX) * tDeltaX;
        else tMaxX = (startPosX - math.floor(startPosX)) * tDeltaX;

        if (stepY > 0) tMaxY = (math.floor(startPosY) + 1.0f - startPosY) * tDeltaY;
        else tMaxY = (startPosY - math.floor(startPosY)) * tDeltaY;

        int maxSteps = math.abs(endX - x) + math.abs(endY - y) + 10;

        for (int i = 0; i < maxSteps; i++)
        {
            int flatIndex = y * gridSizeX + x;
            Node2DStaticState current = staticGrid[flatIndex];

            if (!(current.gridX == start.gridX && current.gridY == start.gridY) &&
    !(current.gridX == end.gridX && current.gridY == end.gridY))
            {
                if (IsBlockingStatic(current, maxHeight)) return false;
            }

            if (x == endX && y == endY) break;

            if (tMaxX < tMaxY)
            {
                tMaxX += tDeltaX;
                x += stepX;
            }
            else if (tMaxX > tMaxY)
            {
                tMaxY += tDeltaY;
                y += stepY;
            }
            else
            {
                int indexA = y * gridSizeX + (x + stepX);
                int indexB = (y + stepY) * gridSizeX + x;

                Node2DStaticState neighborA = staticGrid[indexA];
                Node2DStaticState neighborB = staticGrid[indexB];

                if (IsBlockingStatic(neighborA, maxHeight) && IsBlockingStatic(neighborB, maxHeight)) return false;

                tMaxX += tDeltaX;
                x += stepX;
                tMaxY += tDeltaY;
                y += stepY;
            }
        }

        return true;
    }

    private static bool IsBlockingStatic(Node2DStaticState state, int maxHeight)
    {
        if (state.type == NodeType.HighObstacle) return true;

        if (state.type == NodeType.LowObstacle && state.nodeHeight > maxHeight) return true;
        if (state.type == NodeType.VerticalWall && state.nodeHeight > maxHeight) return true;
        if (state.isEdge && state.nodeHeight > maxHeight) return true;
        if (state.nodeHeight > maxHeight) return true;

        return false;
    }

    public static List<Node2D> GetNodesInCombatRange(
Node2D[,] gridNodes,
Node2D startNode,
int maxRange,
int minRange = 0,
bool allowCrossFloor = true,
bool needsLineOfSight = true,
RangePattern pattern = RangePattern.Diamond)
    {
        List<Node2D> finalResult = new List<Node2D>();
        NativeList<int2> nativeResult = new NativeList<int2>(Allocator.Temp);

        try
        {
            GetNodesInCombatRange(
    GridPositionProcessor.CachedSharedData,
    startNode.staticState,
    maxRange,
    ref nativeResult,
    minRange,
    allowCrossFloor,
    needsLineOfSight,
    pattern);

            for (int i = 0; i < nativeResult.Length; i++)
            {
                int2 pos = nativeResult[i];
                Node2D node = GridPositionProcessor.GetLogicalNode(pos.x, pos.y);
                if (node != null)
                {
                    finalResult.Add(node);
                }
            }
        }
        finally
        {
            if (nativeResult.IsCreated)
            {
                nativeResult.Dispose();
            }
        }

        return finalResult;
    }

    public static bool CheckLineOfSight(Node2D[,] gridNodes, Node2D start, Node2D end)
    {
        if (start == null || end == null) return false;

        return CheckLineOfSight(
    GridPositionProcessor.CachedSharedData,
    start.staticState,
    end.staticState);
    }

    public static Node2D GetNode(Node2D[,] gridNodes, int x, int y)
    {
        int gridSizeX = gridNodes.GetLength(0);
        int gridSizeY = gridNodes.GetLength(1);
        if (x >= 0 && x < gridSizeX && y >= 0 && y < gridSizeY) return gridNodes[x, y];
        return null;
    }

    private delegate int GetStepCost(Node2D current, Node2D neighbor);

    public static HashSet<Node2D> GetReachableNodes(Node2D[,] gridNodes, Node2D startNode, int moveRange)
    {
        int maxMovePoints = moveRange * BASE_MOVE_COST;
        GetStepCost moveCostLogic = (current, neighbor) =>
{
    if (!neighbor.isWalkable) return -1;

    if (neighbor.occupyingUnitID != -1 && neighbor != startNode) return -1;

    int dynamicSurfacePenalty = SurfaceRegistry.GetBehavior(neighbor.currentSurface)?.MovementPenalty ?? 0;
    return (GetTileDistance(current, neighbor) * BASE_MOVE_COST) + dynamicSurfacePenalty;
};

        var costMap = GenericSearch(gridNodes, new List<Node2D> { startNode }, maxMovePoints, moveCostLogic);

        HashSet<Node2D> result = new HashSet<Node2D>();
        foreach (var pair in costMap)
        {
            if (pair.Value <= maxMovePoints)
            {
                result.Add(pair.Key);
            }
        }
        return result;
    }

    private static Dictionary<Node2D, int> GenericSearch(
Node2D[,] gridNodes,
List<Node2D> starts,
int maxCost,
GetStepCost stepCostFunc,
Node2D target = null
)
    {
        Dictionary<Node2D, int> costSoFar = new Dictionary<Node2D, int>();

        List<Node2D> openSet = new List<Node2D>();

        foreach (var start in starts)
        {
            costSoFar[start] = 0;
            openSet.Add(start);
        }

        while (openSet.Count > 0)
        {
            Node2D current = openSet[0];
            int bestIndex = 0;

            for (int i = 1; i < openSet.Count; i++)
            {
                if (costSoFar[openSet[i]] < costSoFar[current])
                {
                    current = openSet[i];
                    bestIndex = i;
                }
            }

            openSet.RemoveAt(bestIndex);

            if (costSoFar[current] > maxCost + 10) continue;

            foreach (Node2D neighbor in GetNeighbors(gridNodes, current))
            {
                int stepCost = stepCostFunc(current, neighbor);

                if (stepCost < 0) continue;

                int newCost = costSoFar[current] + stepCost;

                if (!costSoFar.ContainsKey(neighbor) || newCost < costSoFar[neighbor])
                {
                    costSoFar[neighbor] = newCost;

                    if (newCost <= maxCost + 5)
                    {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        return costSoFar;
    }

    public static int CalculateStepMovePoints(Node2D current, Node2D neighbor)
    {
        if (!neighbor.isWalkable) return -1;

        int dynamicSurfacePenalty = SurfaceRegistry.GetBehavior(neighbor.currentSurface)?.MovementPenalty ?? 0;

        int stepPhysicalCost = (GetTileDistance(current, neighbor) * BASE_MOVE_COST) + dynamicSurfacePenalty;

        return Mathf.RoundToInt(stepPhysicalCost / (float)BASE_MOVE_COST);
    }

    public static int CalculateStepMovePoints(ref BattleState battleState, int2 current, int2 neighbor, in SharedGridData gridData, in NativeArray<SurfaceData> surfaceLookup)
    {
        Node2DStaticState currentStaticState = GridPositionProcessor.GetStaticState(in gridData, current.x, current.y);
        Node2DStaticState neighbourStaticState = GridPositionProcessor.GetStaticState(in gridData, neighbor.x, neighbor.y);
        Node2DDynamicState currentDynamicState = battleState.GetDynamicState(current.x, current.y, in gridData);

        if (neighbourStaticState.type != NodeType.Ground) return -1;

        int dynamicSurfacePenalty = surfaceLookup[(int)currentDynamicState.currentSurface].movementPenalty;

        int stepPhysicalCost = (GetTileDistance(current, neighbor, in gridData) * BaseMoveCost) + dynamicSurfacePenalty;

        return Mathf.RoundToInt(stepPhysicalCost / BaseMoveCost);
    }

    public struct TargetDistancePair : System.IComparable<TargetDistancePair>
    {
        public int battleID;
        public int distance;

        public int CompareTo(TargetDistancePair other)
        {
            return this.distance.CompareTo(other.distance);
        }
    }

    public static bool IsNodeThreatenedByUnit(ref BattleState battleState, int battleID, Node2D targetNode, Node2D sourceNode)
    {
        if (sourceNode == null || targetNode == null) return false;

        ref UnitState attacker = ref battleState.GetUnitState(battleID);
        if (attacker.IsEmpty) return false;

        int minRng = 1; int maxRng = 1; bool isMelee = true;
        int weaponUUID = 0;
        if (attacker.equipmentUUIDs.Length > EquipmentSystem.SLOT_MAIN_HAND)
        {
            weaponUUID = attacker.equipmentUUIDs[EquipmentSystem.SLOT_MAIN_HAND];
        }

        ItemInstance weapon = RuntimeItemManager.GetItem(weaponUUID);

        if (weapon != null)
        {
            isMelee = CombatItemProcessor.IsMelee(weapon.uuid);
            CombatItemProcessor.GetWeaponRange(weapon.uuid, out minRng, out maxRng);
        }

        if (!isMelee) return false;

        if (sourceNode.floorHeight != targetNode.floorHeight) return false;

        int manhattanDist = GetTileDistance(sourceNode, targetNode);

        if (manhattanDist < minRng || manhattanDist > maxRng) return false;

        bool onXAxis = (targetNode.gridY == sourceNode.gridY);
        bool onYAxis = (targetNode.gridX == sourceNode.gridX);
        if (!onXAxis && !onYAxis) return false;

        if (!CheckLineOfSight(GridPositionProcessor.GlobalGrid, sourceNode, targetNode)) return false;

        return true;
    }

    public static unsafe FixedList512Bytes<int> GetUnitIDsInCombatRange(
        ref BattleState battleState, int startX, int startY,
        int minRange, int maxRange,
        bool allowCrossFloor, bool needsLineOfSight,
        RangePattern pattern = RangePattern.Diamond,
        int excludeBattleID = -1,
        bool includeDead = false)
    {
        return GetUnitIDsInCombatRange(ref battleState, startX, startY, minRange, maxRange, in GridPositionProcessor.CachedSharedData, allowCrossFloor, needsLineOfSight, pattern, excludeBattleID, includeDead);
    }

    public static unsafe FixedList512Bytes<int> GetUnitIDsInCombatRange(
        ref BattleState battleState, int startX, int startY,
        int minRange, int maxRange,
        in SharedGridData gridData,
        bool allowCrossFloor, bool needsLineOfSight,
        RangePattern pattern = RangePattern.Diamond,
        int excludeBattleID = -1,
        bool includeDead = false)
    {
        FixedList512Bytes<TargetDistancePair> tempPairs = new FixedList512Bytes<TargetDistancePair>();
        FixedList512Bytes<int> resultIDs = new FixedList512Bytes<int>();
        Node2DStaticState startNode = GridPositionProcessor.GetStaticState(in gridData, startX, startY);

        void* unitStatesPtr = NativeArrayUnsafeUtility.GetUnsafePtr(battleState.unitStates);

        for (int i = 0; i < MaxUnits; i++)
        {
            ref UnitState targetState = ref UnsafeUtility.ArrayElementAsRef<UnitState>(unitStatesPtr, i);

            if (targetState.IsEmpty || targetState.battleID == excludeBattleID) continue;
            if (!includeDead && targetState.isDead) continue;

            int tx = targetState.gridX;
            int ty = targetState.gridY;

            Node2DStaticState targetNode = GridPositionProcessor.GetStaticState(in gridData, tx, ty);

            if (!allowCrossFloor && targetNode.floorHeight != startNode.floorHeight) continue;

            int effectiveMaxRange = maxRange;
            int virtualStartY = startY;
            int heightDiff = Mathf.Abs(targetNode.nodeHeight - startNode.nodeHeight);

            if (targetNode.nodeHeight > startNode.nodeHeight)
            {
                effectiveMaxRange -= heightDiff; virtualStartY += heightDiff;
            }
            else if (targetNode.nodeHeight < startNode.nodeHeight)
            {
                effectiveMaxRange += heightDiff; virtualStartY -= heightDiff;
            }

            if (effectiveMaxRange < 0) continue;

            int manhattanDist = Mathf.Abs(tx - startX) + Mathf.Abs(ty - virtualStartY);
            bool inShape = false;

            if (pattern == RangePattern.Diamond)
            {
                inShape = (manhattanDist <= effectiveMaxRange);
            }
            else if (pattern == RangePattern.Square)
            {
                inShape = (Mathf.Abs(tx - startX) <= effectiveMaxRange && Mathf.Abs(ty - virtualStartY) <= effectiveMaxRange);
            }
            else if (pattern == RangePattern.Cross)
            {
                inShape = (manhattanDist <= effectiveMaxRange && (ty == virtualStartY || tx == startX));
            }

            if (!inShape) continue;

            if (minRange > 0)
            {
                if (pattern == RangePattern.Square)
                {
                    int chebyshevDist = Mathf.Max(Mathf.Abs(tx - startX), Mathf.Abs(ty - virtualStartY));
                    if (chebyshevDist < minRange) continue;
                }
                else
                {
                    if (manhattanDist < minRange) continue;
                }
            }

            if (needsLineOfSight && !CheckLineOfSight(in gridData, startNode, targetNode)) continue;

            tempPairs.Add(new TargetDistancePair
            {
                battleID = targetState.battleID,
                distance = GetTileDistance(new int2(startNode.gridX, startNode.gridY), new int2(targetNode.gridX, targetNode.gridY), in gridData)
            });
        }

        tempPairs.Sort();
        for (int i = 0; i < tempPairs.Length; i++) resultIDs.Add(tempPairs[i].battleID);

        return resultIDs;
    }

    public struct CenterHitPair : IComparable<CenterHitPair>
    {
        public int flatIndex;
        public int hitCount;

        public int CompareTo(CenterHitPair other)
        {
            return other.hitCount.CompareTo(this.hitCount);
        }
    }

    public static void FindBestAoECenters(
SharedGridData gridData,
in BattleState battleState,
int battleID,
int maxRange,
ref NativeList<int2> resultCenters,
int minRange = 0,
bool allowCrossFloor = false,
RangePattern pattern = RangePattern.Diamond,
bool needsLineOfSight = true,
bool restrictToPredefinedCenters = false,
bool excludeAttackerFromFriendlyFire = false)
    {
        NativeArray<Node2DStaticState> staticGrid = gridData.StaticGrid;
        int gridSizeX = gridData.SizeX;
        int gridSizeY = gridData.SizeY;

        if (!battleState.IsValidBattleID(battleID)) return;

        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);
        ref readonly NativeArray<UnitState> units = ref battleState.unitStates;

        NativeArray<int2> predefinedCenters = default;
        if (restrictToPredefinedCenters && resultCenters.Length == 0) return;
        if (restrictToPredefinedCenters)
        {
            predefinedCenters = new NativeArray<int2>(resultCenters.AsArray(), Allocator.Temp);
        }
        resultCenters.Clear();

        NativeArray<ulong> influenceMap = new NativeArray<ulong>(gridSizeX * gridSizeY, Allocator.Temp);
        for (int i = 0; i < influenceMap.Length; i++) influenceMap[i] = 0;

        for (int i = 0; i < units.Length; i++)
        {
            UnitState enemy = units[i];
            if (enemy.IsEmpty || enemy.isDead || UnitFactionUtility.AreAllies(in enemy, in unitState)) continue;

            int ex = enemy.gridX, ey = enemy.gridY;
            Node2DStaticState enemyStaticState = staticGrid[ey * gridSizeX + ex];

            int maxPossibleBonus = enemyStaticState.nodeHeight;
            int searchRadiusX = maxRange + maxPossibleBonus;
            int searchRadiusY = maxRange + (maxPossibleBonus * 2);

            int minX = math.max(0, ex - searchRadiusX);
            int maxX = math.min(gridSizeX - 1, ex + searchRadiusX);
            int minY = math.max(0, ey - searchRadiusY);
            int maxY = math.min(gridSizeY - 1, ey + searchRadiusY);

            if (restrictToPredefinedCenters)
            {
                for (int j = 0; j < predefinedCenters.Length; j++)
                {
                    int2 pos = predefinedCenters[j];
                    if (pos.x < minX || pos.x > maxX || pos.y < minY || pos.y > maxY) continue;

                    int centerIndex = pos.y * gridSizeX + pos.x;
                    Node2DStaticState centerState = staticGrid[centerIndex];

                    if (centerState.type != NodeType.Ground) continue;
                    if (CanHitTarget(gridData, centerState, enemyStaticState, maxRange, minRange, allowCrossFloor, pattern, needsLineOfSight))
                    {
                        influenceMap[centerIndex] |= (1ul << i);
                    }
                }
            }
            else
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    for (int cy = minY; cy <= maxY; cy++)
                    {
                        int centerIndex = cy * gridSizeX + cx;
                        Node2DStaticState centerState = staticGrid[centerIndex];

                        if (centerState.type != NodeType.Ground) continue;
                        if (CanHitTarget(gridData, centerState, enemyStaticState, maxRange, minRange, allowCrossFloor, pattern, needsLineOfSight))
                        {
                            influenceMap[centerIndex] |= (1ul << i);
                        }
                    }
                }
            }
        }

        for (int i = 0; i < units.Length; i++)
        {
            UnitState ally = units[i];

            if (ally.IsEmpty || ally.isDead || !UnitFactionUtility.AreAllies(in ally, in unitState)) continue;

            if (excludeAttackerFromFriendlyFire && ally.battleID == battleID) continue;

            int ax = ally.gridX, ay = ally.gridY;
            Node2DStaticState allyStaticState = staticGrid[ay * gridSizeX + ax];

            int maxPossibleBonus = allyStaticState.nodeHeight;
            int searchRadiusX = maxRange + maxPossibleBonus;
            int searchRadiusY = maxRange + (maxPossibleBonus * 2);

            int minX = math.max(0, ax - searchRadiusX);
            int maxX = math.min(gridSizeX - 1, ax + searchRadiusX);
            int minY = math.max(0, ay - searchRadiusY);
            int maxY = math.min(gridSizeY - 1, ay + searchRadiusY);

            if (restrictToPredefinedCenters)
            {
                for (int j = 0; j < predefinedCenters.Length; j++)
                {
                    int2 pos = predefinedCenters[j];
                    if (pos.x < minX || pos.x > maxX || pos.y < minY || pos.y > maxY) continue;

                    int centerIndex = pos.y * gridSizeX + pos.x;

                    if (influenceMap[centerIndex] == 0) continue;

                    Node2DStaticState centerState = staticGrid[centerIndex];
                    if (CanHitTarget(gridData, centerState, allyStaticState, maxRange, minRange, allowCrossFloor, pattern, needsLineOfSight))
                    {
                        influenceMap[centerIndex] = 0;
                    }
                }
            }
            else
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    for (int cy = minY; cy <= maxY; cy++)
                    {
                        int centerIndex = cy * gridSizeX + cx;
                        if (influenceMap[centerIndex] == 0) continue;

                        Node2DStaticState centerState = staticGrid[centerIndex];
                        if (CanHitTarget(gridData, centerState, allyStaticState, maxRange, minRange, allowCrossFloor, pattern, needsLineOfSight))
                        {
                            influenceMap[centerIndex] = 0;
                        }
                    }
                }
            }
        }

        NativeList<CenterHitPair> tempPairs = new NativeList<CenterHitPair>(MaxUnits, Allocator.Temp);

        if (restrictToPredefinedCenters)
        {
            for (int i = 0; i < predefinedCenters.Length; i++)
            {
                int centerIndex = predefinedCenters[i].y * gridSizeX + predefinedCenters[i].x;
                ulong mask = influenceMap[centerIndex];
                if (mask > 0)
                {
                    tempPairs.Add(new CenterHitPair { flatIndex = centerIndex, hitCount = math.countbits(mask) });
                    influenceMap[centerIndex] = 0;
                }
            }
        }
        else
        {
            for (int i = 0; i < influenceMap.Length; i++)
            {
                ulong mask = influenceMap[i];
                if (mask > 0) tempPairs.Add(new CenterHitPair { flatIndex = i, hitCount = math.countbits(mask) });
            }
        }

        tempPairs.Sort();

        for (int i = 0; i < tempPairs.Length; i++)
        {
            int bestIndex = tempPairs[i].flatIndex;
            resultCenters.Add(new int2(bestIndex % gridSizeX, bestIndex / gridSizeX));
        }

        tempPairs.Dispose();
        influenceMap.Dispose();
        if (restrictToPredefinedCenters) predefinedCenters.Dispose();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool CanHitTarget(
SharedGridData gridData,
Node2DStaticState centerState,
Node2DStaticState enemyState,
int maxRange,
int minRange,
bool allowCrossFloor,
RangePattern pattern,
bool needsLineOfSight)
    {
        NativeArray<Node2DStaticState> staticGrid = gridData.StaticGrid;
        int gridSizeX = gridData.SizeX;
        int gridSizeY = gridData.SizeY;

        if (!allowCrossFloor && enemyState.floorHeight != centerState.floorHeight) return false;

        int cx = centerState.gridX;
        int cy = centerState.gridY;
        int ex = enemyState.gridX;
        int ey = enemyState.gridY;

        int effectiveMaxRange = maxRange;
        int virtualCenterY = cy;
        int heightDiff = math.abs(enemyState.nodeHeight - centerState.nodeHeight);

        if (enemyState.nodeHeight > centerState.nodeHeight)
        {
            effectiveMaxRange -= heightDiff;
            virtualCenterY += heightDiff;
        }
        else if (enemyState.nodeHeight < centerState.nodeHeight)
        {
            effectiveMaxRange += heightDiff;
            virtualCenterY -= heightDiff;
        }

        if (effectiveMaxRange < 0) return false;

        int manhattanDist = math.abs(ex - cx) + math.abs(ey - virtualCenterY);
        bool inShape = false;

        if (pattern == RangePattern.Diamond)
        {
            inShape = (manhattanDist <= effectiveMaxRange);
        }
        else if (pattern == RangePattern.Square)
        {
            inShape = (math.abs(ex - cx) <= effectiveMaxRange && math.abs(ey - virtualCenterY) <= effectiveMaxRange);
        }
        else if (pattern == RangePattern.Cross)
        {
            inShape = (manhattanDist <= effectiveMaxRange && (ey == virtualCenterY || ex == cx));
        }

        if (!inShape) return false;

        if (minRange > 0)
        {
            if (pattern == RangePattern.Square)
            {
                int chebyshevDist = math.max(math.abs(ex - cx), math.abs(ey - virtualCenterY));
                if (chebyshevDist < minRange) return false;
            }
            else
            {
                if (manhattanDist < minRange) return false;
            }
        }

        if (needsLineOfSight && !CheckLineOfSight(gridData, centerState, enemyState)) return false;

        return true;
    }

    public static bool FindMixedPath(
in SharedGridData staticGridData,
in BattleState battleState,
in NativeArray<SurfaceData> surfaceData,
int2 startPos,
int2 targetPos,
int maxMovePoints,
int maxJumps,
int maxJumpRange,
int ignorableID,
ref NativeList<PathStep> outPath)
    {
        int maxGridSize = staticGridData.SizeX * staticGridData.SizeY;
        int maxPossibleStates = maxGridSize * (maxJumps + 1);

        PathfindingWorkspace tempWorkspace = new PathfindingWorkspace(maxPossibleStates, 128, maxGridSize, maxJumps, Allocator.Temp);

        try
        {
            return FindMixedPath(
    in staticGridData,
    in battleState,
    in surfaceData,
    startPos,
    targetPos,
    maxMovePoints,
    maxJumps,
    maxJumpRange,
    ignorableID,
    ref outPath,
    ref tempWorkspace
);
        }
        finally
        {
            tempWorkspace.Dispose();
        }
    }

    public static bool FindMixedPath(
in SharedGridData staticGridData,
in BattleState battleState,
in NativeArray<SurfaceData> surfaceData,
int2 startPos,
int2 targetPos,
int maxMovePoints,
int maxJumps, int maxJumpRange,
int ignorableID,
ref NativeList<PathStep> outPath, ref PathfindingWorkspace workspace)
    {
        outPath.Clear();

        int gridSizeX = staticGridData.SizeX;
        int gridSizeY = staticGridData.SizeY;
        int cellsPerLayer = gridSizeX * gridSizeY;

        int totalStates = cellsPerLayer * (maxJumps + 1);
        int maxPhysicalCost = maxMovePoints * BaseMoveCost;

        workspace.PrepareForNewPath();

        int startFlatIndex = startPos.y * gridSizeX + startPos.x;
        int startLayeredIndex = 0 * cellsPerLayer + startFlatIndex;

        workspace.SetState(startLayeredIndex, 0, -1, StepType.None);

        workspace.openSet.Insert(new AStarNode
        {
            layeredIndex = startLayeredIndex,
            fCost = GetTileDistance(startPos, targetPos, staticGridData) * BaseMoveCost
        });

        int bestTargetLayeredIndex = -1;

        while (workspace.openSet.Count > 0)
        {
            AStarNode currentAStarNode = workspace.openSet.Pop();
            int currentLayeredIndex = currentAStarNode.layeredIndex;

            int currentLayer = currentLayeredIndex / cellsPerLayer;
            int currentFlatIndex = currentLayeredIndex % cellsPerLayer;
            int2 currentPos = new int2(currentFlatIndex % gridSizeX, currentFlatIndex / gridSizeX);

            if (currentPos.x == targetPos.x && currentPos.y == targetPos.y)
            {
                bestTargetLayeredIndex = currentLayeredIndex;
                break;
            }

            int currentGCost = workspace.GetGCost(currentLayeredIndex);
            int targetFlatIndex = targetPos.y * gridSizeX + targetPos.x;

            ExpandWalkNeighbors(
    currentLayeredIndex, currentLayer, currentFlatIndex, currentGCost,
    targetFlatIndex,
    maxPhysicalCost, ignorableID,
    in staticGridData, in battleState, in surfaceData,
    ref workspace);

            if (currentLayer < maxJumps)
            {
                ExpandJumpNeighbors(
                    currentLayeredIndex, currentLayer, currentFlatIndex, currentGCost,
                    targetFlatIndex,
                    maxPhysicalCost, maxJumpRange, ignorableID,
                    in staticGridData, in battleState, in surfaceData,
                    ref workspace);
            }
        }

        if (bestTargetLayeredIndex != -1)
        {
            RetracePath(bestTargetLayeredIndex, gridSizeX, cellsPerLayer, ref outPath, ref workspace);
            return true;
        }

        return false;
    }

    private static int GetNeighbors(int posIndex, in SharedGridData gridData, ref FixedList32Bytes<int> neighbourIndices)
    {
        neighbourIndices.Clear();

        Node2DStaticState currentState = gridData.StaticGrid[posIndex];

        int x = currentState.gridX;
        int y = currentState.gridY;
        int width = gridData.SizeX;
        int height = gridData.SizeY;

        if (y > 0)
        {
            neighbourIndices.Add(posIndex - width);
        }
        if (y < height - 1)
        {
            neighbourIndices.Add(posIndex + width);
        }
        if (x > 0)
        {
            neighbourIndices.Add(posIndex - 1);
        }
        if (x < width - 1)
        {
            neighbourIndices.Add(posIndex + 1);
        }

        int ladderTarget = currentState.ladderTargetIndex;
        if (ladderTarget >= 0)
        {
            neighbourIndices.Add(ladderTarget);
        }

        return neighbourIndices.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ExpandWalkNeighbors(
        int currentLayeredIndex, int currentLayer, int currentFlatIndex, int currentGCost,
        int targetFlatIndex, int maxPhysicalCost, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace)
    {
        Node2DStaticState currentState = staticGridData.StaticGrid[currentFlatIndex];

        FixedList32Bytes<int> neighbours = new FixedList32Bytes<int>();

        int neighborCount = GetNeighbors(currentFlatIndex, staticGridData, ref neighbours);

        for (int i = 0; i < neighborCount; i++)
        {
            int nFlatIndex = neighbours[i];

            if (TryCalculateWalkCost(
    currentLayer, currentFlatIndex, currentGCost, nFlatIndex,
    maxPhysicalCost, ignorableID,
    in staticGridData, in battleState, in surfaceData, ref workspace,
    out int newPhysicalCost, out int nLayeredIndex, out bool isLadder))
            {
                workspace.SetState(nLayeredIndex, newPhysicalCost, currentLayeredIndex, isLadder ? StepType.Ladder : StepType.Walk);

                int hCost = GetTileDistance(nFlatIndex, targetFlatIndex, staticGridData) * BaseMoveCost;
                workspace.openSet.Insert(new AStarNode
                {
                    layeredIndex = nLayeredIndex,
                    fCost = newPhysicalCost + hCost + (currentLayer * JumpPenalty)
                });
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ExpandJumpNeighbors(
        int currentLayeredIndex, int currentLayer, int currentFlatIndex, int currentGCost,
        int targetFlatIndex,
        int maxPhysicalCost, int maxJumpRange, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace)
    {
        Node2DStaticState currentState = staticGridData.StaticGrid[currentFlatIndex];
        int startHeight = currentState.nodeHeight;
        int sizeX = staticGridData.SizeX;
        int sizeY = staticGridData.SizeY;

        GetSearchBoundingBox(currentFlatIndex % sizeX, currentFlatIndex / sizeX, startHeight, maxJumpRange, sizeX, sizeY,
out int minX, out int maxX, out int minY, out int maxY);

        int nextLayer = currentLayer + 1;

        for (int ty = minY; ty <= maxY; ty++)
        {
            int rowOffset = ty * sizeX;
            for (int tx = minX; tx <= maxX; tx++)
            {
                if (TryCalculateJumpCost(
    currentLayer, currentFlatIndex, currentGCost, tx, ty,
    maxPhysicalCost, maxJumpRange, ignorableID,
    in staticGridData, in battleState, in surfaceData, ref workspace,
    out int newPhysicalCost, out int nLayeredIndex, out int nFlatIndex))
                {
                    workspace.SetState(nLayeredIndex, newPhysicalCost, currentLayeredIndex, StepType.Jump);

                    int hCost = GetTileDistance(nFlatIndex, targetFlatIndex, staticGridData) * BaseMoveCost;

                    workspace.openSet.Insert(new AStarNode
                    {
                        layeredIndex = nLayeredIndex,
                        fCost = newPhysicalCost + hCost + (nextLayer * JumpPenalty)
                    });
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void RetracePath(
        int targetLayeredIndex,
        int gridSizeX,
        int cellsPerLayer,
        ref NativeList<PathStep> outPath,
        ref PathfindingWorkspace workspace)
    {
        int currentIndex = targetLayeredIndex;

        while (currentIndex != -1)
        {
            int currentFlatIndex = currentIndex % cellsPerLayer;
            int x = currentFlatIndex % gridSizeX;
            int y = currentFlatIndex / gridSizeX;

            StepType stepType = workspace.stepTypeMap[currentIndex];

            outPath.Add(new PathStep
            {
                position = new int2(x, y),
                type = stepType
            });

            currentIndex = workspace.parentMap[currentIndex];
        }

        int length = outPath.Length;
        int halfLength = length / 2;
        for (int i = 0; i < halfLength; i++)
        {
            int oppositeIndex = length - 1 - i;
            PathStep temp = outPath[i];
            outPath[i] = outPath[oppositeIndex];
            outPath[oppositeIndex] = temp;
        }
    }

    public struct PathfindingWorkspace : IDisposable
    {
        public NativeArray<int> gCostMap;
        public NativeArray<int> generationMap;

        public NativeArray<int> parentMap;
        public NativeArray<StepType> stepTypeMap;

        public NativeArray<int> minJumpForCell;
        public NativeArray<int> countPerLayer;

        public NativeHeap<AStarNode, AStarNodeComparer> openSet;
        public int currentGeneration;
        private bool isCreated;

        public void Initialize(int maxTotalStates, int initialHeapCapacity, int cellsPerLayer, int maxSupportedJumps, Allocator allocator)
        {
            gCostMap = new NativeArray<int>(maxTotalStates, allocator, NativeArrayOptions.UninitializedMemory);

            parentMap = new NativeArray<int>(maxTotalStates, allocator, NativeArrayOptions.UninitializedMemory);
            stepTypeMap = new NativeArray<StepType>(maxTotalStates, allocator, NativeArrayOptions.UninitializedMemory);

            generationMap = new NativeArray<int>(maxTotalStates, allocator, NativeArrayOptions.ClearMemory);

            openSet = new NativeHeap<AStarNode, AStarNodeComparer>(allocator, initialHeapCapacity);

            minJumpForCell = new NativeArray<int>(cellsPerLayer, allocator, NativeArrayOptions.UninitializedMemory);
            countPerLayer = new NativeArray<int>(maxSupportedJumps + 1, allocator, NativeArrayOptions.UninitializedMemory);

            currentGeneration = 0; isCreated = true;
        }

        public PathfindingWorkspace(int maxTotalStates, int initialHeapCapacity, int cellsPerLayer, int maxSupportedJumps, Allocator allocator) : this()
        {
            Initialize(maxTotalStates, initialHeapCapacity, cellsPerLayer, maxSupportedJumps, allocator);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void PrepareForNewPath()
        {
            currentGeneration++; openSet.Clear();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void PrepareForGathering(int maxJumps)
        {
            for (int i = 0; i <= maxJumps; i++)
            {
                countPerLayer[i] = 0;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetGCost(int index)
        {
            return generationMap[index] == currentGeneration ? gCostMap[index] : int.MaxValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetGCost(int index, int cost)
        {
            gCostMap[index] = cost;
            generationMap[index] = currentGeneration;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetState(int index, int cost, int parentIndex, StepType stepType)
        {
            gCostMap[index] = cost;
            parentMap[index] = parentIndex;
            stepTypeMap[index] = stepType;
            generationMap[index] = currentGeneration;
        }

        public void Dispose()
        {
            if (!isCreated) return;
            if (gCostMap.IsCreated) gCostMap.Dispose();
            if (parentMap.IsCreated) parentMap.Dispose();
            if (stepTypeMap.IsCreated) stepTypeMap.Dispose();
            if (generationMap.IsCreated) generationMap.Dispose();
            if (minJumpForCell.IsCreated) minJumpForCell.Dispose();
            if (countPerLayer.IsCreated) countPerLayer.Dispose();
            openSet.Dispose();
            isCreated = false;
        }
    }

    public static void GetMixedReachableNodes(
in SharedGridData staticGridData,
in BattleState battleState,
in NativeArray<SurfaceData> surfaceData,
int2 startPos,
int maxMovePoints,
int maxJumps,
int maxJumpRange,
int ignorableID,
ref NativeList<int2> outReachableNodes)
    {
        int maxGridSize = staticGridData.SizeX * staticGridData.SizeY;
        int maxPossibleStates = maxGridSize * (maxJumps + 1);

        PathfindingWorkspace tempWorkspace = new PathfindingWorkspace();
        tempWorkspace.Initialize(maxPossibleStates, 128, maxGridSize, maxJumps, Allocator.Temp);

        try
        {
            GetMixedReachableNodes(
    in staticGridData,
    in battleState,
    in surfaceData,
    startPos,
    maxMovePoints,
    maxJumps,
    maxJumpRange,
    ignorableID,
    ref outReachableNodes,
    ref tempWorkspace);
        }
        finally
        {
            tempWorkspace.Dispose();
        }
    }

    public static FixedList32Bytes<int> GetMixedReachableNodes(
in SharedGridData staticGridData,
in BattleState battleState,
in NativeArray<SurfaceData> surfaceData,
int2 startPos,
int maxMovePoints, int maxJumps, int maxJumpRange, int ignorableID, ref NativeList<int2> outReachableNodes,
ref PathfindingWorkspace workspace)
    {
        outReachableNodes.Clear();

        int maxPhysicalCost = maxMovePoints * BaseMoveCost;

        int gridSizeX = staticGridData.SizeX;
        int gridSizeY = staticGridData.SizeY;
        int cellsPerLayer = gridSizeX * gridSizeY;

        workspace.PrepareForNewPath();

        int startFlatIndex = startPos.y * gridSizeX + startPos.x;
        int startLayeredIndex = startFlatIndex;
        workspace.SetGCost(startLayeredIndex, 0);
        workspace.openSet.Insert(new AStarNode { layeredIndex = startLayeredIndex, fCost = 0 });

        while (workspace.openSet.Count > 0)
        {
            AStarNode currentAStarNode = workspace.openSet.Pop();
            int currentLayeredIndex = currentAStarNode.layeredIndex;

            int currentGCost = workspace.GetGCost(currentLayeredIndex);

            int currentLayer = currentLayeredIndex / cellsPerLayer;
            int currentFlatIndex = currentLayeredIndex % cellsPerLayer;

            ExpandWalkNeighborsForRange(
    currentLayeredIndex, currentLayer, currentFlatIndex, currentGCost,
    maxPhysicalCost, ignorableID,
    in staticGridData, in battleState, in surfaceData,
    ref workspace);

            if (currentLayer < maxJumps)
            {
                ExpandJumpNeighborsForRange(
                    currentLayeredIndex, currentLayer, currentFlatIndex, currentGCost,
                    maxPhysicalCost, maxJumpRange, ignorableID,
                    in staticGridData, in battleState, in surfaceData,
                    ref workspace);
            }
        }

        workspace.PrepareForGathering(maxJumps);
        int totalReachableCount = 0;

        for (int i = 0; i < cellsPerLayer; i++)
        {
            int minLayer = -1;

            for (int l = 0; l <= maxJumps; l++)
            {
                if (workspace.GetGCost(l * cellsPerLayer + i) <= maxPhysicalCost)
                {
                    minLayer = l;
                    break;
                }
            }

            workspace.minJumpForCell[i] = minLayer;
            if (minLayer != -1)
            {
                workspace.countPerLayer[minLayer]++;
                totalReachableCount++;
            }
        }

        outReachableNodes.Clear();
        outReachableNodes.ResizeUninitialized(totalReachableCount);

        FixedList32Bytes<int> layerSpans = new FixedList32Bytes<int>();
        layerSpans.Length = maxJumps + 2;

        int currentOffset = 0;
        for (int l = 0; l <= maxJumps; l++)
        {
            layerSpans[l] = currentOffset;
            currentOffset += workspace.countPerLayer[l];
        }
        layerSpans[maxJumps + 1] = currentOffset;

        FixedList32Bytes<int> writeCursors = layerSpans;

        for (int i = 0; i < cellsPerLayer; i++)
        {
            int layer = workspace.minJumpForCell[i];
            if (layer != -1)
            {
                int writeIndex = writeCursors[layer]++;
                outReachableNodes[writeIndex] = new int2(i % gridSizeX, i / gridSizeX);
            }
        }

        return layerSpans;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ExpandWalkNeighborsForRange(
        int currentLayeredIndex, int currentLayer, int currentFlatIndex, int currentGCost,
        int maxPhysicalCost, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace)
    {
        FixedList32Bytes<int> neighbours = new FixedList32Bytes<int>();
        int neighborCount = GetNeighbors(currentFlatIndex, staticGridData, ref neighbours);

        int cellsPerLayer = staticGridData.SizeX * staticGridData.SizeY;

        for (int i = 0; i < neighborCount; i++)
        {
            int nFlatIndex = neighbours[i];

            if (TryCalculateWalkCost(
            currentLayer, currentFlatIndex, currentGCost, nFlatIndex,
            maxPhysicalCost, ignorableID,
            in staticGridData, in battleState, in surfaceData, ref workspace,
            out int newPhysicalCost, out int nLayeredIndex, out _))
            {
                workspace.SetGCost(nLayeredIndex, newPhysicalCost);

                workspace.openSet.Insert(new AStarNode
                {
                    layeredIndex = nLayeredIndex,
                    fCost = newPhysicalCost + (currentLayer * JumpPenalty)
                });
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ExpandJumpNeighborsForRange(
        int currentLayeredIndex, int currentLayer, int currentFlatIndex, int currentGCost,
        int maxPhysicalCost, int maxJumpRange, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace)
    {
        Node2DStaticState currentState = staticGridData.StaticGrid[currentFlatIndex];
        int startHeight = currentState.nodeHeight;
        int sizeX = staticGridData.SizeX;
        int sizeY = staticGridData.SizeY;

        GetSearchBoundingBox(currentFlatIndex % sizeX, currentFlatIndex / sizeX, startHeight, maxJumpRange, sizeX, sizeY,
    out int minX, out int maxX, out int minY, out int maxY);

        int nextLayer = currentLayer + 1;

        for (int ty = minY; ty <= maxY; ty++)
        {
            int rowOffset = ty * sizeX;
            for (int tx = minX; tx <= maxX; tx++)
            {
                if (TryCalculateJumpCost(
    currentLayer, currentFlatIndex, currentGCost, tx, ty,
    maxPhysicalCost, maxJumpRange, ignorableID,
    in staticGridData, in battleState, in surfaceData, ref workspace,
    out int newPhysicalCost, out int nLayeredIndex, out int nFlatIndex))
                {
                    workspace.SetGCost(nLayeredIndex, newPhysicalCost);

                    workspace.openSet.Insert(new AStarNode
                    {
                        layeredIndex = nLayeredIndex,
                        fCost = newPhysicalCost + (nextLayer * JumpPenalty)
                    });
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryCalculateWalkCost(
        int currentLayer, int currentFlatIndex, int currentGCost, int nFlatIndex,
        int maxPhysicalCost, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace,
        out int newPhysicalCost,
        out int nLayeredIndex,
        out bool isLadder)
    {
        newPhysicalCost = 0;
        nLayeredIndex = -1;
        isLadder = false;

        Node2DStaticState currentState = staticGridData.StaticGrid[currentFlatIndex];
        Node2DStaticState nStaticState = staticGridData.StaticGrid[nFlatIndex];

        isLadder = (currentState.ladderTargetIndex == nFlatIndex);

        if (nStaticState.type != NodeType.Ground) return false;
        if (!isLadder && nStaticState.floorHeight != currentState.floorHeight) return false;

        FixedList32Bytes<int> occupyingUnitIDs = default;
        int occupantsCount = battleState.FindOccupyingUnit(nFlatIndex, staticGridData, ref occupyingUnitIDs);
        if (occupantsCount > 1 || (occupantsCount == 1 && occupyingUnitIDs[0] != ignorableID)) return false;

        int moveDistance = GetTileDistance(currentFlatIndex, nFlatIndex, staticGridData);
        int moveMPCost = moveDistance * BaseMoveCost;

        Node2DDynamicState nDynamicState = battleState.GetDynamicState(nFlatIndex, in staticGridData);
        int surfacePenalty = GridSurfaceLifecycleProcessor.GetMovementPenalty(surfaceData, nDynamicState.currentSurface);

        int stepCost = moveMPCost + surfacePenalty;
        newPhysicalCost = currentGCost + stepCost;

        if (newPhysicalCost > maxPhysicalCost) return false;

        int cellsPerLayer = staticGridData.SizeX * staticGridData.SizeY;
        nLayeredIndex = currentLayer * cellsPerLayer + nFlatIndex;

        if (newPhysicalCost >= workspace.GetGCost(nLayeredIndex)) return false;

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryCalculateJumpCost(
        int currentLayer, int currentFlatIndex, int currentGCost,
        int tx, int ty,
        int maxPhysicalCost, int maxJumpRange, int ignorableID,
        in SharedGridData staticGridData,
        in BattleState battleState,
        in NativeArray<SurfaceData> surfaceData,
        ref PathfindingWorkspace workspace,
        out int newPhysicalCost,
        out int nLayeredIndex,
        out int nFlatIndex)
    {
        newPhysicalCost = 0;
        nLayeredIndex = -1;

        int sizeX = staticGridData.SizeX;
        nFlatIndex = ty * sizeX + tx;

        if (nFlatIndex == currentFlatIndex) return false;
        Node2DStaticState currentState = staticGridData.StaticGrid[currentFlatIndex];
        Node2DStaticState nState = staticGridData.StaticGrid[nFlatIndex];
        int startHeight = currentState.nodeHeight;

        if (nState.type != NodeType.Ground) return false;

        FixedList32Bytes<int> occupyingUnitIDs = default;
        int occupantsCount = battleState.FindOccupyingUnit(nFlatIndex, staticGridData, ref occupyingUnitIDs);
        if (occupantsCount > 1 || (occupantsCount == 1 && occupyingUnitIDs[0] != ignorableID)) return false;

        if (!CheckEffectiveRange(currentFlatIndex % sizeX, currentFlatIndex / sizeX, startHeight, tx, ty, nState.nodeHeight,
    maxJumpRange, RangePattern.Diamond, out int manhattanDist, out _)) return false;

        if (manhattanDist < 1) return false;

        if (!CheckLineOfSight(staticGridData, currentState, nState)) return false;

        int jumpDistance = GetTileDistance(currentFlatIndex, nFlatIndex, staticGridData);
        int baseJumpMPCost = (int)math.ceil(jumpDistance * DistanceToMovePointRatio) * BaseMoveCost;

        int targetHeight = nState.nodeHeight;
        int heightDropDiscount = 0;
        if (targetHeight < startHeight)
        {
            heightDropDiscount = (startHeight - targetHeight) * BaseMoveCost;
        }

        int jumpMPCost = math.max(0, baseJumpMPCost - heightDropDiscount);
        newPhysicalCost = currentGCost + jumpMPCost;

        if (newPhysicalCost > maxPhysicalCost) return false;

        int nextLayer = currentLayer + 1;
        int cellsPerLayer = sizeX * staticGridData.SizeY;
        nLayeredIndex = nextLayer * cellsPerLayer + nFlatIndex;

        if (newPhysicalCost >= workspace.GetGCost(nLayeredIndex)) return false;

        return true;
    }

    public static void GetArcVisualPositions(
in SharedGridData gridData,
int2 sourcePos,
FaceDirection faceDirection,
int length,
ref NativeList<int2> visualPositions,
bool shouldCheckLineOfSight = true,
bool allowCrossFloor = true)
    {
        visualPositions.Clear();

        NativeArray<Node2DStaticState> staticGrid = gridData.StaticGrid;
        int gridSizeX = gridData.SizeX;
        int gridSizeY = gridData.SizeY;

        int startX = sourcePos.x;
        int startY = sourcePos.y;

        if (startX < 0 || startX >= gridSizeX || startY < 0 || startY >= gridSizeY) return;

        int startFlatIndex = startY * gridSizeX + startX;
        Node2DStaticState startState = staticGrid[startFlatIndex];
        int startFloor = startState.floorHeight;
        int startHeight = startState.nodeHeight;

        int maxPossibleLength = length + startHeight;

        int minX = math.max(0, startX - maxPossibleLength);
        int maxX = math.min(gridSizeX - 1, startX + maxPossibleLength);
        int minY = math.max(0, startY - maxPossibleLength);
        int maxY = math.min(gridSizeY - 1, startY + maxPossibleLength);

        for (int y = minY; y <= maxY; y++)
        {
            int rowOffset = y * gridSizeX;
            for (int x = minX; x <= maxX; x++)
            {
                int targetFlatIndex = rowOffset + x;
                Node2DStaticState targetState = staticGrid[targetFlatIndex];

                if (targetState.type != NodeType.Ground) continue;
                if (!allowCrossFloor && targetState.floorHeight != startFloor) continue;

                int targetHeight = targetState.nodeHeight;
                int heightDiff = math.abs(targetHeight - startHeight);
                int effectiveLength = length;
                int virtualStartY = startY;

                if (targetHeight > startHeight)
                {
                    effectiveLength -= heightDiff;
                    virtualStartY += heightDiff;
                }
                else if (targetHeight < startHeight)
                {
                    effectiveLength += heightDiff;
                    virtualStartY -= heightDiff;
                }

                if (effectiveLength < 0) continue;

                int dx = x - startX;
                int dy = y - virtualStartY;

                int effectiveLengthSq = effectiveLength * effectiveLength;
                bool inRangeSq = (dx * dx + dy * dy) <= effectiveLengthSq;

                bool inArc = false;
                switch (faceDirection)
                {
                    case FaceDirection.Up:
                        inArc = (dy >= 0) && (dy <= effectiveLength) && (math.abs(dx) <= dy);
                        break;

                    case FaceDirection.Down:
                        inArc = (dy <= 0) && (math.abs(dy) <= effectiveLength) && (math.abs(dx) <= math.abs(dy));
                        break;

                    case FaceDirection.Right:
                        inArc = (dx >= 0) && (dx <= effectiveLength) && (math.abs(dy) <= dx);
                        break;

                    case FaceDirection.Left:
                        inArc = (dx <= 0) && (math.abs(dx) <= effectiveLength) && (math.abs(dy) <= math.abs(dx));
                        break;
                }

                if (!inArc) continue;

                if (shouldCheckLineOfSight)
                {
                    if (!CheckLineOfSight(in gridData, startState, targetState)) continue;
                }

                visualPositions.Add(new int2(x, y));
            }
        }
    }

    public static int FindNearestWalkableFlatIndex(int flatIndex, in SharedGridData gridData)
    {
        NativeArray<Node2DStaticState> grid = gridData.StaticGrid;
        int length = grid.Length;

        if (flatIndex < 0 || flatIndex >= length) return -1;

        if (grid[flatIndex].isWalkable) return flatIndex;

        for (int offset = 1; flatIndex + offset < length || flatIndex - offset >= 0; offset++)
        {
            int right = flatIndex + offset;
            if (right < length && grid[right].isWalkable) return right;

            int left = flatIndex - offset;
            if (left >= 0 && grid[left].isWalkable) return left;
        }

        return -1;
    }
}

public class PathNode
{
    public Node2D node;
    public int gCost;
    public int hCost;
    public PathNode parent;

    public int FCost => gCost + hCost;

    public PathNode(Node2D node)
    {
        this.node = node;
        this.gCost = int.MaxValue; this.hCost = 0;
        this.parent = null;
    }
}

public enum RangePattern
{
    Diamond, Cross, Square
}

[Flags]
public enum StepType : byte
{
    None = 0,
    Walk = 1 << 0, Jump = 1 << 1, Ladder = 1 << 2
}

public struct PathStep
{
    public int2 position;
    public StepType type;

    public bool IsJump => (type & StepType.Jump) != 0;
    public bool IsLadder => (type & StepType.Ladder) != 0;
    public bool IsWalk => (type & StepType.Walk) != 0;
}

public struct AStarNode
{
    public int layeredIndex; public int fCost;
}

public struct AStarNodeComparer : IComparer<AStarNode>
{
    public int Compare(AStarNode x, AStarNode y)
    {
        return x.fCost.CompareTo(y.fCost);
    }
}

public enum FaceDirection
{
    Up, Down, Right, Left
}