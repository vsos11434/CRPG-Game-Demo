using SaveSystem;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

public struct SharedItemDB : IDisposable
{
    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, EquipComponent> EquipDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, ThrowComponent> ThrowDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, ConsumeComponent> ConsumeDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, CoatComponent> CoatDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, CoreComponent> CoreDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, FixedList32Bytes<AffixModifier>> AffixDB;

    [NativeDisableContainerSafetyRestriction]
    public NativeHashMap<int, ArrowComponent> ArrowDB;

    public bool IsAllocated =>
        EquipDB.IsCreated &&
        ThrowDB.IsCreated &&
        ConsumeDB.IsCreated &&
        CoatDB.IsCreated &&
        CoreDB.IsCreated &&
        AffixDB.IsCreated &&
        ArrowDB.IsCreated;

    public void Dispose()
    {
        if (EquipDB.IsCreated) EquipDB.Dispose();
        if (ThrowDB.IsCreated) ThrowDB.Dispose();
        if (ConsumeDB.IsCreated) ConsumeDB.Dispose();
        if (CoatDB.IsCreated) CoatDB.Dispose();
        if (CoreDB.IsCreated) CoreDB.Dispose();
        if (AffixDB.IsCreated) AffixDB.Dispose();
        if (ArrowDB.IsCreated) ArrowDB.Dispose();
    }
}

public static class RuntimeItemManager
{
    private static Dictionary<int, ItemInstance> itemRegistry = new Dictionary<int, ItemInstance>();
    private static Dictionary<int, ItemData> itemDataRegistry = new Dictionary<int, ItemData>();
    private static NativeHashMap<int, LootPoolState> lootPoolRegistry;

    private static int nextAvailableId = 1;

    public static SharedItemDB ItemDB;

    public static void Initialize()
    {
        itemRegistry.Clear();
        itemDataRegistry.Clear();
        if (lootPoolRegistry.IsCreated)
        {
            foreach (var kvp in lootPoolRegistry)
            {
                if (kvp.Value.IsAllocated) kvp.Value.Dispose();
            }
            lootPoolRegistry.Dispose();
        }

        ItemData[] itemDatas = Resources.LoadAll<ItemData>("ItemData");

        foreach (ItemData data in itemDatas)
        {
            if (!itemDataRegistry.ContainsKey(data.id))
            {
                itemDataRegistry[data.id] = data;
            }
            else
            {
                Debug.LogWarning($"Duplicate ItemData ID detected: {data.id}. Skipping registration of {data.name}.");
            }
        }

        LootPool[] lootPools = Resources.LoadAll<LootPool>("LootPool");
        lootPoolRegistry = new NativeHashMap<int, LootPoolState>(lootPools.Length, Allocator.Persistent);
        foreach (LootPool lootPool in lootPools)
        {
            if (!lootPoolRegistry.ContainsKey(lootPool.id))
            {
                LootPoolState state = new LootPoolState(lootPool.randomRolls, Allocator.Persistent);

                foreach (LootEntrySO entrySO in lootPool.GuaranteedDrops)
                {
                    if (entrySO == null)
                    {
                        Debug.LogWarning($"[LootPool] 掉落池 '{lootPool.name}' 的 GuaranteedDrops 中存在空元素 (None)，已跳过。");
                        continue;
                    }
                    if (entrySO.itemData == null)
                    {
                        Debug.LogWarning($"[LootPool] 掉落池 '{lootPool.name}' 中的条目 '{entrySO.name}' 缺少 ItemData 配置，已跳过。");
                        continue;
                    }

                    LootEntry entry = new LootEntry(entrySO.itemData.id, entrySO.weight, entrySO.lootWeightPairs);
                    state.guaranteedDrops.Add(entry);
                }

                foreach (LootEntrySO entrySO in lootPool.RandomDrops)
                {
                    if (entrySO == null)
                    {
                        Debug.LogWarning($"[LootPool] 掉落池 '{lootPool.name}' 的 RandomDrops 中存在空元素 (None)，已跳过。");
                        continue;
                    }
                    if (entrySO.itemData == null)
                    {
                        Debug.LogWarning($"[LootPool] 掉落池 '{lootPool.name}' 中的条目 '{entrySO.name}' 缺少 ItemData 配置，已跳过。");
                        continue;
                    }

                    LootEntry entry = new LootEntry(entrySO.itemData.id, entrySO.weight, entrySO.lootWeightPairs);
                    state.randomDrops.Add(entry);
                }

                lootPoolRegistry[lootPool.id] = state;
            }
            else
            {
                Debug.LogWarning($"Duplicate ItemData ID detected: {lootPool.id}. Skipping registration of {lootPool.name}.");
            }
        }

        nextAvailableId = 1;

        Dispose();

        ItemDB.EquipDB = new NativeHashMap<int, EquipComponent>(1024, Allocator.Persistent);
        ItemDB.ThrowDB = new NativeHashMap<int, ThrowComponent>(1024, Allocator.Persistent);
        ItemDB.ConsumeDB = new NativeHashMap<int, ConsumeComponent>(1024, Allocator.Persistent);
        ItemDB.CoatDB = new NativeHashMap<int, CoatComponent>(1024, Allocator.Persistent);
        ItemDB.CoreDB = new NativeHashMap<int, CoreComponent>(1024, Allocator.Persistent);
        ItemDB.AffixDB = new NativeHashMap<int, FixedList32Bytes<AffixModifier>>(1024, Allocator.Persistent);
        ItemDB.ArrowDB = new NativeHashMap<int, ArrowComponent>(128, Allocator.Persistent);
    }

    public static void Dispose()
    {
        if (ItemDB.EquipDB.IsCreated) ItemDB.EquipDB.Dispose();
        if (ItemDB.ThrowDB.IsCreated) ItemDB.ThrowDB.Dispose();
        if (ItemDB.ConsumeDB.IsCreated) ItemDB.ConsumeDB.Dispose();
        if (ItemDB.CoatDB.IsCreated) ItemDB.CoatDB.Dispose();
        if (ItemDB.CoreDB.IsCreated) ItemDB.CoreDB.Dispose();
        if (ItemDB.AffixDB.IsCreated) ItemDB.AffixDB.Dispose();
        if (ItemDB.ArrowDB.IsCreated) ItemDB.ArrowDB.Dispose();
    }

    public static List<ItemSeed> CollectItemSeeds()
    {
        List<ItemSeed> seeds = new List<ItemSeed>();

        foreach (var kvp in itemRegistry)
        {
            int itemID = kvp.Key;
            ItemInstance instance = kvp.Value;
            if (instance != null && instance.data != null)
            {
                List<int> affixIDs = instance.activeAffixIDs;
                ItemSeed seed = new ItemSeed(itemID, kvp.Value.data.id, affixIDs);
                seeds.Add(seed);
            }
        }

        return seeds;
    }

    public static int RegisterItem(ItemInstance item)
    {
        int uuid = nextAvailableId++;
        itemRegistry[uuid] = item;
        return uuid;
    }

    public static void RegisterItemWithID(ItemInstance item, int uuid)
    {
        Debug.Log($"<color=white>[物品注册]</color> 尝试注册 UUID:{uuid} (Template:{item.data.itemDataNameKey})");
        if (!itemRegistry.ContainsKey(uuid))
        {
            itemRegistry[uuid] = item;
            if (uuid >= nextAvailableId) nextAvailableId = uuid + 1;
        }
        else
        {
            Debug.LogWarning($"<color=yellow>[注册冲突]</color> UUID:{uuid} 已经存在！");
        }
    }

    public static bool TryGetItem(int uuid, out ItemInstance itemInstance)
    {
        if (uuid == 0)
        {
            itemInstance = null;
            return false;
        }
        return itemRegistry.TryGetValue(uuid, out itemInstance);
    }

    public static bool TryGetItemData(int uuid, out ItemData itemData)
    {
        if (uuid <= 0)
        {
            itemData = null;
            return false;
        }
        return itemDataRegistry.TryGetValue(uuid, out itemData);
    }

    public static bool TryGetLootPoolState(int uuid, out LootPoolState lootPoolState)
    {
        if (uuid <= 0)
        {
            lootPoolState = default;
            return false;
        }
        return lootPoolRegistry.TryGetValue(uuid, out lootPoolState);
    }

    public static ItemInstance GetItem(int uuid)
    {
        TryGetItem(uuid, out ItemInstance item);
        return item;
    }

    public static void ApplyAffixes(int itemID, FixedList32Bytes<int> affixIDs)
    {
        if (itemRegistry.TryGetValue(itemID, out ItemInstance item))
        {
            item.activeAffixIDs.Clear();
            for (int i = 0; i < affixIDs.Length; i++)
            {
                item.activeAffixIDs.Add(affixIDs[i]);
            }
        }

        FixedList32Bytes<AffixModifier> bakedModifiers = new FixedList32Bytes<AffixModifier>();

        for (int i = 0; i < affixIDs.Length; i++)
        {
            int affixID = affixIDs[i];

            if (AffixRegistry.affixInstanceMap.TryGetValue(affixID, out AffixInstance affixInst))
            {
                for (int j = 0; j < affixInst.modifiers.Length; j++)
                {
                    int modID = affixInst.modifiers[j];

                    if (AffixRegistry.affixModifierMap.TryGetValue(modID, out AffixModifier modifier))
                    {
                        if (bakedModifiers.Length < bakedModifiers.Capacity)
                        {
                            bakedModifiers.Add(modifier);
                        }
                    }
                }
            }
        }

        if (bakedModifiers.Length > 0)
        {
            if (ItemDB.AffixDB.ContainsKey(itemID))
            {
                ItemDB.AffixDB.Remove(itemID);
            }
            ItemDB.AffixDB.Add(itemID, bakedModifiers);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetEquip(in SharedItemDB db, int uuid, out EquipComponent component)
    {
        if (db.IsAllocated)
        {
            return db.EquipDB.TryGetValue(uuid, out component);
        }
        component = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetEquip(int uuid, out EquipComponent component)
    {
        return TryGetEquip(in ItemDB, uuid, out component);
    }

    public static bool TryGetThrow(in SharedItemDB db, int uuid, out ThrowComponent component)
    {
        if (db.IsAllocated)
        {
            return db.ThrowDB.TryGetValue(uuid, out component);
        }
        component = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetThrow(int uuid, out ThrowComponent component)
    {
        return TryGetThrow(in ItemDB, uuid, out component);
    }

    public static bool TryGetConsume(in SharedItemDB db, int uuid, out ConsumeComponent component)
    {
        if (db.IsAllocated)
        {
            return db.ConsumeDB.TryGetValue(uuid, out component);
        }
        component = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetConsume(int uuid, out ConsumeComponent component)
    {
        return TryGetConsume(in ItemDB, uuid, out component);
    }

    public static bool TryGetCoat(in SharedItemDB db, int uuid, out CoatComponent component)
    {
        if (db.IsAllocated)
        {
            return db.CoatDB.TryGetValue(uuid, out component);
        }

        component = default;
        return false;
    }

    public static bool TryGetCore(in SharedItemDB db, int uuid, out CoreComponent component)
    {
        if (db.IsAllocated)
        {
            return db.CoreDB.TryGetValue(uuid, out component);
        }

        component = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryGetArrow(in SharedItemDB db, int uuid, out ArrowComponent component)
    {
        if (db.IsAllocated) return db.ArrowDB.TryGetValue(uuid, out component);
        component = default;
        return false;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForPlayMode()
    {
        Dispose();
        itemRegistry.Clear();
        nextAvailableId = 1;
    }
}