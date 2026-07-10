using System;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;

public struct SpellData
{
    public int SpellID;

    public FixedList32Bytes<CostPair> ResourceCosts;

    public int CastMinRange;

    public int CastMaxRange;
    public int BaseCooldown;

    [MarshalAs(UnmanagedType.U1)]
    public bool NeedsLineOfSight;

    public RangePattern CastPattern;

    public int EffectMinRange;

    public int EffectMaxRange;
    public RangePattern EffectPattern;

    public FixedList64Bytes<SpellEffectData> Effects;

    public FunctionPointer<SpellExecuteDelegate> ExecuteFunction;

    public SpellData(
        int spellID,
        int castMinRange,
        int castMaxRange,
        int baseCooldown,
        bool needsLineOfSight,
        RangePattern castPattern,
        int effectMinRange,
        int effectMaxRange,
        RangePattern effectPattern)
    {
        this.SpellID = spellID;
        this.CastMinRange = castMinRange;
        this.CastMaxRange = castMaxRange;
        this.BaseCooldown = baseCooldown;
        this.NeedsLineOfSight = needsLineOfSight;
        this.CastPattern = castPattern;

        this.EffectMinRange = effectMinRange;
        this.EffectMaxRange = effectMaxRange;
        this.EffectPattern = effectPattern;

        this.ResourceCosts = new FixedList32Bytes<CostPair>();
        this.Effects = new FixedList64Bytes<SpellEffectData>();

        this.ExecuteFunction = default;
    }
}

[Flags]
public enum SpellEffectType : byte
{
    None = 0,
    Damage = 1 << 0,
    Condition = 1 << 1,
    Surface = 2 << 2,

    Movement = 1 << 3, Summon = 1 << 4, Utility = 1 << 5, Restoration = 1 << 6
}

[Serializable]
[StructLayout(LayoutKind.Explicit)]
public struct SpellEffectData
{
    [FieldOffset(0)]
    public SpellEffectType EffectType;

    [FieldOffset(1)]
    public FixedList32Bytes<DiceRecipe> DamageDiceRecipes;

    [FieldOffset(1)]
    public int ConditionID;

    [FieldOffset(5)]
    public int ConditionDuration;

    [FieldOffset(1)]
    public SurfaceType TargetSurfaceFlag;

    [FieldOffset(2)] public SurfaceType NewSurface;

    public bool IsHostile => (EffectType & (SpellEffectType.Damage | SpellEffectType.Condition | SpellEffectType.Surface)) != 0;
}

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate void SpellExecuteDelegate(
    ref BattleState battleState,
    in SpellData spellData,
    in ActionPayload payload,
    in GlobalData globalData,
    ref FixedList32Bytes<float> chances
);

public enum SpellLogicType : byte
{
    None = 0,
    Generic = 1, LightningStrike = 2
}