using System.Collections.Generic;
using UnityEngine;

public static class EquipmentSlotIndex
{
    public const int HEAD = 0;
    public const int BODY = 1;
    public const int FEET = 2;
    public const int MAIN_HAND = 3;
    public const int OFF_HAND = 4;
    public const int RING_1 = 5;
    public const int RING_2 = 6;

    public const int EQUIPMENT_SLOT_COUNT = 7;
}

public static class CombatItemProcessor
{
    public static DamageSourceFlags GetSupportedAttackSources(int itemUUID)
    {
        if (itemUUID == 0) return DamageSourceFlags.None;

        ItemInstance item = RuntimeItemManager.GetItem(itemUUID);
        if (item == null || item.data == null) return DamageSourceFlags.None;

        DamageSourceFlags flags = DamageSourceFlags.None;

        if (item.EquipmentLogic != null)
        {
            if (item.EquipmentLogic.IsMeleeWeapon) flags |= DamageSourceFlags.Melee;
            if (item.EquipmentLogic.IsRangedWeapon) flags |= DamageSourceFlags.RangedWeapon;
        }

        if (item.ThrowingLogic != null)
        {
            flags |= DamageSourceFlags.Thrown;
        }

        return flags;
    }

    public static int CalculateFinalThrowRange(int basePipelineRange, int weightClass)
    {
        int weightCorrection = 0;
        switch (weightClass)
        {
            case 1: weightCorrection = 2; break;
            case 2: weightCorrection = 0; break;
            case 3: weightCorrection = -2; break;
            case 4: weightCorrection = -4; break;
            default: weightCorrection = 0; break;
        }

        return Mathf.Max(0, basePipelineRange + weightCorrection);
    }

    public static bool IsMelee(int itemUUID)
    {
        return IsMeleeWeapon(itemUUID, in RuntimeItemManager.ItemDB);
    }

    public static bool IsMeleeWeapon(int itemUUID, in SharedItemDB itemDB)
    {
        if (!RuntimeItemManager.TryGetEquip(in itemDB, itemUUID, out EquipComponent comp)) { return false; }
        return (comp.SupportedAttackSources & DamageSourceFlags.Melee) != 0;
    }

    public static bool IsRangedWeapon(int itemUUID, in SharedItemDB itemDB)
    {
        if (!RuntimeItemManager.TryGetEquip(in itemDB, itemUUID, out EquipComponent comp)) { return false; }
        return comp.IsRanged;
    }

    public static void GetWeaponRange(int itemUUID, out int minRange, out int maxRange)
    {
        minRange = 1; maxRange = 1;
        ItemInstance item = null;

        if (!RuntimeItemManager.TryGetItem(itemUUID, out item))
        {
            return;
        }

        if (item != null && item.EquipmentLogic != null && item.EquipmentLogic.weaponType != WeaponType.None)
        {
            minRange = item.EquipmentLogic.minRange;
            maxRange = item.EquipmentLogic.maxRange;
        }
    }

    public static int GetItemWeightClass(int itemUUID)
    {
        return GetItemWeightClass(itemUUID, in RuntimeItemManager.ItemDB);
    }

    public static int GetItemWeightClass(int itemUUID, in SharedItemDB itemDB)
    {
        if (!RuntimeItemManager.TryGetCore(in itemDB, itemUUID, out CoreComponent component)) { return 0; }
        return component.WeightClass;
    }

    public static List<DiceRecipe> GetDamageConfig(int itemUUID, DamageSourceFlags sourceFlags)
    {
        if (itemUUID == 0) return GetDefaultUnarmedDamage();

        ItemInstance item = RuntimeItemManager.GetItem(itemUUID);
        if (item == null) return GetDefaultUnarmedDamage();

        const DamageSourceFlags weaponMask = DamageSourceFlags.Melee | DamageSourceFlags.RangedWeapon;

        if ((sourceFlags & weaponMask) != 0)
        {
            if (item.EquipmentLogic != null && item.EquipmentLogic.weaponType != WeaponType.None)
                return item.EquipmentLogic.baseDamages;

            return GetDefaultUnarmedDamage();
        }

        if ((sourceFlags & DamageSourceFlags.Thrown) != 0)
        {
            if (item.ThrowingLogic != null && item.ThrowingLogic.baseDamages != null && item.ThrowingLogic.baseDamages.Count > 0)
                return item.ThrowingLogic.baseDamages;

            return new List<DiceRecipe> { new DiceRecipe(DamageType.Physical, 1, 1) };
        }

        return new List<DiceRecipe>();
    }

    public static void InitializeEquipmentSlots(ref UnitState state)
    {
        while (state.equipmentUUIDs.Length < EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT)
        {
            state.equipmentUUIDs.Add(0);
        }
    }

    private static List<DiceRecipe> GetDefaultUnarmedDamage()
    {
        return new List<DiceRecipe> { new DiceRecipe(DamageType.Physical, 1, 1) };
    }

    public static void EquipItem(ref BattleState context, int battleID, int slotIndex, int newUUID)
    {
        ref UnitState state = ref context.GetUnitState(battleID);
        if (state.IsEmpty) return;

        InitializeEquipmentSlots(ref state);

        int oldUUID = state.equipmentUUIDs[slotIndex];
        if (oldUUID == newUUID) return;
        state.equipmentUUIDs[slotIndex] = newUUID;

        AffixProcessor.RebuildEquipmentState(ref context, battleID, in RuntimeItemManager.ItemDB, in UnitFactRegistry.GlobalFactDataMap);

        context.globalStatDirtyMask = int.MaxValue;

        if (!context.isSimulation)
        {
            if (oldUUID != 0)
            {
                ItemInstance oldItem = RuntimeItemManager.GetItem(oldUUID);
                if (oldItem != null) oldItem.isEquipped = false;
            }
            if (newUUID != 0)
            {
                ItemInstance newItem = RuntimeItemManager.GetItem(newUUID);
                if (newItem != null) newItem.isEquipped = true;
            }

            if (TurnManager.Instance != null)
            {
                Unit owner = TurnManager.Instance.GetAvatarByBattleID(battleID);
                if (owner != null)
                {
                    CombatEvent.TriggerUnitEquipmentChanged(new EquipmentChangeContext
                    {
                        Owner = owner,
                        SlotIndex = slotIndex,
                        OldEqUUID = oldUUID,
                        NewEqUUID = newUUID
                    });
                }
            }

            EventManager.TriggerUnitEquipmentChanged(battleID);
        }
    }

    public static void UnequipItem(ref BattleState context, int battleID, int slotIndex)
    {
        EquipItem(ref context, battleID, slotIndex, 0);
    }

    public static int GetEquipmentID(ref UnitState state, int slotIndex)
    {
        if (state.IsEmpty || state.equipmentUUIDs.Length <= slotIndex)
        {
            return 0;
        }

        return state.equipmentUUIDs[slotIndex];
    }
}