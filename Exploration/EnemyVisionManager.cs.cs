using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class EnemyVisionManager : MonoBehaviour
{
    private Dictionary<int, List<int2>> enemyVisionCaches = new Dictionary<int, List<int2>>();

    private Dictionary<int2, int> globalVisionMap = new Dictionary<int2, int>();

    private void OnEnable()
    {
        ExplorationEvent.OnExplorationNodeReached += HandleExplorationNodeReached;
        ExplorationEvent.OnEnemyVisionDirty += RebuildSpecificEnemyVision;
        CombatEvent.OnCombatEnded += RebuildGlobalVisionMap;
        CombatEvent.OnUnitDied += HandleUnitDied;

        ExplorationEvent.OnExplorationLeaderChanged += HandleExplorationLeaderChanged;

        EventManager.OnGameLoadCompleted += HandleGameLoadCompleted;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnExplorationNodeReached -= HandleExplorationNodeReached;
        ExplorationEvent.OnEnemyVisionDirty -= RebuildSpecificEnemyVision;
        CombatEvent.OnCombatEnded -= RebuildGlobalVisionMap;

        CombatEvent.OnUnitDied -= HandleUnitDied;
        ExplorationEvent.OnExplorationLeaderChanged -= HandleExplorationLeaderChanged;

        EventManager.OnGameLoadCompleted -= HandleGameLoadCompleted;
    }

    public void HandleGameLoadCompleted(GameState gameState) => PerformStaticVisionCheck();

    private void HandleExplorationLeaderChanged(int oldLeaderID, int newLeaderID)
    {
        Debug.Log($"<color=green>[视野系统]</color> 察觉到队长变更 ({oldLeaderID} -> {newLeaderID})，立刻执行全图静态视野查岗！");

        PerformStaticVisionCheck();
    }

    private void RebuildSpecificEnemyVision(int enemyGlobalID)
    {
        Unit enemyUnit = UnitRegistry.GetAvatar(enemyGlobalID);

        if (enemyUnit == null || enemyUnit.GetStateRef().IsEmpty || enemyUnit.GetStateRef().isDead) return;

        var profile = enemyUnit.GetComponent<EnemyVisionProfile>();
        if (profile == null) return;

        Node2D startNode = enemyUnit.GetCurrentLogicalNode();
        if (startNode == null) return;

        int2 sourcePos = new int2(startNode.gridX, startNode.gridY);

        NativeList<int2> visualPositions = new NativeList<int2>(Allocator.Temp);

        switch (profile.shapeType)
        {
            case VisionShapeType.Arc:
                PathfindingUtility.GetArcVisualPositions(
                    in GridPositionProcessor.CachedSharedData, sourcePos,
                    profile.currentFaceDirection,
                    profile.visionRange,
                    ref visualPositions,
                    shouldCheckLineOfSight: true,
                    allowCrossFloor: true
                );
                break;

            case VisionShapeType.Circle:
                break;

            case VisionShapeType.Line:
                break;
        }

        if (!enemyVisionCaches.ContainsKey(enemyGlobalID))
            enemyVisionCaches[enemyGlobalID] = new List<int2>();

        enemyVisionCaches[enemyGlobalID].Clear();
        for (int i = 0; i < visualPositions.Length; i++)
        {
            enemyVisionCaches[enemyGlobalID].Add(visualPositions[i]);
        }

        visualPositions.Dispose();
        RebuildGlobalVisionMap();
    }

    private void RebuildGlobalVisionMap()
    {
        globalVisionMap.Clear();
        foreach (var kvp in enemyVisionCaches)
        {
            int spotterID = kvp.Key;
            List<int2> tiles = kvp.Value;

            for (int i = 0; i < tiles.Count; i++)
            {
                globalVisionMap[tiles[i]] = spotterID;
            }
        }

        PerformStaticVisionCheck();

        ExplorationEvent.TriggerGlobalVisionMapUpdated(globalVisionMap.Keys);
    }

    private void PerformStaticVisionCheck()
    {
        ref PartyRosterState roster = ref GlobalStateRegistry.PartyRoster;
        for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
        {
            int targetID = roster.ActivePartyGlobalIDs[i];

            if (!GlobalStateRegistry.ExplorationTargets.IsTarget(targetID)) continue;

            Unit targetUnit = UnitRegistry.GetAvatar(targetID);
            if (targetUnit == null) continue;

            Node2D currentNode = targetUnit.GetCurrentLogicalNode();
            if (currentNode == null) continue;

            int2 currentPos = new int2(currentNode.gridX, currentNode.gridY);

            if (globalVisionMap.TryGetValue(currentPos, out int spotterGlobalID))
            {
                Debug.Log($"<color=red>[静态查岗]</color> 靶标 {targetID} 在坐标 {currentPos} 暴露，被敌人 {spotterGlobalID} 抓获！");

                Unit spotterAvatar = UnitRegistry.GetAvatar(spotterGlobalID);

                VisionPayload visionPayload = new VisionPayload(
                    targetUnit.GetStateRef().battleID,
                    spotterAvatar.GetStateRef().battleID
                );

                HostileIntentContext context = new HostileIntentContext(visionPayload);

                ExplorationEvent.TriggerHostileIntent(context);
            }
        }
    }

    private void HandleExplorationNodeReached(int eventGlobalID, Node2D node)
    {
        if (!GlobalStateRegistry.ExplorationTargets.IsTarget(eventGlobalID)) return;

        int2 playerPos = new int2(node.gridX, node.gridY);

        if (globalVisionMap.TryGetValue(playerPos, out int spotterGlobalID))
        {
            Debug.Log($"<color=red>[警告]</color> 靶标 {eventGlobalID} 走入坐标 {playerPos}，被敌人 {spotterGlobalID} 发现！");

            Unit targetAvatar = UnitRegistry.GetAvatar(eventGlobalID);
            Unit spotterAvatar = UnitRegistry.GetAvatar(spotterGlobalID);

            if (targetAvatar == null || spotterAvatar == null)
            {
                Debug.LogWarning($"[视野系统] 坐标 {playerPos} 发现非法接触，但实体尚未准备就绪，跳过仲裁。");
                return;
            }

            VisionPayload visionPayload = new VisionPayload(
                targetAvatar.GetStateRef().battleID,
                spotterAvatar.GetStateRef().battleID
            );

            HostileIntentContext context = new HostileIntentContext(visionPayload);

            ExplorationEvent.TriggerHostileIntent(context);
        }
    }

    private void HandleUnitDied(DeathEventContext context)
    {
        Unit deadUnit = UnitRegistry.GetAvatarByBattleID(context.DeadUnitID);
        if (deadUnit == null) return;

        int deadGlobalID = deadUnit.globalID;

        if (enemyVisionCaches.ContainsKey(deadGlobalID))
        {
            enemyVisionCaches.Remove(deadGlobalID);
            Debug.Log($"<color=green>[视野清理]</color> 敌人 {deadUnit.unitName} 已死亡，其残留视野已从缓存中抹除！");

            RebuildGlobalVisionMap();
        }
    }

    public void ClearAllVisionData()
    {
        enemyVisionCaches.Clear();
        globalVisionMap.Clear();
        Debug.Log("<color=green>[视野系统]</color> 已手动清空所有旧世界的视野缓存。");
    }
}