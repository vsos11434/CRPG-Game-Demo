using System;
using System.Collections.Generic;
using System.Text;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[Serializable]
public class ItemInstance
{
    public ItemData data;

    public int instanceID;
    public int uuid => instanceID;

    public bool isEquipped = false;

    private static long _globalInstanceCounter = 0;
    public long acquireId { get; private set; }

    public List<int> activeAffixIDs = new List<int>();

    private string _cachedFullName;
    private bool _isDirty = true; private SupportedLanguage _lastCachedLanguage;

    public string GetFullName()
    {
        if (data == null) return "Unknown";

        if (_isDirty ||
string.IsNullOrEmpty(_cachedFullName) ||
_lastCachedLanguage != LocalizationManager.Instance.CurrentLanguage)
        {
            _cachedFullName = GenerateFullNameInternal();
            _lastCachedLanguage = LocalizationManager.Instance.CurrentLanguage;
            _isDirty = false;
        }

        return _cachedFullName;
    }

    private string GenerateFullNameInternal()
    {
        if (data == null) return "Unknown";

        if (LocalizationManager.Instance == null) return data.itemDataNameKey;

        string localizedBaseName = LocalizationManager.Instance.GetText(data.itemDataNameKey);

        if (activeAffixIDs == null || activeAffixIDs.Count == 0 || AffixRegistry.AffixPool == null)
        {
            return localizedBaseName;
        }

        StringBuilder affixBuilder = new StringBuilder();

        string affixSeparator = LocalizationManager.Instance.CurrentLanguage == SupportedLanguage.EN ? " " : "";
        bool isFirstAffix = true;

        foreach (int affixID in activeAffixIDs)
        {
            if (AffixRegistry.AffixPool.TryGetValue(affixID, out AffixDefinition affixDef))
            {
                if (!string.IsNullOrEmpty(affixDef.displayNameKey))
                {
                    if (!isFirstAffix)
                    {
                        affixBuilder.Append(affixSeparator);
                    }

                    string localizedAffix = LocalizationManager.Instance.GetText(affixDef.displayNameKey);
                    affixBuilder.Append(localizedAffix);
                    isFirstAffix = false;
                }
            }
        }

        string combinedAffixes = affixBuilder.ToString();

        if (string.IsNullOrEmpty(combinedAffixes))
        {
            return localizedBaseName;
        }

        return LocalizationManager.Instance.GetFormatText("ItemInstanceNameFormat", localizedBaseName, combinedAffixes);
    }

    public ItemInstance(ItemData itemData)
    {
        this.data = itemData;
        this.acquireId = ++_globalInstanceCounter;

        this.instanceID = RuntimeItemManager.RegisterItem(this);

        BakeToNativeDB();
    }

    public ItemInstance(ItemData itemData, int savedUUID)
    {
        this.data = itemData;
        this.acquireId = ++_globalInstanceCounter;

        this.instanceID = savedUUID;

        RuntimeItemManager.RegisterItemWithID(this, savedUUID);

        BakeToNativeDB();
    }

    private void BakeToNativeDB()
    {
        CoreComponent coreComp = new CoreComponent(data.weight, data.value, data.maxStack);
        RuntimeItemManager.ItemDB.CoreDB.Add(this.uuid, coreComp);

        var equipLogic = data.GetLogic<EquipLogic>();
        if (equipLogic != null)
        {
            EquipmentSlot equipmentSlotFlag = default;
            for (int i = 0; i < equipLogic.allowedSlots.Count; i++)
            {
                equipmentSlotFlag |= equipLogic.allowedSlots[i];
            }

            EquipComponent comp = new EquipComponent(
                equipLogic.weaponType,
                0,
                equipLogic.minRange,
                equipLogic.maxRange,
                new FixedList128Bytes<DiceRecipe>(),
                equipmentSlotFlag,
                equipLogic.armorClass);

            if (equipLogic.IsMeleeWeapon) comp.SupportedAttackSources |= DamageSourceFlags.Melee;
            if (equipLogic.IsRangedWeapon) comp.SupportedAttackSources |= DamageSourceFlags.RangedWeapon;

            foreach (var dice in equipLogic.baseDamages)
            {
                comp.EquipDice.Add(dice);
            }
            RuntimeItemManager.ItemDB.EquipDB.Add(this.uuid, comp);
        }

        var throwLogic = data.GetLogic<ThrowLogic>();
        if (throwLogic != null)
        {
            ThrowComponent comp = new ThrowComponent
            {
                ThrowMinRange = throwLogic.aoeMinRadius,
                ThrowAoeRadius = throwLogic.aoeRadius,
                ThrowAoePattern = throwLogic.aoePattern,
                ThrowDice = new FixedList128Bytes<DiceRecipe>()
            };
            foreach (var dice in throwLogic.baseDamages) comp.ThrowDice.Add(dice);
            RuntimeItemManager.ItemDB.ThrowDB.Add(this.uuid, comp);
        }

        var consumeLogic = data.GetLogic<ConsumeLogic>();
        if (consumeLogic != null)
        {
            ConsumeComponent comp = new ConsumeComponent
            {
                ConsumeEffectType = consumeLogic.effectType,
                ConsumeDice = new FixedList128Bytes<DiceRecipe>()
            };
            comp.ConsumeDice.Add(consumeLogic.effectDice);
            RuntimeItemManager.ItemDB.ConsumeDB.Add(this.uuid, comp);
        }

        var coatLogic = data.GetLogic<CoatLogic>();
        if (coatLogic != null)
        {
            CoatComponent comp = new CoatComponent
            {
                DurationTurns = coatLogic.durationTurns,
                UnitFactID = coatLogic.unitFactID,
            };
            RuntimeItemManager.ItemDB.CoatDB.Add(this.uuid, comp);
        }

        var arrowLogic = data.GetLogic<ArrowLogic>();
        if (arrowLogic != null)
        {
            if (ArrowEffectRegistry.GetArrowEffectPointer(arrowLogic.arrowType, out FunctionPointer<ArrowHitEffectDelegate> ptr))
            {
                ArrowComponent comp = new ArrowComponent(
                    arrowLogic.arrowType,
                    ptr);

                RuntimeItemManager.ItemDB.ArrowDB.Add(this.uuid, comp);
            }
            else
            {
                Debug.LogError($"Failed to get arrow effect pointer for arrow type {arrowLogic.arrowType}");
            }
        }
    }

    public void ApplyAffixes(List<int> affixIDsToApply)
    {
        this.activeAffixIDs.AddRange(affixIDsToApply);

        _isDirty = true;

        FixedList64Bytes<AffixModifier> combatModifiers = new FixedList64Bytes<AffixModifier>();

        foreach (int affixID in affixIDsToApply)
        {
            if (AffixRegistry.AffixPool.TryGetValue(affixID, out AffixDefinition affixDef))
            {
                foreach (var modDef in affixDef.modifiers)
                {
                    if (AffixRegistry.affixModifierMap.TryGetValue(modDef.modifierID, out AffixModifier bakedMod))
                    {
                        combatModifiers.Add(bakedMod);
                    }
                }
            }
        }

        if (combatModifiers.Length > 0)
        {
            RuntimeItemManager.ItemDB.AffixDB.Add(this.uuid, combatModifiers);
        }
    }

    public string ItemName => data != null ? data.itemDataNameKey : "Unknown";
    public Sprite Icon => data != null ? data.icon : null;
    public bool IsStackable => data != null && data.maxStack > 1;
    public int MaxStack => data != null ? data.maxStack : 1;

    public DamageSourceFlags GetSupportedAttackSources()
    {
        DamageSourceFlags flags = DamageSourceFlags.None;

        if (RuntimeItemManager.TryGetEquip(this.uuid, out var equip))
            flags |= equip.SupportedAttackSources;

        if (RuntimeItemManager.TryGetThrow(this.uuid, out _))
            flags |= DamageSourceFlags.Thrown;

        return flags;
    }

    public bool IsMelee()
    {
        return CombatItemProcessor.IsMeleeWeapon(this.uuid, in RuntimeItemManager.ItemDB);
    }

    private EquipLogic _cachedEquipLogic;

    public EquipLogic EquipmentLogic
    {
        get
        {
            if (_cachedEquipLogic == null && data != null)
                _cachedEquipLogic = data.GetLogic<EquipLogic>();
            return _cachedEquipLogic;
        }
    }

    private ThrowLogic _cachedThrowLogic;

    public ThrowLogic ThrowingLogic
    {
        get
        {
            if (_cachedThrowLogic == null && data != null)
                _cachedThrowLogic = data.GetLogic<ThrowLogic>();
            return _cachedThrowLogic;
        }
    }

    public bool IsSameAs(ItemInstance other)
    {
        if (other == null) return false;
        if (this.data != other.data) return false;
        return true;
    }

    public ItemInstance Clone()
    {
        ItemInstance clone = new ItemInstance(this.data);
        clone.isEquipped = false;
        return clone;
    }
}