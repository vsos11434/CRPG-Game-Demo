using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static class InventoryProcessor
{
    public static void InitializeBackpack(ref UnitState state, int maxSlots = 42)
    {
        state.backpackSlots.Clear();
        for (int i = 0; i < maxSlots; i++)
        {
            state.backpackSlots.Add(new InventorySlotState(0, 0));
        }

        state.equipmentUUIDs.Clear();
        for (int i = 0; i < EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT; i++)
        {
            state.equipmentUUIDs.Add(0);
        }
    }

    public static int AddItem(ref BattleState battleState, int battleID, ItemInstance itemToAdd, int amount)
    {
        if (amount <= 0) { return 0; }

        if (!battleState.IsValidBattleID(battleID))
        {
            return 0;
        }

        ref UnitState state = ref battleState.GetUnitState(battleID);

        int originalAmount = amount;

        while (amount > 0)
        {
            int stackableIndex = itemToAdd.IsStackable ? FindStackableSlotIndex(ref state.backpackSlots, itemToAdd) : -1;

            if (stackableIndex != -1)
            {
                InventorySlotState slot = state.backpackSlots[stackableIndex];

                int spaceRemaining = itemToAdd.MaxStack - slot.stackSize;
                int amountToAdd = Mathf.Min(amount, spaceRemaining);

                slot.AddToStack(amountToAdd);

                state.backpackSlots[stackableIndex] = slot;

                amount -= amountToAdd;
            }
            else
            {
                int emptyIndex = FindEmptySlotIndex(ref state.backpackSlots);

                if (emptyIndex == -1)
                {
                    break;
                }

                int amountToAdd = Mathf.Min(amount, itemToAdd.MaxStack);

                ItemInstance newInstance = itemToAdd.Clone();

                InventorySlotState slot = state.backpackSlots[emptyIndex];
                slot.itemUUID = newInstance.instanceID;
                slot.stackSize = amountToAdd;
                state.backpackSlots[emptyIndex] = slot;

                amount -= amountToAdd;
            }
        }

        if (!battleState.isSimulation && originalAmount - amount > 0)
        {
            EventManager.TriggerUnitInventoryChanged(battleID);
        }

        return originalAmount - amount;
    }

    public static bool RemoveItem(ref BattleState battleState, int battleID, ItemInstance targetItem, int amount = 1)
    {
        if (amount <= 0) { return false; }

        if (!battleState.IsValidBattleID(battleID))
        {
            return false;
        }

        ref UnitState state = ref battleState.GetUnitState(battleID);

        int totalCount = 0;
        for (int i = 0; i < state.backpackSlots.Length; i++)
        {
            InventorySlotState slot = state.backpackSlots[i];
            if (!slot.IsEmpty)
            {
                ItemInstance item = slot.GetItemInstance();
                if (item != null && item.IsSameAs(targetItem))
                {
                    totalCount += slot.stackSize;
                }
            }
        }

        if (totalCount < amount) return false;

        int amountToRemove = amount;

        for (int i = state.backpackSlots.Length - 1; i >= 0; i--)
        {
            InventorySlotState slot = state.backpackSlots[i];
            if (!slot.IsEmpty)
            {
                ItemInstance item = slot.GetItemInstance();
                if (item != null && item.IsSameAs(targetItem))
                {
                    if (slot.stackSize >= amountToRemove)
                    {
                        slot.RemoveFromStack(amountToRemove);
                        state.backpackSlots[i] = slot;

                        amountToRemove = 0;
                        break;
                    }
                    else
                    {
                        amountToRemove -= slot.stackSize;

                        slot.Clear();
                        state.backpackSlots[i] = slot;
                    }
                }
            }
        }

        if (!battleState.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(battleID);
        }

        return true;
    }

    public static bool RemoveItem(ref BattleState battleState, int battleID, int targetUUID, int amount = 1)
    {
        if (!battleState.IsValidBattleID(battleID)) { return false; }

        ref UnitState state = ref battleState.GetUnitState(battleID);

        if (amount <= 0 || targetUUID == 0) return false;

        int totalCount = 0;
        for (int i = 0; i < state.backpackSlots.Length; i++)
        {
            InventorySlotState slot = state.backpackSlots[i];

            if (!slot.IsEmpty && slot.itemUUID == targetUUID)
            {
                totalCount += slot.stackSize;
            }
        }

        if (totalCount < amount) return false;

        int amountToRemove = amount;

        for (int i = state.backpackSlots.Length - 1; i >= 0; i--)
        {
            InventorySlotState slot = state.backpackSlots[i];

            if (!slot.IsEmpty && slot.itemUUID == targetUUID)
            {
                if (slot.stackSize >= amountToRemove)
                {
                    slot.RemoveFromStack(amountToRemove);
                    state.backpackSlots[i] = slot;

                    amountToRemove = 0;
                    break;
                }
                else
                {
                    amountToRemove -= slot.stackSize;

                    slot.Clear();
                    state.backpackSlots[i] = slot;
                }
            }
        }

        if (!battleState.isSimulation)
        {
            DispatchInventoryEvent(state.battleID);
        }

        return true;
    }

    [BurstDiscard]
    private static void DispatchInventoryEvent(int battleID)
    {
        EventManager.TriggerUnitInventoryChanged(battleID);
    }

    public static int SplitSlotForEquip(ref BattleState context, int battleID, int originalSlotIndex)
    {
        ref UnitState state = ref context.GetUnitState(battleID);
        if (state.IsEmpty || state.backpackSlots.Length <= originalSlotIndex) return originalSlotIndex;

        InventorySlotState originalSlot = state.backpackSlots[originalSlotIndex];
        if (originalSlot.stackSize <= 1) return originalSlotIndex;

        int emptyIndex = FindEmptySlotIndex(ref state.backpackSlots);
        if (emptyIndex == -1)
        {
            Debug.LogWarning("背包已满，无法拆分物品！");
            return originalSlotIndex;
        }

        originalSlot.RemoveFromStack(1);
        state.backpackSlots[originalSlotIndex] = originalSlot;

        ItemInstance newItemInstance = originalSlot.GetItemInstance().Clone();

        InventorySlotState emptySlot = state.backpackSlots[emptyIndex];
        emptySlot.itemUUID = newItemInstance.instanceID;
        emptySlot.stackSize = 1;
        state.backpackSlots[emptyIndex] = emptySlot;

        if (!context.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(battleID);
        }

        return emptyIndex;
    }

    public static void SortAndMergeInventory(ref BattleState context, int battleID, SortType sortType)
    {
        ref UnitState state = ref context.GetUnitState(battleID);
        if (state.IsEmpty || state.backpackSlots.Length == 0) return;

        List<InventorySlotState> validItems = new List<InventorySlotState>();
        for (int i = 0; i < state.backpackSlots.Length; i++)
        {
            if (!state.backpackSlots[i].IsEmpty)
            {
                validItems.Add(state.backpackSlots[i]);
            }
        }

        for (int i = 0; i < validItems.Count; i++)
        {
            InventorySlotState slotI = validItems[i];
            if (slotI.stackSize <= 0) continue;

            ItemInstance itemI = slotI.GetItemInstance();
            if (itemI == null || !itemI.IsStackable) continue;

            for (int j = i + 1; j < validItems.Count; j++)
            {
                InventorySlotState slotJ = validItems[j];
                if (slotJ.stackSize <= 0) continue;

                ItemInstance itemJ = slotJ.GetItemInstance();
                if (itemJ != null && itemI.IsSameAs(itemJ))
                {
                    int spaceRemaining = itemI.MaxStack - slotI.stackSize;
                    if (spaceRemaining > 0)
                    {
                        int moveAmount = Mathf.Min(spaceRemaining, slotJ.stackSize);

                        slotI.stackSize += moveAmount;
                        slotJ.stackSize -= moveAmount;

                        validItems[i] = slotI;
                        validItems[j] = slotJ;
                    }
                    if (slotI.stackSize >= itemI.MaxStack) break;
                }
            }
        }

        validItems.RemoveAll(slot => slot.stackSize <= 0);

        validItems.Sort((a, b) =>
{
    ItemInstance instanceA = a.GetItemInstance();
    ItemInstance instanceB = b.GetItemInstance();
    if (instanceA == null || instanceB == null) return 0;

    ItemData dataA = instanceA.data;
    ItemData dataB = instanceB.data;
    int result = 0;

    switch (sortType)
    {
        case SortType.Time:
            result = instanceB.acquireId.CompareTo(instanceA.acquireId);
            break;

        case SortType.Quality:
            break;

        case SortType.Value:
            result = dataB.value.CompareTo(dataA.value);
            break;

        case SortType.Weight:
            result = dataB.weight.CompareTo(dataA.weight);
            break;
    }
    if (result == 0) result = instanceB.acquireId.CompareTo(instanceA.acquireId);
    return result;
});

        for (int i = 0; i < state.backpackSlots.Length; i++)
        {
            InventorySlotState currentSlot = state.backpackSlots[i];

            if (i < validItems.Count)
            {
                currentSlot.itemUUID = validItems[i].itemUUID;
                currentSlot.stackSize = validItems[i].stackSize;
            }
            else
            {
                currentSlot.Clear();
            }

            state.backpackSlots[i] = currentSlot;
        }

        if (!context.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(battleID);
        }
    }

    public static List<ActionPayload> GeneratePayloadsByLogic<T>(ref BattleState context, int battleID) where T : ItemActionLogic
    {
        List<ActionPayload> payloads = new List<ActionPayload>();

        if (!context.IsValidBattleID(battleID)) return payloads;

        ref UnitState state = ref context.GetUnitState(battleID);

        if (state.backpackSlots.Length == 0) return payloads;

        for (int i = 0; i < state.backpackSlots.Length; i++)
        {
            InventorySlotState slot = state.backpackSlots[i];

            if (!slot.IsEmpty)
            {
                ItemInstance itemInst = slot.GetItemInstance();

                if (itemInst != null && itemInst.data != null && itemInst.data.GetLogic<T>() != null)
                {
                    payloads.Add(new ActionPayload(battleID, new int2(-1, -1), new int2(state.gridX, state.gridY), slot.itemUUID));
                }
            }
        }
        return payloads;
    }

    public static void SwapOrMergeItems(ref BattleState context, int srcBattleID, int srcIndex, int dstBattleID, int dstIndex)
    {
        ref UnitState srcState = ref context.GetUnitState(srcBattleID);
        ref UnitState dstState = ref context.GetUnitState(dstBattleID);

        if (srcState.IsEmpty || dstState.IsEmpty) return;

        InventorySlotState srcSlot = srcState.backpackSlots[srcIndex];
        InventorySlotState dstSlot = dstState.backpackSlots[dstIndex];
        if (srcSlot.IsEmpty) return;

        ItemInstance srcItem = srcSlot.GetItemInstance();
        ItemInstance dstItem = dstSlot.GetItemInstance();

        if (dstItem != null && srcItem.IsSameAs(dstItem) && dstItem.IsStackable)
        {
            int spaceRemaining = dstItem.MaxStack - dstSlot.stackSize;
            if (spaceRemaining > 0)
            {
                int amountToMove = Mathf.Min(srcSlot.stackSize, spaceRemaining);
                dstSlot.AddToStack(amountToMove);
                srcSlot.RemoveFromStack(amountToMove);

                srcState.backpackSlots[srcIndex] = srcSlot;
                dstState.backpackSlots[dstIndex] = dstSlot;
            }
        }
        else
        {
            srcState.backpackSlots[srcIndex] = dstSlot;
            dstState.backpackSlots[dstIndex] = srcSlot;
        }

        if (!context.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(srcBattleID);
            if (srcBattleID != dstBattleID) EventManager.TriggerUnitInventoryChanged(dstBattleID);
        }
    }

    public static bool UnequipToInventory(ref BattleState context, int battleID, int eqSlotIndex, int dstBattleID, int targetInvIndex = -1)
    {
        ref UnitState state = ref context.GetUnitState(battleID);
        ref UnitState dstState = ref context.GetUnitState(dstBattleID);
        if (state.IsEmpty || dstState.IsEmpty) return false;

        int equipUUID = CombatItemProcessor.GetEquipmentID(ref state, eqSlotIndex);
        if (equipUUID == 0) return false;

        if (targetInvIndex == -1)
        {
            targetInvIndex = FindEmptySlotIndex(ref dstState.backpackSlots);
            if (targetInvIndex == -1) return false;
        }
        else
        {
            if (!dstState.backpackSlots[targetInvIndex].IsEmpty) return false;
        }

        InventorySlotState targetSlot = state.backpackSlots[targetInvIndex];
        targetSlot.itemUUID = equipUUID;
        targetSlot.stackSize = 1;
        dstState.backpackSlots[targetInvIndex] = targetSlot;

        CombatItemProcessor.UnequipItem(ref context, battleID, eqSlotIndex);

        if (!context.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(battleID);
            if (battleID != dstBattleID) EventManager.TriggerUnitInventoryChanged(dstBattleID);
        }
        return true;
    }

    public static bool UnequipToLootBag(ref BattleState context, int battleID, int eqSlotIndex, int targetInvIndex = -1)
    {
        if (!context.IsValidBattleID(battleID)) { return false; }
        ref UnitState state = ref context.GetUnitState(battleID);
        if (state.IsEmpty || state.isDead) return false;

        int equipUUID = CombatItemProcessor.GetEquipmentID(ref state, eqSlotIndex);
        if (equipUUID == 0) return false;

        return true;
    }

    public static void EquipFromInventory(ref BattleState context, int srcBattleID, int invSlotIndex, int dstBattleID, int eqSlotIndex)
    {
        ref UnitState srcState = ref context.GetUnitState(srcBattleID);
        ref UnitState dstState = ref context.GetUnitState(dstBattleID);

        if (srcState.IsEmpty || dstState.IsEmpty || srcState.backpackSlots.Length <= invSlotIndex) return;

        InventorySlotState invSlot = srcState.backpackSlots[invSlotIndex];
        if (invSlot.IsEmpty) return;

        int itemToEquipUUID = invSlot.itemUUID;

        int oldEqUUID = CombatItemProcessor.GetEquipmentID(ref dstState, eqSlotIndex);

        if (srcBattleID == dstBattleID)
        {
            if (oldEqUUID != 0)
            {
                invSlot.itemUUID = oldEqUUID;
                invSlot.stackSize = 1;
            }
            else
            {
                invSlot.Clear();
            }
            srcState.backpackSlots[invSlotIndex] = invSlot;
        }
        else
        {
            if (oldEqUUID != 0)
            {
                bool unequipSuccess = InventoryProcessor.UnequipToInventory(ref context, dstBattleID, eqSlotIndex, -1);

                if (!unequipSuccess)
                {
                    Debug.LogWarning($"[拒绝交易] 目标 {dstBattleID} 的背包已满，无法卸下旧装备！");
                    return;
                }
            }

            invSlot.Clear();
            srcState.backpackSlots[invSlotIndex] = invSlot;
        }

        CombatItemProcessor.EquipItem(ref context, dstBattleID, eqSlotIndex, itemToEquipUUID);

        if (!context.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(srcBattleID);
            if (srcBattleID != dstBattleID)
            {
                EventManager.TriggerUnitInventoryChanged(dstBattleID);
            }
        }
    }

    public static int AddItemToIndex(ref BattleState battleState, int targetBattleID, int targetIndex, ItemInstance itemToAdd, int amount)
    {
        if (amount <= 0 || !battleState.IsValidBattleID(targetBattleID)) return 0;

        ref UnitState state = ref battleState.GetUnitState(targetBattleID);

        if (targetIndex < 0 || targetIndex >= state.backpackSlots.Length) return 0;

        InventorySlotState targetSlot = state.backpackSlots[targetIndex];

        int amountAdded = 0;

        if (targetSlot.IsEmpty)
        {
            int amountToPlace = Mathf.Min(amount, itemToAdd.MaxStack);

            ItemInstance newInstance = itemToAdd.Clone();
            targetSlot.itemUUID = newInstance.instanceID;
            targetSlot.stackSize = amountToPlace;

            amountAdded = amountToPlace;
        }
        else
        {
            ItemInstance existingItem = targetSlot.GetItemInstance();

            if (existingItem != null && existingItem.IsSameAs(itemToAdd) && existingItem.IsStackable)
            {
                int spaceRemaining = existingItem.MaxStack - targetSlot.stackSize;
                amountAdded = Mathf.Min(amount, spaceRemaining);
                targetSlot.stackSize += amountAdded;
            }
            else
            {
                return 0;
            }
        }

        state.backpackSlots[targetIndex] = targetSlot;

        if (amountAdded > 0 && !battleState.isSimulation)
        {
            EventManager.TriggerUnitInventoryChanged(targetBattleID);
        }

        return amountAdded;
    }

    private static int FindStackableSlotIndex(ref FixedList128Bytes<InventorySlotState> slots, ItemInstance targetItem)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty)
            {
                ItemInstance slotItem = slots[i].GetItemInstance();
                if (slotItem != null && slotItem.IsSameAs(targetItem) && slots[i].stackSize < targetItem.MaxStack)
                {
                    return i;
                }
            }
        }
        return -1;
    }

    public static int FindEmptySlotIndex(ref FixedList128Bytes<InventorySlotState> slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty)
            {
                return i;
            }
        }
        return -1;
    }
}