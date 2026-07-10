using System;
using System.Collections.Generic;
using UnityEngine;

public enum SortType
{
    Time, Quality, Value, Weight
}

public class InventorySystem : MonoBehaviour
{
    [Header("配置")]
    public int maxSlots = 42;

    public InventoryData inventoryData;

    public event Action OnInventoryChanged;

    private int battleID = 0;

    private void Awake()
    {
        inventoryData = new InventoryData(maxSlots);
    }

    private void OnEnable()
    {
        EventManager.OnInventorySortRequested += HandleSortRequested;
        EventManager.OnUnitInventoryChanged += HandleUnitInventoryChanged;
    }

    private void OnDisable()
    {
        EventManager.OnInventorySortRequested -= HandleSortRequested;
        EventManager.OnUnitInventoryChanged -= HandleUnitInventoryChanged;
    }

    private void HandleCombatStarted()
    {
        Unit myUnit = GetComponent<Unit>();
        if (myUnit != null && TurnManager.Instance != null)
        {
            this.battleID = myUnit.battleID; inventoryData.ownerUnitID = myUnit.globalID;

            ref UnitState state = ref TurnManager.Instance.RealBattleState.GetUnitState(this.battleID);

            if (state.backpackSlots.Length == 0)
            {
                InventoryProcessor.InitializeBackpack(ref state, maxSlots);
            }

            foreach (var entry in starterItems)
            {
                if (entry.item != null)
                {
                    InventoryProcessor.AddItem(ref TurnManager.Instance.RealBattleState, this.battleID, new ItemInstance(entry.item), entry.count);
                }
            }

            SyncMirrorData();
        }
        else if (inventoryData != null)
        {
            inventoryData.ownerUnitID = -1;
        }
    }

    public void BakeToSandbox(ref BattleState battleState, int assignedBattleID, int globalID)
    {
        this.battleID = assignedBattleID;
        this.inventoryData.ownerUnitID = globalID;

        ref UnitState state = ref battleState.GetUnitState(this.battleID);

        if (state.backpackSlots.Length == 0)
        {
            InventoryProcessor.InitializeBackpack(ref state, maxSlots);
        }

        foreach (var entry in starterItems)
        {
            if (entry.item != null)
            {
                InventoryProcessor.AddItem(ref battleState, this.battleID, new ItemInstance(entry.item), entry.count);
            }
        }

        SyncMirrorData();
    }

    public void RestoreFromSandbox(int assignedBattleID, int globalID)
    {
        this.battleID = assignedBattleID;
        this.inventoryData.ownerUnitID = globalID;

        SyncMirrorData();

        Debug.Log($"<color=green>[背包恢复]</color> {gameObject.name} 成功对齐沙盘背包数据。");
    }

    private void HandleUnitInventoryChanged(int changedBattleID)
    {
        if (this.battleID == changedBattleID)
        {
            SyncMirrorData();
        }
    }

    private void SyncMirrorData()
    {
        if (TurnManager.Instance == null || battleID == -1) return;

        ref UnitState state = ref TurnManager.Instance.RealBattleState.GetUnitState(this.battleID);
        if (state.IsEmpty)
        {
            Debug.LogWarning($"<color=red>[背包同步中断]</color> 单位 {gameObject.name} (BattleID:{this.battleID}) 的沙盘数据为空！");
            return;
        }

        int validItemCount = 0;
        for (int i = 0; i < maxSlots; i++)
        {
            if (i < state.backpackSlots.Length)
            {
                int uuid = state.backpackSlots[i].itemUUID;
                inventoryData.slots[i].itemUUID = uuid;
                inventoryData.slots[i].stackSize = state.backpackSlots[i].stackSize;

                if (uuid != 0)
                {
                    validItemCount++;
                    if (RuntimeItemManager.GetItem(uuid) == null)
                    {
                        Debug.LogError($"<color=red>[数据断层]</color> 背包槽位 {i} 引用了 UUID:{uuid}，但在 RuntimeItemManager 中找不到实例！");
                    }
                }
            }
        }
        Debug.Log($"<color=cyan>[背包同步完成]</color> {gameObject.name} 恢复了 {validItemCount} 个物品。");

        inventoryData.MarkAsChanged();
        OnInventoryChanged?.Invoke();
    }

    private void HandleSortRequested(InventoryData targetData, SortType sortType)
    {
        if (this.inventoryData == targetData)
        {
            SortAndMergeInventory(sortType);
        }
    }

    public bool AddItem(ItemInstance itemToAdd, int amount)
    {
        if (battleID == -1) return false;

        int remaining = InventoryProcessor.AddItem(ref TurnManager.Instance.RealBattleState, this.battleID, itemToAdd, amount);

        return remaining == 0;
    }

    public bool RemoveItem(ItemInstance targetItem, int amount = 1)
    {
        if (battleID == -1) return false;
        return InventoryProcessor.RemoveItem(ref TurnManager.Instance.RealBattleState, this.battleID, targetItem, amount);
    }

    public List<InventorySlotState> GetSlots()
    {
        return new List<InventorySlotState>(inventoryData.slots);
    }

    public int SplitSlotForEquip(int originalSlotIndex)
    {
        if (battleID == -1) return originalSlotIndex;
        return InventoryProcessor.SplitSlotForEquip(ref TurnManager.Instance.RealBattleState, this.battleID, originalSlotIndex);
    }

    [Header("调试 / 初始物品")]
    public List<StarterItem> starterItems;

    [System.Serializable]
    public struct StarterItem
    {
        public ItemData item;
        public int count;
    }

    public void SortAndMergeInventory(SortType sortType)
    {
        if (battleID == -1) return; InventoryProcessor.SortAndMergeInventory(ref TurnManager.Instance.RealBattleState, this.battleID, sortType);
    }

    [ContextMenu("🔥 测试一键整理 (按品质)")]
    public void DebugSortByQuality()
    {
        SortAndMergeInventory(SortType.Quality);
        Debug.Log("已触发品质整理！");
    }

    [ContextMenu("🔥 测试一键整理 (按时间)")]
    public void DebugSortByTime()
    {
        SortAndMergeInventory(SortType.Time);
        Debug.Log("已触发时间整理！");
    }

    [ContextMenu("🔥 测试一键整理 (按价值)")]
    public void DebugSortByValue()
    {
        SortAndMergeInventory(SortType.Value);
        Debug.Log("已触发价值整理！贵的都在前面了！");
    }

    [ContextMenu("🔥 测试一键整理 (按重量)")]
    public void DebugSortByWeight()
    {
        SortAndMergeInventory(SortType.Weight);
        Debug.Log("已触发重量整理！重的都在前面了！");
    }

    [ContextMenu("🔥 暴力打乱背包 (生成碎片)")]
    public void DebugMessUpInventory()
    {
        if (!inventoryData.slots[0].IsEmpty && inventoryData.slots[0].stackSize > 1)
        {
            SplitSlotForEquip(0);
            SplitSlotForEquip(0);
        }
        inventoryData.MarkAsChanged();
        Debug.Log("已故意打乱背包！");
    }
}