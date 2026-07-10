using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

#if UNITY_EDITOR

using UnityEditor;

#endif

public class RuntimePathfindingTester : MonoBehaviour
{
    [Header("=== 测试坐标 (网格 XY) ===")]
    public Vector2Int startPos = new Vector2Int(0, 0);

    public Vector2Int targetPos = new Vector2Int(5, 5);

    [Header("=== 寻路能力参数 ===")]
    public int maxMovePoints = 50;

    public int maxJumps = 1;
    public int maxJumpRange = 3;

    [Header("=== 调试显示 ===")]
    public float nodeVisualSize = 0.5f;

    public bool showGizmos = true;

    private List<PathStep> _lastPath = new List<PathStep>();
    private bool _hasPath = false;

    [ContextMenu("执行真实寻路测试 (Test Path)")]
    public void TestPath()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("【寻路测试】请在运行模式 (Play Mode) 下，并且地图加载完毕后点击！");
            return;
        }

        if (!GridPositionProcessor.GlobalStaticGrid.IsCreated)
        {
            Debug.LogError("【寻路测试】地图数据尚未初始化！(GlobalStaticGrid 未分配)");
            return;
        }

        var outPath = new NativeList<PathStep>(Allocator.TempJob);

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
            _hasPath = PathfindingUtility.FindMixedPath(
    in GridPositionProcessor.CachedSharedData,
    in TurnManager.Instance.RealBattleState,
    in surfaceData,
    new int2(startPos.x, startPos.y),
    new int2(targetPos.x, targetPos.y),
    maxMovePoints, maxJumps, maxJumpRange,
    ignorableID: -1,
    ref outPath
);

            _lastPath.Clear();
            if (_hasPath)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine($"<color=#00FF00><b>【寻路成功】</b></color> 总共需要 {outPath.Length} 步到达终点。路线明细：");

                for (int i = 0; i < outPath.Length; i++)
                {
                    PathStep step = outPath[i];
                    _lastPath.Add(step);

                    string typeStr = "普通移动";
                    string colorCode = "#FFFFFF";
                    if (step.IsJump)
                    {
                        typeStr = "🚀 跳跃";
                        colorCode = "#FFFF00";
                    }
                    else if (step.IsLadder)
                    {
                        typeStr = "🪜 爬梯子";
                        colorCode = "#00FFFF";
                    }
                    else if (step.IsWalk)
                    {
                        typeStr = "🚶 普通移动";
                        colorCode = "#AADDFF";
                    }

                    sb.AppendLine($"  [第 {i + 1,2} 步] -> 坐标: ({step.position.x,2}, {step.position.y,2}) | 方式: <color={colorCode}>{typeStr}</color>");
                }

                Debug.Log(sb.ToString());
            }
            else
            {
                Debug.LogWarning("<color=#FF0000><b>【寻路失败】</b></color> 在当前移动点数和跳跃限制下，无法找到抵达目标的路线！");
            }
        }
        finally
        {
            outPath.Dispose();
            if (surfaceCreatedByUs) surfaceData.Dispose();
        }
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || !showGizmos || !_hasPath || _lastPath.Count == 0) return;
        if (!GridPositionProcessor.GlobalStaticGrid.IsCreated) return;

        Vector3 prevPos = Vector3.zero;
        bool isFirst = true;

        foreach (var step in _lastPath)
        {
            Node2DStaticState node = GridPositionProcessor.GetStaticState(step.position.x, step.position.y);
            Vector3 currentWorldPos = node.worldPosition;

            Gizmos.color = step.IsJump ? Color.yellow : step.IsLadder ? Color.cyan : Color.blue;
            Gizmos.DrawSphere(currentWorldPos, nodeVisualSize);

            if (!isFirst) Gizmos.DrawLine(prevPos, currentWorldPos);
            else
            {
                isFirst = false;
                Gizmos.color = Color.green;
                Node2DStaticState startNode = GridPositionProcessor.GetStaticState(startPos.x, startPos.y);
                Gizmos.DrawSphere(startNode.worldPosition, nodeVisualSize * 1.5f);
            }
            prevPos = currentWorldPos;
        }
        Gizmos.color = Color.magenta;
        Gizmos.DrawSphere(prevPos, nodeVisualSize * 1.5f);
    }

#if UNITY_EDITOR

    [ContextMenu("1. 保存当前环境为测试用例 (Save Test Case)")]
    public void SaveTestCase()
    {
        if (!Application.isPlaying)
        {
            Debug.LogError("【测试用例】必须在 Play Mode 下进行保存快照！");
            return;
        }

        TestPath();
        TestCaseData data = new TestCaseData();
        data.testName = $"PathTest_{System.DateTime.Now:yyyyMMdd_HHmmss}";
        data.startPos = startPos;
        data.targetPos = targetPos;
        data.maxMovePoints = maxMovePoints;
        data.maxJumps = maxJumps;
        data.maxJumpRange = maxJumpRange;

        data.expectedHasPath = _hasPath;
        data.expectedSteps = new List<SerializablePathStep>();
        foreach (var step in _lastPath)
        {
            data.expectedSteps.Add(new SerializablePathStep
            {
                x = step.position.x,
                y = step.position.y,
                IsJump = step.IsJump,
                IsLadder = step.IsLadder
            });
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
        foreach (var delta in realSharedData.FloorHeightDeltas)
        {
            data.floorHeightDeltas.Add(delta);
        }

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

        Debug.Log($"<color=#00FFFF><b>【快照保存成功】</b></color> 已存储为无情测试机器的数据燃料: {filePath}");
    }

    [ContextMenu("2. 一键运行所有测试用例 (Run All Test Cases)")]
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

        Debug.Log($"<color=#00FF00><b>【批处理测试完毕】</b></color> 总计: {files.Length} | 通过: {passCount} | 失败: {files.Length - passCount}");
    }

    private bool ExecuteSingleTest(TestCaseData data)
    {
        var outPath = new NativeList<PathStep>(Allocator.TempJob);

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
            foreach (var delta in data.floorHeightDeltas)
            {
                simDeltas.Add(delta);
            }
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

        foreach (var dummy in data.unitStates)
        {
            ref UnitState u = ref simBattleState.GetUnitStateByRawIndex(dummy.index);
            u.battleID = dummy.battleID;
            u.gridX = dummy.gridX;
            u.gridY = dummy.gridY;
            u.isDead = dummy.isDead;
            u.faction = (UnitFaction)dummy.faction;
        }

        bool resultHasPath = false;
        try
        {
            resultHasPath = PathfindingUtility.FindMixedPath(
                in simSharedData,
                in simBattleState,
                in simSurfaces,
                new int2(data.startPos.x, data.startPos.y),
                new int2(data.targetPos.x, data.targetPos.y),
                data.maxMovePoints, data.maxJumps, data.maxJumpRange,
                -1, ref outPath
            );

            if (resultHasPath != data.expectedHasPath)
            {
                Debug.LogError($"[测试失败] {data.testName} - 寻路连通性不匹配！预期: {data.expectedHasPath}, 实际: {resultHasPath}");
                return false;
            }

            if (resultHasPath)
            {
                if (outPath.Length != data.expectedSteps.Count)
                {
                    Debug.LogError($"[测试失败] {data.testName} - 路径长度不匹配！预期: {data.expectedSteps.Count}, 实际: {outPath.Length}");
                    return false;
                }

                for (int i = 0; i < outPath.Length; i++)
                {
                    var actual = outPath[i];
                    var expected = data.expectedSteps[i];

                    if (actual.position.x != expected.x || actual.position.y != expected.y ||
                        actual.IsJump != expected.IsJump || actual.IsLadder != expected.IsLadder)
                    {
                        Debug.LogError($"[测试失败] {data.testName} - 第 {i} 步路径细节不匹配！\n" +
                                       $"预期: ({expected.x}, {expected.y}) Jump:{expected.IsJump}\n" +
                                       $"实际: ({actual.position.x}, {actual.position.y}) Jump:{actual.IsJump}");
                        return false;
                    }
                }
            }

            Debug.Log($"[测试通过] {data.testName}");
            return true;
        }
        finally
        {
            outPath.Dispose();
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
        string testCaseDir = Path.Combine(scriptDir, "Pathfinding_TestCases");

        if (!Directory.Exists(testCaseDir)) Directory.CreateDirectory(testCaseDir);
        return testCaseDir;
    }

    [Serializable]
    public class TestCaseData
    {
        public string testName;
        public Vector2Int startPos;
        public Vector2Int targetPos;
        public int maxMovePoints, maxJumps, maxJumpRange;
        public int gridSizeX, gridSizeY;

        public bool expectedHasPath;
        public List<SerializablePathStep> expectedSteps;

        public List<SerializableStaticNode> staticNodes;
        public List<int> floorHeightDeltas; public List<SerializableSurfaceData> surfaces;
        public List<SerializableDynamicNodeKV> dynamicNodes;
        public List<SerializableDummyUnit> unitStates;
    }

    [Serializable]
    public struct SerializablePathStep
    { public int x, y; public bool IsJump, IsLadder; }

    [Serializable]
    public struct SerializableStaticNode
    {
        public int gridX, gridY;
        public float worldPosX, worldPosY, worldPosZ;
        public int floorHeight, nodeHeight;
        public int type;
        public bool isEdge;
        public int ladderTargetIndex;
    }

    [Serializable]
    public struct SerializableSurfaceData
    { public int movementPenalty; public bool isDippable; }

    [Serializable]
    public struct SerializableDynamicNodeKV
    { public int index, occupyingUnitID, currentSurface, surfaceDuration; }

    [Serializable]
    public struct SerializableDummyUnit
    {
        public int index, battleID, gridX, gridY;
        public bool isDead;
        public int faction;
    }

#endif
}