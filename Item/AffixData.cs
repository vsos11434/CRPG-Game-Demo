using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public enum AffixGroup : ushort
{
    None = 0,
    MaxHP = 1,
    MaxMovePoints = 2,
    ArmorClass = 3,
    Strength = 4,
    Dexterity = 5,
    Constitution = 6,
    Spirit = 7,
    Charisma = 8,
    MaxJumpRange = 9,
    MaxThrowRange = 10,
    MaxActionPoints = 11,
    MaxBonusActionPoints = 12,
    RetaliationsPerRound = 13,
    Weight = 14,
    Value = 15
}

[Flags]
public enum AffixTag : ushort
{
    None = 0,
}

[Flags]
public enum AffixRequirement : ushort
{
    None = 0,
    RequireHead = 1 << 0, RequireBody = 1 << 1, RequireFeet = 1 << 2, RequireSword = 1 << 3, RequireBow = 1 << 4, RequireStaff = 1 << 5, RequireAxe = 1 << 6, RequireMace = 1 << 7, RequireSpear = 1 << 8, RequireShield = 1 << 9, RequireRing = 1 << 10, RequireConsum = 1 << 11, RequireThrow = 1 << 12,

    RequireMainHand = RequireAxe | RequireMace | RequireSpear | RequireSword | RequireStaff | RequireBow,

    RequireOffHand = RequireShield,

    RequireMelee = RequireMainHand & ~RequireBow,

    RequireRanged = RequireBow | RequireThrow,

    RequireEquip = RequireMainHand | RequireOffHand | RequireHead | RequireBody | RequireFeet | RequireRing,
}

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct WeightPair
{
    public ItemRarity Rarity;
    public AffixRequirement AffixRequirement;
    public byte Weight;
}

[CreateAssetMenu(fileName = "NewAffixModifier", menuName = "Combat/Affix Modifier Definition")]
public class AffixModifierDefinition : ScriptableObject
{
    [Header("底层唯一标识")]
    public int modifierID;

    [Header("配置数据 (单一原则)")]
    public AffixModType AffixModType;

    public int grantUnitFactID;
    public StatSubscription statSubscription;
    public ReactionSubscription reactionSubscription;

    public virtual void OnDamageIntercept(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, DamageContext dmgContext)
    { }

    public virtual void OnRollIntercept(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, RollContext rollContext)
    { }

    public virtual void OnHealIntercept(ref BattleState state, int unitID, ref UnitFactInstance instance, HealContext healContext)
    { }

    public virtual void CheckReactions(ref BattleState context, int unitID, ref UnitFactInstance cond, IReactionPayload payload)
    { }

    public virtual StatQueryDelegate GetStatQueryDelegate() => null;

    public virtual CheckReactionsDelegate GetReactionsDelegate() => null;

    public virtual DamageInterceptDelegate GetDamageInterceptDelegate() => null;

    public virtual RollInterceptDelegate GetRollInterceptDelegate() => null;

    public virtual HealInterceptDelegate GetHealInterceptDelegate() => null;
}

[CreateAssetMenu(fileName = "NewAffix", menuName = "Combat/Affix Definition")]
public class AffixDefinition : ScriptableObject
{
    [Header("基本身份")]
    public int affixID;

    [Tooltip("多语言 Key")]
    public string displayNameKey;

    [Header("池化与抽取规则")]
    public List<WeightPair> weightConfigs;

    public AffixGroup affixGroup;

    [Header("目标限制 (挑剔性)")]
    public AffixRequirement requirementFlag;

    [Header("互斥与标签")]
    public AffixTag tagFlag;

    public AffixTag excludeTagFlag;

    [Header("包含的修饰器")]
    [Tooltip("当这件装备抽到此词缀时，会将以下所有的 Modifier 注入给装备")]
    public List<AffixModifierDefinition> modifiers;
}

public enum AffixModType : byte
{
    None = 0,
    GrantFact = 1,
    StatQuery = 2,
    Reaction = 3,
    DamageIntercept = 4,
    RollIntercept = 5,
    HealIntercept = 6
}

[StructLayout(LayoutKind.Explicit, Size = 24)]
public struct AffixModifier
{
    [FieldOffset(0)]
    public AffixModType Type;

    [FieldOffset(4)] public int grantUnitFactID;
    [FieldOffset(4)] public StatSubscription statSub;
    [FieldOffset(4)] public ReactionSubscription reactionSub;

    [FieldOffset(12)] public FunctionPointer<StatQueryDelegate> onStatQueryFunc;
    [FieldOffset(12)] public FunctionPointer<CheckReactionsDelegate> checkReactionsFunc;
    [FieldOffset(12)] public FunctionPointer<DamageInterceptDelegate> onDamageInterceptFunc;
    [FieldOffset(12)] public FunctionPointer<RollInterceptDelegate> onRollInterceptFunc;
    [FieldOffset(12)] public FunctionPointer<HealInterceptDelegate> onHealInterceptFunc;
}

public struct AffixInstance : IDisposable
{
    public int affixID;
    public FixedList32Bytes<int> modifiers;

    public NativeList<WeightPair> weightConfigs;
    public AffixGroup affixGroup;

    public AffixRequirement requirementFlag;

    public AffixTag tagFlag;
    public AffixTag excludeTagFlag;

    public void Initialize(AffixDefinition def, Allocator allocator = Allocator.Persistent)
    {
        affixID = def.affixID;
        affixGroup = def.affixGroup;
        requirementFlag = def.requirementFlag;
        tagFlag = def.tagFlag;
        excludeTagFlag = def.excludeTagFlag;

        modifiers = new FixedList32Bytes<int>();
        if (def.modifiers != null)
        {
            foreach (var mod in def.modifiers)
            {
                modifiers.Add(mod.modifierID);
            }
        }

        weightConfigs = new NativeList<WeightPair>(def.weightConfigs.Count, allocator);
        foreach (var weight in def.weightConfigs)
        {
            weightConfigs.Add(weight);
        }
    }

    public AffixInstance(AffixDefinition def, Allocator allocator = Allocator.Persistent) : this()
    {
        Initialize(def, allocator);
    }

    public void Dispose()
    {
        if (weightConfigs.IsCreated) weightConfigs.Dispose();
    }
}