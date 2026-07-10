using System;
using System.Collections.Generic;
using UnityEngine;

public enum ItemRarity : byte
{
    Common, Uncommon, Rare, Epic, Legendary
}

public enum EffectType
{
    None, Heal, Damage,
}

[Flags]
public enum EquipmentSlot : byte
{
    None = 0, Head = 1 << 0, Body = 1 << 1, MainHand = 1 << 2, OffHand = 1 << 3, Feet = 1 << 4, Ring1 = 1 << 5, Ring2 = 1 << 6
}

public enum WeaponType
{
    None, Unarmed, Sword, Spear, Axe, Bow, Staff, Shield, Mace,
}

public enum SpecialArrowType : byte
{
    None = 0,
    RoaringThunder = 1, Darkness = 2, MultiTarget = 3, Fire = 4, Acid = 5, Lightning = 6, Cold = 7, Transposition = 8, ArcaneInterference = 9, AntiHealing = 10,
}

[Serializable]
public abstract class ItemActionLogic
{
    public abstract string GetDescription();
}

[Serializable]
public class ConsumeLogic : ItemActionLogic
{
    public DiceRecipe effectDice;

    [Header("效果数值类型")]
    public EffectType effectType = EffectType.Heal;

    [Header("状态附加")]
    public int unitFactID;

    public int unitFactDuration = 3;

    public override string GetDescription()
    {
        return "";
    }
}

[Serializable]
public class ThrowLogic : ItemActionLogic
{
    [Header("表现效果")]
    [Tooltip("命中目标/地面时生成的特效预制体。填 null 则不播放特殊效果。")]
    public GameObject impactVfxPrefab;

    [Header("伤害配置")]
    public List<DiceRecipe> baseDamages = new List<DiceRecipe>();

    [Header("范围设定")]
    public int aoeRadius = 0; public RangePattern aoePattern = RangePattern.Diamond;

    public EffectType effectType = EffectType.Damage;
    public int aoeMinRadius = 0;

    public override string GetDescription()
    {
        return "";
    }
}

[Serializable]
public class EquipLogic : ItemActionLogic
{
    [Header("允许穿戴的槽位 (可多选)")]
    public List<EquipmentSlot> allowedSlots = new List<EquipmentSlot> { EquipmentSlot.None };

    [Header("视觉与表现")]
    [Tooltip("在纸娃娃系统中的切片类别名，例如 'Sword_Iron'")]
    public string spriteCategory;

    [Tooltip("绑定的动画与层级规则档案 (如果不是武器，可留空)")]
    public WeaponAnimProfile animProfile;

    [Header("战斗属性")]
    public WeaponType weaponType = WeaponType.None;

    public int armorClass = 0;

    [Range(1, 10)]
    public int maxRange = 0;

    [Range(0, 10)]
    public int minRange = 0;

    [Header("伤害配置")]
    public List<DiceRecipe> baseDamages = new List<DiceRecipe>();

    public bool IsMeleeWeapon => weaponType == WeaponType.Sword ||
        weaponType == WeaponType.Spear ||
        weaponType == WeaponType.Axe ||
        weaponType == WeaponType.Unarmed ||
        weaponType == WeaponType.Staff ||
        weaponType == WeaponType.Shield;

    public bool IsRangedWeapon => weaponType == WeaponType.Bow;

    public override string GetDescription()
    {
        return "";
    }
}

[Serializable]
public class CoatLogic : ItemActionLogic
{
    [Tooltip("对应的附魔状态ID，例如 'Cond_PoisonWeapon'")]
    public UnitFactID unitFactID;

    [Tooltip("涂抹后持续的回合数")]
    public int durationTurns = 3;

    public override string GetDescription()
    {
        return "";
    }
}

[Serializable]
public class ArrowLogic : ItemActionLogic
{
    [Header("魔法箭矢类型")]
    public SpecialArrowType arrowType = SpecialArrowType.None;

    public override string GetDescription()
    {
        return $"发射后触发特定的魔法效果：{arrowType}";
    }
}

[CreateAssetMenu(menuName = "Game/Inventory/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("基本信息")]
    public int id; public string itemDataNameKey;

    public Sprite icon;

    [Header("物理与经济属性")]
    public float weight; public int value; public int maxStack = 99;

    [Header("行为逻辑")]
    [SerializeReference]
    public List<ItemActionLogic> actionLogics = new List<ItemActionLogic>();

    public T GetLogic<T>() where T : ItemActionLogic
    {
        foreach (var logic in actionLogics)
        {
            if (logic is T target)
            {
                return target;
            }
        }
        return null;
    }

    [ContextMenu("Force Add Consume Logic")]
    public void ForceAddConsume()
    {
        if (actionLogics == null) actionLogics = new List<ItemActionLogic>();

        var logic = new ConsumeLogic();
        logic.effectType = EffectType.Heal;

        actionLogics.Add(logic);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("✅ 已强行添加 [ConsumeLogic]");
    }

    [ContextMenu("Force Add Throw Logic")]
    public void ForceAddThrow()
    {
        if (actionLogics == null) actionLogics = new List<ItemActionLogic>();

        var logic = new ThrowLogic();
        logic.aoeRadius = 0; logic.effectType = EffectType.Damage;

        actionLogics.Add(logic);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("✅ 已强行添加 [ThrowLogic]");
    }

    [ContextMenu("Force Add Equip Logic")]
    public void ForceAddEquip()
    {
        if (actionLogics == null) actionLogics = new List<ItemActionLogic>();

        if (actionLogics.Exists(x => x is EquipLogic)) return;

        var logic = new EquipLogic();
        actionLogics.Add(logic);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("✅ 已强行添加 [EquipLogic]");
    }

    [ContextMenu("Force Add Coat Logic")]
    public void ForceAddCoat()
    {
        if (actionLogics == null) actionLogics = new List<ItemActionLogic>();

        if (actionLogics.Exists(x => x is CoatLogic)) return;

        var logic = new CoatLogic();
        actionLogics.Add(logic);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("✅ 已强行添加 [CoatLogic]");
    }
}