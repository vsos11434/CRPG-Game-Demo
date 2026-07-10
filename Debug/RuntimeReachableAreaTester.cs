using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

#if UNITY_EDITOR

using UnityEditor;

#endif

public class RuntimeReachableAreaTester : MonoBehaviour
{
    [Header("=== 测试坐标 (网格 XY) ===")]
    public Vector2Int startPos = new Vector2Int(0, 0);

    [Header("=== 范围探测参数 (纯数据驱动) ===")]
    public int maxMovePoints = 30;

    public int maxJumps = 1;
    public int maxJumpRange = 3;

    [Header("=== 调试显示 ===")]
    public float nodeVisualSize = 0.4f;

    public Color reachableColor = new Color(0.2f, 0.8f, 1.0f, 0.8f); public bool showGizmos = true;

    private List<Vector2Int> _lastReachableNodes = new List<Vector2Int>();
    private bool _hasResult = false;

    [ContextMenu("执行范围探测测试 (Test Reachable Area)")]
    public void TestReachableArea()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("【范围探测测试】请在运行模式 (Play Mode) 下，并且地图加载完毕后点击！");
            return;
        }

        if (!GridPositionProcessor.GlobalStaticGrid.IsCreated)
        {
            Debug.LogError("【范围探测测试】地图数据尚未初始化！");
            return;
        }

        var outReachableNodes = new NativeList<int2>(Allocator.TempJob);

        NativeArray<SurfaceData> surfaceData;
        bool surfaceCreatedByUs = false;
        if (SurfaceRegistry.SurfaceLookup.IsCreated)
        {
            surfaceData = SurfaceRegistry.SurfaceLookup;
        }
        else
        {
            surfaceData = new NativeArray<SurfaceData>(0, Allocator.TempJob);
            surfaceCreatedByUs = true;
        }

        try
        {
            int ignorableID = -1;
            var realState = TurnManager.Instance.RealBattleState;
            for (int i = 0; i < realState.unitStates.Length; i++)
            {
                var u = realState.unitStates[i];
                if (!u.IsEmpty && !u.isDead && u.gridX == startPos.x && u.gridY == startPos.y)
                {
                    ignorableID = u.battleID;
                    break;
                }
            }

            PathfindingUtility.GetMixedReachableNodes(
    in GridPositionProcessor.CachedSharedData,
    in realState,
    in surfaceData,
    new int2(startPos.x, startPos.y),
    maxMovePoints,
    maxJumps,
    maxJumpRange,
    ignorableID,
    ref outReachableNodes
);

            _lastReachableNodes.Clear();
            _hasResult = true;

            for (int i = 0; i < outReachableNodes.Length; i++)
            {
                _lastReachableNodes.Add(new Vector2Int(outReachableNodes[i].x, outReachableNodes[i].y));
            }

            Debug.Log($"<color=#00FF00><b>【探测完成】</b></color> 共找到 <b>{outReachableNodes.Length}</b> 个可达地块！");
        }
        finally
        {
            outReachableNodes.Dispose();
            if (surfaceCreatedByUs) surfaceData.Dispose();
        }
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || !showGizmos || !_hasResult) return;
        if (!GridPositionProcessor.GlobalStaticGrid.IsCreated) return;

        Node2DStaticState startNode = GridPositionProcessor.GetStaticState(startPos.x, startPos.y);
        Gizmos.color = Color.green;
        Gizmos.DrawSphere(startNode.worldPosition, nodeVisualSize * 1.5f);

        Gizmos.color = reachableColor;
        foreach (var pos in _lastReachableNodes)
        {
            if (pos.x == startPos.x && pos.y == startPos.y) continue;
            Node2DStaticState node = GridPositionProcessor.GetStaticState(pos.x, pos.y);
            Gizmos.DrawSphere(node.worldPosition, nodeVisualSize);
        }
    }

#if UNITY_EDITOR

    [ContextMenu("1. 保存当前环境为范围探测用例 (Save Test Case)")]
    public void SaveTestCase()
    {
        if (!Application.isPlaying)
        {
            Debug.LogError("【测试用例】必须在 Play Mode 下进行保存快照！");
            return;
        }

        TestReachableArea();
        TestCaseData data = new TestCaseData();
        data.testName = $"ReachableTest_{System.DateTime.Now:yyyyMMdd_HHmmss}";
        data.startPos = startPos;
        data.maxMovePoints = maxMovePoints;
        data.maxJumps = maxJumps;
        data.maxJumpRange = maxJumpRange;

        data.expectedReachableNodes = new List<SerializableInt2>();
        foreach (var pos in _lastReachableNodes)
        {
            data.expectedReachableNodes.Add(new SerializableInt2 { x = pos.x, y = pos.y });
        }

        var realSharedData = GridPositionProcessor.CachedSharedData;
        data.gridSizeX = realSharedData.SizeX;
        data.gridSizeY = realSharedData.SizeY;

        data.staticNodes = new List<SerializableStaticNode>(realSharedData.SizeX * realSharedData.SizeY);
        for (int i = 0; i < realSharedData.StaticGrid.Length; i++)
        {
            var node = realSharedData.StaticGrid[i];
            data.staticNodes.Add(new SerializableStaticNode
            {
                gridX = node.gridX,
                gridY = node.gridY,
                worldPosX = node.worldPosition.x,
                worldPosY = node.worldPosition.y,
                worldPosZ = node.worldPosition.z,
                floorHeight = node.floorHeight,
                nodeHeight = node.nodeHeight,
                type = (int)node.type,
                isEdge = node.isEdge,
                ladderTargetIndex = node.ladderTargetIndex
            });
        }

        data.floorHeightDeltas = new List<int>();
        foreach (var delta in realSharedData.FloorHeightDeltas) data.floorHeightDeltas.Add(delta);

        data.surfaces = new List<SerializableSurfaceData>();
        if (SurfaceRegistry.SurfaceLookup.IsCreated)
        {
            for (int i = 0; i < SurfaceRegistry.SurfaceLookup.Length; i++)
            {
                var surf = SurfaceRegistry.SurfaceLookup[i];
                data.surfaces.Add(new SerializableSurfaceData { movementPenalty = surf.movementPenalty, isDippable = surf.isDippable });
            }
        }

        var realBattleState = TurnManager.Instance.RealBattleState;
        data.dynamicNodes = new List<SerializableDynamicNodeKV>();
        using (var keys = realBattleState.dynamicGridStates.GetKeyArray(Allocator.Temp))
        using (var values = realBattleState.dynamicGridStates.GetValueArray(Allocator.Temp))
        {
            for (int i = 0; i < keys.Length; i++)
            {
                data.dynamicNodes.Add(new SerializableDynamicNodeKV
                {
                    index = keys[i],
                    occupyingUnitID = values[i].occupyingUnitID,
                    currentSurface = (int)values[i].currentSurface,
                    surfaceDuration = values[i].surfaceDuration
                });
            }
        }

        data.unitStates = new List<SerializableDummyUnit>();
        for (int i = 0; i < realBattleState.unitStates.Length; i++)
        {
            var u = realBattleState.unitStates[i];
            if (!u.IsEmpty && !u.isDead)
            {
                data.unitStates.Add(new SerializableDummyUnit
                {
                    index = i,
                    battleID = u.battleID,
                    gridX = u.gridX,
                    gridY = u.gridY,
                    isDead = u.isDead,
                    faction = (int)u.faction
                });
            }
        }

        string dirPath = GetTestCaseDirectory();
        string filePath = Path.Combine(dirPath, data.testName + ".json");
        File.WriteAllText(filePath, JsonUtility.ToJson(data, true));
        AssetDatabase.Refresh();

        Debug.Log($"<color=#00FFFF><b>【快照保存成功】</b></color> 已存储探测用例: {filePath}");
    }

    [ContextMenu("2. 一键运行所有范围探测用例 (Run All Test Cases)")]
    public void RunAllTestCases()
    {
        string dirPath = GetTestCaseDirectory();
        if (!Directory.Exists(dirPath)) return;

        string[] files = Directory.GetFiles(dirPath, "*.json");
        if (files.Length == 0) return;

        int passCount = 0;
        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            TestCaseData data = JsonUtility.FromJson<TestCaseData>(json);

            if (ExecuteSingleTest(data)) passCount++;
        }

        Debug.Log($"<color=#00FF00><b>【探测用例批处理完毕】</b></color> 总计: {files.Length} | 通过: {passCount} | 失败: {files.Length - passCount}");
    }

    private bool ExecuteSingleTest(TestCaseData data)
    {
        var outReachableNodes = new NativeList<int2>(Allocator.TempJob);

        NativeArray<Node2DStaticState> simStaticGrid = new NativeArray<Node2DStaticState>(data.staticNodes.Count, Allocator.TempJob);
        for (int i = 0; i < data.staticNodes.Count; i++)
        {
            var sn = data.staticNodes[i];
            simStaticGrid[i] = new Node2DStaticState
            {
                gridX = sn.gridX,
                gridY = sn.gridY,
                worldPosition = new Vector3(sn.worldPosX, sn.worldPosY, sn.worldPosZ),
                floorHeight = sn.floorHeight,
                nodeHeight = sn.nodeHeight,
                type = (NodeType)sn.type,
                isEdge = sn.isEdge,
                ladderTargetIndex = sn.ladderTargetIndex
            };
        }

        var simDeltas = new FixedList32Bytes<int>();
        if (data.floorHeightDeltas != null)
        {
            foreach (var delta in data.floorHeightDeltas) simDeltas.Add(delta);
        }

        SharedGridData simSharedData = new SharedGridData
        {
            SizeX = data.gridSizeX,
            SizeY = data.gridSizeY,
            StaticGrid = simStaticGrid,
            FloorHeightDeltas = simDeltas
        };

        NativeArray<SurfaceData> simSurfaces = new NativeArray<SurfaceData>(data.surfaces.Count, Allocator.TempJob);
        for (int i = 0; i < data.surfaces.Count; i++)
        {
            simSurfaces[i] = new SurfaceData { movementPenalty = data.surfaces[i].movementPenalty, isDippable = data.surfaces[i].isDippable };
        }

        BattleState simBattleState = new BattleState();
        simBattleState.Allocate();
        simBattleState.isSimulation = true;
        simBattleState.gridSizeX = data.gridSizeX;
        simBattleState.gridSizeY = data.gridSizeY;

        foreach (var dn in data.dynamicNodes)
        {
            simBattleState.dynamicGridStates.Add(dn.index, new Node2DDynamicState(dn.occupyingUnitID, (SurfaceType)dn.currentSurface, dn.surfaceDuration));
        }

        int ignorableID = -1;
        foreach (var dummy in data.unitStates)
        {
            ref UnitState u = ref simBattleState.GetUnitStateByRawIndex(dummy.index);
            u.battleID = dummy.battleID;
            u.gridX = dummy.gridX;
            u.gridY = dummy.gridY;
            u.isDead = dummy.isDead;
            u.faction = (UnitFaction)dummy.faction;

            if (u.gridX == data.startPos.x && u.gridY == data.startPos.y)
            {
                ignorableID = u.battleID;
            }
        }

        try
        {
            PathfindingUtility.GetMixedReachableNodes(
    in simSharedData, in simBattleState, in simSurfaces,
    new int2(data.startPos.x, data.startPos.y),
    data.maxMovePoints, data.maxJumps, data.maxJumpRange,
    ignorableID,
    ref outReachableNodes
);

            if (outReachableNodes.Length != data.expectedReachableNodes.Count)
            {
                Debug.LogError($"[测试失败] {data.testName} - 可达地块总数不匹配！预期: {data.expectedReachableNodes.Count}, 实际: {outReachableNodes.Length}");
                return false;
            }

            HashSet<string> expectedSet = new HashSet<string>();
            foreach (var exp in data.expectedReachableNodes) expectedSet.Add($"{exp.x},{exp.y}");

            for (int i = 0; i < outReachableNodes.Length; i++)
            {
                string key = $"{outReachableNodes[i].x},{outReachableNodes[i].y}";
                if (!expectedSet.Contains(key))
                {
                    Debug.LogError($"[测试失败] {data.testName} - 发现不应抵达的坐标！坐标: ({outReachableNodes[i].x}, {outReachableNodes[i].y})");
                    return false;
                }
            }

            Debug.Log($"[测试通过] {data.testName}");
            return true;
        }
        finally
        {
            outReachableNodes.Dispose();
            simStaticGrid.Dispose();
            simSurfaces.Dispose();
            if (simBattleState.IsAllocated) simBattleState.Dispose();
        }
    }

    private string GetTestCaseDirectory()
    {
        MonoScript ms = MonoScript.FromMonoBehaviour(this);
        string scriptPath = AssetDatabase.GetAssetPath(ms);
        string scriptDir = Path.GetDirectoryName(scriptPath);
        string testCaseDir = Path.Combine(scriptDir, "Reachable_TestCases");

        if (!Directory.Exists(testCaseDir)) Directory.CreateDirectory(testCaseDir);
        return testCaseDir;
    }

    [Serializable]
    public class TestCaseData
    {
        public string testName;
        public Vector2Int startPos;
        public int maxMovePoints, maxJumps, maxJumpRange;
        public int gridSizeX, gridSizeY;

        public List<SerializableInt2> expectedReachableNodes;

        public List<SerializableStaticNode> staticNodes;
        public List<int> floorHeightDeltas;
        public List<SerializableSurfaceData> surfaces;
        public List<SerializableDynamicNodeKV> dynamicNodes;
        public List<SerializableDummyUnit> unitStates;
    }

    [Serializable] public struct SerializableInt2 { public int x, y; }

    [Serializable] public struct SerializableSurfaceData { public int movementPenalty; public bool isDippable; }

    [Serializable] public struct SerializableDynamicNodeKV { public int index, occupyingUnitID, currentSurface, surfaceDuration; }

    [Serializable]
    public struct SerializableStaticNode
    {
        public int gridX, gridY;
        public float worldPosX, worldPosY, worldPosZ;
        public int floorHeight, nodeHeight, type;
        public bool isEdge; public int ladderTargetIndex;
    }

    [Serializable]
    public struct SerializableDummyUnit
    {
        public int index, battleID, gridX, gridY;
        public bool isDead; public int faction;
    }

#endif
}