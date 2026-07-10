using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct LootWeightPair
{
    public ItemRarity Rarity;
    public byte Amount;
    public byte Weight;
}

[CreateAssetMenu(fileName = "NewLootPool", menuName = "Game/Inventory/Loot Pool")]
public class LootPool : ScriptableObject
{
    public int id = 0;

    [Header("抽奖规则")]
    [Tooltip("从随机池中抽取几次？(例如：Boss可能抽3次，普通怪抽1次)")]
    public int randomRolls = 1;

    [Header("随机池")]
    public List<LootEntrySO> GuaranteedDrops = new List<LootEntrySO>();

    public List<LootEntrySO> RandomDrops = new List<LootEntrySO>();
}

public struct LootPoolState : IDisposable
{
    public int randomRolls;
    public NativeList<LootEntry> guaranteedDrops;
    public NativeList<LootEntry> randomDrops;

    public bool IsAllocated => guaranteedDrops.IsCreated || randomDrops.IsCreated;

    public void Initialize(int rolls, Allocator allocator = Allocator.Persistent)
    {
        if (guaranteedDrops.IsCreated) { guaranteedDrops.Dispose(); }
        if (randomDrops.IsCreated) { randomDrops.Dispose(); }

        randomRolls = rolls;
        guaranteedDrops = new NativeList<LootEntry>(allocator);
        randomDrops = new NativeList<LootEntry>(allocator);
    }

    public LootPoolState(int rolls, Allocator allocator = Allocator.Persistent) : this()
    {
        Initialize(rolls, allocator);
    }

    public void Dispose()
    {
        if (guaranteedDrops.IsCreated)
            guaranteedDrops.Dispose();
        if (randomDrops.IsCreated)
            randomDrops.Dispose();
    }

    public bool isCreated => guaranteedDrops.IsCreated && randomDrops.IsCreated && randomRolls > 0;
}

[Serializable]
public struct LootEntry
{
    public int itemDataID;
    public byte weight;

    public FixedList64Bytes<LootWeightPair> lootWeightPairs;

    public LootEntry(int itemDataID, byte weight, List<LootWeightPair> pairs)
    {
        this.itemDataID = itemDataID;
        this.weight = weight;
        lootWeightPairs = new FixedList64Bytes<LootWeightPair>();
        foreach (var pair in pairs)
        {
            lootWeightPairs.Add(pair);
        }
    }

    public bool isEmpty => lootWeightPairs.IsEmpty || weight <= 0 || itemDataID <= 0;

    public int totalWeight
    {
        get
        {
            int total = 0;
            foreach (var pair in lootWeightPairs)
            {
                total += pair.Weight;
            }
            return total;
        }
    }
}