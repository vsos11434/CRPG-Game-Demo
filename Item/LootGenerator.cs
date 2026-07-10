using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;

[BurstCompile]
public static class LootGenerator
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void RollAndApplyAffixes(int itemID, ItemRarity rarity, in SharedItemDB itemDB, in NativeHashMap<int, AffixInstance> affixInstanceMap)
    {
        GetAffixCountForRarity(rarity, out int minAffixCount, out int maxAffixCount);

        AffixRequirement itemBodyFlag = GetItemRequirementFlag(itemID, in itemDB);

        NativeHashMap<int, int> candidatePool = new NativeHashMap<int, int>(128, Allocator.Temp);

        try
        {
            int totalWeight = 0;

            foreach (var affix in affixInstanceMap)
            {
                if (affix.Value.requirementFlag != AffixRequirement.None && (affix.Value.requirementFlag & itemBodyFlag) == 0)
                    continue;

                int weight = GetTotalAffixWeight(affix.Value, rarity, affix.Value.requirementFlag);

                if (weight > 0)
                {
                    candidatePool.Add(affix.Value.affixID, weight);
                    totalWeight += weight;
                }
            }

            FixedList32Bytes<int> rolledAffixIDs = new FixedList32Bytes<int>();
            AffixTag accumulatedTags = AffixTag.None; FixedList32Bytes<AffixGroup> usedGroups = new FixedList32Bytes<AffixGroup>();
            for (int i = 0; i < maxAffixCount; i++)
            {
                PrunePool(ref candidatePool, accumulatedTags, in usedGroups, in affixInstanceMap);

                if (candidatePool.Count == 0) break;
                int rolledAffixID = SpinRoulette(in candidatePool, totalWeight);

                rolledAffixIDs.Add(rolledAffixID);

                if (affixInstanceMap.TryGetValue(rolledAffixID, out AffixInstance rolledAffix))
                {
                    accumulatedTags |= rolledAffix.tagFlag;
                    if (rolledAffix.affixGroup != AffixGroup.None)
                    {
                        usedGroups.Add(rolledAffix.affixGroup);
                    }
                }

                candidatePool.Remove(rolledAffixID);
            }

            if (rolledAffixIDs.Length > 0)
            {
                RuntimeItemManager.ApplyAffixes(itemID, rolledAffixIDs);
            }
        }
        finally
        {
            if (candidatePool.IsCreated)
            {
                candidatePool.Dispose();
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void GetAffixCountForRarity(ItemRarity rarity, out int minCount, out int maxCount)
    {
        switch (rarity)
        {
            case ItemRarity.Common:
                minCount = 0;
                maxCount = 1;
                break;

            case ItemRarity.Uncommon:
                minCount = 1;
                maxCount = 2;
                break;

            case ItemRarity.Rare:
                minCount = 2;
                maxCount = 3;
                break;

            case ItemRarity.Epic:
                minCount = 3;
                maxCount = 4;
                break;

            case ItemRarity.Legendary:
                minCount = 4;
                maxCount = 5;
                break;

            default:
                minCount = 0;
                maxCount = 0;
                break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void PrunePool(ref NativeHashMap<int, int> pool, AffixTag currentTags, in FixedList32Bytes<AffixGroup> usedGroups, in NativeHashMap<int, AffixInstance> affixInstanceMap)
    {
        using var keys = pool.GetKeyArray(Allocator.Temp);

        NativeList<int> keysToRemove = new NativeList<int>(keys.Length, Allocator.Temp);

        for (int i = 0; i < keys.Length; i++)
        {
            int affixID = keys[i];
            if (affixInstanceMap.TryGetValue(affixID, out AffixInstance affixInst))
            {
                bool shouldRemove = false;

                if (affixInst.affixGroup != AffixGroup.None)
                {
                    for (int j = 0; j < usedGroups.Length; j++)
                    {
                        if (usedGroups[j] == affixInst.affixGroup)
                        {
                            shouldRemove = true; break;
                        }
                    }
                }

                if (!shouldRemove && affixInst.excludeTagFlag != AffixTag.None && (affixInst.excludeTagFlag & currentTags) != 0)
                {
                    shouldRemove = true;
                }

                if (shouldRemove) keysToRemove.Add(affixID);
            }
        }

        for (int i = 0; i < keysToRemove.Length; i++)
        {
            pool.Remove(keysToRemove[i]);
        }

        keysToRemove.Dispose();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int SpinRoulette(in NativeHashMap<int, int> pool, int totalWeight)
    {
        if (totalWeight <= 0) return -1;

        int roll = Dice.Roll(1, totalWeight);
        int cursor = 0;

        foreach (var affix in pool)
        {
            cursor += affix.Value;
            if (roll < cursor) return affix.Key;
        }
        return -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetTotalAffixWeight(AffixInstance affix, ItemRarity rarity, AffixRequirement affixRequirement)
    {
        if (!affix.weightConfigs.IsCreated) return 0;

        int totalWeight = 0;

        NativeList<AffixRequirement> activeFlags = new NativeList<AffixRequirement>(Allocator.Temp);

        try
        {
            BitMath.GetActiveFlags(affixRequirement, ref activeFlags);
            foreach (AffixRequirement flag in activeFlags)
            {
                totalWeight += GetAffixWeight(affix, rarity, flag);
            }
        }
        finally
        {
            if (activeFlags.IsCreated)
            {
                activeFlags.Dispose();
            }
        }

        return totalWeight;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetAffixWeight(AffixInstance affix, ItemRarity rarity, AffixRequirement affixRequirement)
    {
        foreach (var config in affix.weightConfigs)
        {
            if (config.Rarity == rarity && config.AffixRequirement == affixRequirement) return config.Weight;
        }

        return 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static AffixRequirement GetItemRequirementFlag(int itemID, in SharedItemDB itemDB)
    {
        AffixRequirement flag = AffixRequirement.None;

        if (RuntimeItemManager.TryGetEquip(itemID, out EquipComponent equip))
        {
            switch (equip.WeaponType)
            {
                case WeaponType.Sword: flag |= AffixRequirement.RequireSword; break;
                case WeaponType.Bow: flag |= AffixRequirement.RequireBow; break;
                case WeaponType.Staff: flag |= AffixRequirement.RequireStaff; break;
                case WeaponType.Axe: flag |= AffixRequirement.RequireAxe; break;
                case WeaponType.Spear: flag |= AffixRequirement.RequireSpear; break;
                case WeaponType.Shield: flag |= AffixRequirement.RequireShield; break;
                case WeaponType.Mace: flag |= AffixRequirement.RequireMace; break;
            }

            if (BitMath.HasFlag<EquipmentSlot>(equip.EquipmentSlotFlag, EquipmentSlot.Head))
            {
                flag |= AffixRequirement.RequireHead;
            }
            if (BitMath.HasFlag<EquipmentSlot>(equip.EquipmentSlotFlag, EquipmentSlot.Body))
            {
                flag |= AffixRequirement.RequireBody;
            }
            if (BitMath.HasFlag<EquipmentSlot>(equip.EquipmentSlotFlag, EquipmentSlot.Feet))
            {
                flag |= AffixRequirement.RequireFeet;
            }
            if (BitMath.HasFlag<EquipmentSlot>(equip.EquipmentSlotFlag, EquipmentSlot.Ring1) || BitMath.HasFlag<EquipmentSlot>(equip.EquipmentSlotFlag, EquipmentSlot.Ring2))
            {
                flag |= AffixRequirement.RequireRing;
            }
        }

        if (RuntimeItemManager.TryGetCoat(in itemDB, itemID, out CoatComponent coat))
        {
        }

        if (RuntimeItemManager.TryGetConsume(in itemDB, itemID, out ConsumeComponent consume))
        {
            flag |= AffixRequirement.RequireConsum;
        }

        if (RuntimeItemManager.TryGetThrow(in itemDB, itemID, out var throwComp))
        {
            flag |= AffixRequirement.RequireThrow;
        }

        return flag;
    }

    public static void RollLoot(in LootPoolState pool, ref FixedList32Bytes<int> droppedItemIDs, in SharedItemDB itemDB, in NativeHashMap<int, AffixInstance> affixInstanceMap)
    {
        droppedItemIDs.Clear();

        if (!pool.isCreated) return;

        foreach (LootEntry entry in pool.guaranteedDrops)
        {
            TryGenerateItem(entry, ref droppedItemIDs, in itemDB, in affixInstanceMap);
        }

        if (pool.randomDrops.Length > 0 && pool.randomRolls > 0)
        {
            int totalWeight = 0;
            foreach (LootEntry entry in pool.randomDrops) totalWeight += entry.weight;

            if (totalWeight > 0)
            {
                for (int i = 0; i < pool.randomRolls; i++)
                {
                    LootEntry rolledEntry = SpinLootRoulette(pool.randomDrops, totalWeight);
                    if (!rolledEntry.isEmpty)
                    {
                        TryGenerateItem(rolledEntry, ref droppedItemIDs, in itemDB, in affixInstanceMap);
                    }
                }
            }
        }

        return;
    }

    private static void TryGenerateItem(LootEntry entry, ref FixedList32Bytes<int> droppedItemIDs, in SharedItemDB itemDB, in NativeHashMap<int, AffixInstance> affixInstanceMap)
    {
        if (!RuntimeItemManager.TryGetItemData(entry.itemDataID, out ItemData itemData)) { return; }

        int roll = Dice.Roll(1, entry.totalWeight);

        int cursor = 0;

        foreach (LootWeightPair lootWeightPair in entry.lootWeightPairs)
        {
            cursor += lootWeightPair.Weight;
            if (roll < cursor)
            {
                ItemInstance newItem = new ItemInstance(itemData);
                RollAndApplyAffixes(newItem.instanceID, lootWeightPair.Rarity, in itemDB, in affixInstanceMap);
                for (int i = 0; i < lootWeightPair.Amount; i++)
                {
                    droppedItemIDs.Add(newItem.instanceID);
                }
                break;
            }
        }
    }

    private static LootEntry SpinLootRoulette(NativeList<LootEntry> pool, int totalWeight)
    {
        int roll = Dice.Roll(1, totalWeight);
        int cursor = 0;

        foreach (LootEntry entry in pool)
        {
            cursor += entry.weight;
            if (roll < cursor) return entry;
        }
        return default;
    }
}