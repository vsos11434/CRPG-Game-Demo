using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public class LootManager : MonoBehaviour
{
    private Dictionary<int, LootBagState> activeLootBags = new Dictionary<int, LootBagState>();

    private int nextBagID = 1;

    private void OnEnable()
    {
        CombatEvent.OnCorpseCleanupRequested += HandleCorpseCleanup;
        ExplorationEvent.OnLootBagDestroyed += HandleBagDestroyed;
    }

    private void OnDisable()
    {
        CombatEvent.OnCorpseCleanupRequested -= HandleCorpseCleanup;
        ExplorationEvent.OnLootBagDestroyed -= HandleBagDestroyed;
    }

    private void HandleCorpseCleanup(int flatIndex, FixedList32Bytes<int> droppedItems)
    {
        if (droppedItems == null || droppedItems.Length == 0) return;

        int safeFlatIndex = PathfindingUtility.FindNearestWalkableFlatIndex(flatIndex, in GridPositionProcessor.CachedSharedData);

        if (activeLootBags.TryGetValue(safeFlatIndex, out LootBagState existingBag))
        {
            foreach (int itemUUID in droppedItems)
            {
                AddUUIDToInventoryData(existingBag.ContainerData, itemUUID, 1);
            }

            existingBag.ContainerData.MarkAsChanged();
        }
        else
        {
            LootBagState newBag = new LootBagState(nextBagID++, safeFlatIndex);
            foreach (int itemUUID in droppedItems)
            {
                AddUUIDToInventoryData(newBag.ContainerData, itemUUID, 1);
            }

            activeLootBags.Add(safeFlatIndex, newBag);

            CombatEvent.TriggerLootBagSpawned(newBag);
        }
    }

    private void HandleBagDestroyed(int bagID)
    {
        int targetFlatIndex = -1;
        foreach (var kvp in activeLootBags)
        {
            if (kvp.Value.BagID == bagID)
            {
                targetFlatIndex = kvp.Key;
                break;
            }
        }

        if (targetFlatIndex != -1)
        {
            activeLootBags.Remove(targetFlatIndex);

            ExplorationEvent.TriggerLootBagDestroyed(bagID);
        }
    }

    private void AddUUIDToInventoryData(InventoryData data, int itemUUID, int amount)
    {
        for (int i = 0; i < data.capacity; i++)
        {
            if (data.slots[i].IsEmpty)
            {
                data.slots[i].itemUUID = itemUUID;
                data.slots[i].stackSize = amount;
                break;
            }
        }
    }
}