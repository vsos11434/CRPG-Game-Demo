using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using static Constants.EquipmentConfig;

public class RuntimeActionTester : MonoBehaviour
{
    [HideInInspector]
    public int selectedBattleID;

    public void RunJobTest()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("<color=yellow>【ActionTester】请先运行游戏 (PlayMode) 再执行测试！</color>");
            return;
        }

        BattleState currentBattleState = TurnManager.Instance.RealBattleState;
        SharedGridData gridData = GridPositionProcessor.CachedSharedData;
        SharedItemDB itemDB = RuntimeItemManager.ItemDB;
        NativeArray<SurfaceData> surfaceData = SurfaceRegistry.SurfaceLookup;
        NativeHashMap<int, UnitFactData> factMap = UnitFactRegistry.GlobalFactDataMap;

        if (!currentBattleState.IsValidBattleID(selectedBattleID))
        {
            Debug.LogError($"<color=red>【ActionTester】无效的 BattleID: {selectedBattleID}，角色可能已死亡或不存在。</color>");
            return;
        }

        PrintDiagnosticReport(currentBattleState, selectedBattleID);

        NativeArray<int> activePool = new NativeArray<int>(1, Allocator.TempJob);
        activePool[0] = selectedBattleID;

        NativeStream resultStream = new NativeStream(1, Allocator.TempJob);

        var job = new ActionGatheringJob
        {
            GridData = gridData,
            ItemDB = itemDB,
            SurfaceData = surfaceData,
            FactDataMap = factMap,
            ResultStream = resultStream.AsWriter()
        };

        StatQueryPipeline.GetStat(ref currentBattleState, in factMap, selectedBattleID, StatQueryPhase.MaxJumpRange, in itemDB);
        StatQueryPipeline.GetStat(ref currentBattleState, in factMap, selectedBattleID, StatQueryPhase.MaxThrowRange, in itemDB);
        StatQueryPipeline.GetStat(ref currentBattleState, in factMap, selectedBattleID, StatQueryPhase.MaxHP, in itemDB);

        job.Run(activePool.Length);

        PrintStreamResults(currentBattleState, resultStream);

        activePool.Dispose();
        resultStream.Dispose();
    }

    private void PrintDiagnosticReport(BattleState state, int unitID)
    {
        StringBuilder sb = new StringBuilder();
        ref readonly UnitState unit = ref state.GetUnitStateReadOnly(unitID);

        sb.AppendLine($"<color=#FFFF00><b>=== 🩺 [ActionTester] 战前终极体检报告 (ID: {unitID}) ===</b></color>");

        sb.AppendLine($"<b>实体状态:</b> IsEmpty = {unit.IsEmpty}, IsDead = {unit.isDead}");
        sb.AppendLine($"<b>当前坐标:</b> ({unit.gridX}, {unit.gridY})");

        sb.AppendLine($"<b>三围资源:</b> AP = {unit.actionPoints} | BonusAP = {unit.bonusActionPoints} | MovePoints = {unit.currentMovePoints}");

        sb.AppendLine($"<b>动作掩码 (availableActionFlags):</b> {unit.availableActionFlags} ({(uint)unit.availableActionFlags})");
        if (unit.availableActionFlags == 0)
        {
            sb.AppendLine("<color=red><b>【致命问题】</b>该单位的 availableActionFlags 为 0，这意味着系统根本没给它赋予任何可执行的动作！</color>");
        }

        sb.AppendLine("<b>--- 模拟资源鉴权 (UnitCostProcessor) ---</b>");
        int validActionCount = 0;
        foreach (ActionID action in System.Enum.GetValues(typeof(ActionID)))
        {
            if (action == ActionID.None) continue;

            if (((uint)action & ((uint)action - 1)) != 0) continue;

            if (((uint)unit.availableActionFlags & (uint)action) != 0)
            {
                bool hasRes = UnitCostProcessor.HasEnoughResources(in unit, action);
                sb.AppendLine($"  - [{action}]: {(hasRes ? "<color=green>资源充足</color>" : "<color=red>被拦截 (AP/BonusAP不够)</color>")}");
                if (hasRes) validActionCount++;
            }
        }
        if (validActionCount == 0 && unit.availableActionFlags != 0)
        {
            sb.AppendLine("<color=red><b>【致命问题】</b>虽然有动作权限，但所有动作的 AP/BonusAP 都不够扣，全部被拦截！</color>");
        }

        sb.AppendLine("<b>--- 装备与背包状态 ---</b>");
        sb.AppendLine($"  - 主手武器 UUID: {unit.equipmentUUIDs[MainHand]}");
        int validItems = 0;
        for (int i = 0; i < unit.backpackSlots.Length; i++)
        {
            if (!unit.backpackSlots[i].IsEmpty)
            {
                validItems++;
                sb.AppendLine($"  - 背包槽 [{i}]: 物品UUID = {unit.backpackSlots[i].itemUUID}, 数量 = {unit.backpackSlots[i].stackSize}");
            }
        }
        sb.AppendLine($"  - 背包内总计有效物品类数: {validItems}");

        Debug.Log(sb.ToString());
    }

    private void PrintStreamResults(BattleState state, NativeStream stream)
    {
        NativeStream.Reader reader = stream.AsReader();

        int totalActions = reader.BeginForEachIndex(0);

        if (totalActions <= 0)
        {
            Debug.Log("<color=orange>【ActionTester】该单位没有收集到任何合法动作。</color>");
            return;
        }

        StringBuilder sb = new StringBuilder();
        ref UnitState unit = ref state.GetUnitState(selectedBattleID);

        sb.AppendLine($"<b><color=#00FF00>=== 动作收集报告 ===</color></b>");
        sb.AppendLine($"<b>测试单位</b>: ID {selectedBattleID} (坐标: {unit.gridX}, {unit.gridY})");
        sb.AppendLine($"<b>当前资源</b>: AP {unit.actionPoints} | Bonus {unit.bonusActionPoints} | Move {unit.currentMovePoints}");
        sb.AppendLine($"<b>总计合法目标数</b>: {totalActions}");
        sb.AppendLine("--------------------------------");

        Dictionary<ActionID, List<string>> categorizedResults = new Dictionary<ActionID, List<string>>();

        while (reader.RemainingItemCount > 0)
        {
            var payload = reader.Read<ActionPayload>();

            if (!categorizedResults.ContainsKey(payload.ActionID))
                categorizedResults[payload.ActionID] = new List<string>();

            string itemStr = payload.ItemUUID > 0 ? $"[使用道具 UUID:{payload.ItemUUID}] " : "";
            categorizedResults[payload.ActionID].Add($"- 目标格子: ({payload.TargetGridPos.x}, {payload.TargetGridPos.y}) {itemStr}");
        }
        reader.EndForEachIndex();

        foreach (var kvp in categorizedResults)
        {
            sb.AppendLine($"<b><color=#00FFFF>动作: {kvp.Key}</color></b> (共 {kvp.Value.Count} 个目标)");
            int displayCount = Mathf.Min(kvp.Value.Count, 10);
            for (int i = 0; i < displayCount; i++)
            {
                sb.AppendLine(kvp.Value[i]);
            }
            if (kvp.Value.Count > 10) sb.AppendLine($"  ... 以及其他 {kvp.Value.Count - 10} 个目标.");
            sb.AppendLine();
        }

        Debug.Log(sb.ToString());
    }
}