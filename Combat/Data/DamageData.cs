using System;
using Unity.Collections;
using static DamageContext;

[Flags]
public enum DamageType : byte
{
    None = 0,
    Physical = 1 << 0, Lightning = 1 << 1, Fire = 1 << 2, Poison = 1 << 3, Acid = 1 << 4, Cold = 1 << 5, TrueDamage = 1 << 6,
    All = Physical | Lightning | Fire | Poison | Acid | Cold | TrueDamage
}

public enum DamageOutcome
{
    DamageTaken,
    Evaded,
    Immune,
    ReducedToZero
}

[Flags]
public enum DamageSourceFlags
{
    None = 0,
    Melee = 1 << 0,
    RangedWeapon = 1 << 1,
    Thrown = 1 << 2,
    Spell = 1 << 3,
    Push = 1 << 4,
    Environment = 1 << 5,
    StatusEffect = 1 << 6,
    OpportunityAttack = 1 << 7,
    CounterAttack = 1 << 8,
    SneakAttack = 1 << 9,
    Consume = 1 << 10,
    All = ~0
}

public enum DamagePhase
{
    BaseRollAndAdvantage = 0,
    ExtraDamageDice = 1,
    TypeConversion = 2,
    Addition = 3,
    Multiplier = 4,
    ResistanceAndVulnerability = 5,
    PreliminaryResult = 6
}

public static class DamageTypeUtility
{
    public const int ValidTypeCount = 7;

    public static readonly DamageType[] AllValidTypes = new DamageType[]
    {
        DamageType.Physical,
        DamageType.Lightning,
        DamageType.Fire,
        DamageType.Poison,
        DamageType.Acid,
        DamageType.Cold,
        DamageType.TrueDamage
    };

    public static int TypeToIndex(DamageType type)
    {
        switch (type)
        {
            case DamageType.Physical: return 0;
            case DamageType.Lightning: return 1;
            case DamageType.Fire: return 2;
            case DamageType.Poison: return 3;
            case DamageType.Acid: return 4;
            case DamageType.Cold: return 5;
            case DamageType.TrueDamage: return 6;
            default: return -1;
        }
    }

    public static DamageType MapSurfaceToDamageType(SurfaceType surface)
    {
        switch (surface)
        {
            case SurfaceType.Fire: return DamageType.Fire;
            case SurfaceType.Poison: return DamageType.Poison;
            case SurfaceType.Acid: return DamageType.Acid;
            case SurfaceType.Ice: return DamageType.Cold;
            case SurfaceType.ElectrifiedWater: return DamageType.Lightning;
            default: return DamageType.Physical;
        }
    }
}

public struct DamageModifier : IComparable<DamageModifier>
{
    public int FactIndex;

    public DamagePhase Phase;
    public int Priority;
    public OperationType OpType;
    public DamageType TargetDamageType;
    public float Value;
    public DamageType DamageType;
    public DiceFormula Formula;

    public int CompareTo(DamageModifier other)
    {
        int phaseResult = this.Phase.CompareTo(other.Phase);
        if (phaseResult != 0) return phaseResult;
        return other.Priority.CompareTo(this.Priority);
    }
}

[Serializable]
public struct DiceRecipe
{
    public DamageType Type;
    public DiceFormula Formula;

    public DiceRecipe(DamageType type, int count, int sides, int bonus = 0)
    {
        Type = type;
        Formula = new DiceFormula(count, sides, bonus, 0);
    }

    public DiceRecipe(DamageType type, DiceFormula formula)
    {
        Type = type;
        Formula = formula;
    }
}

public struct DamageBundle
{
    public FixedList32Bytes<int> Damages;
    public DamageType VetoedMask { get; private set; }

    public void Init()
    {
        Damages = new FixedList32Bytes<int>();
        Damages.Length = DamageTypeUtility.ValidTypeCount;
        VetoedMask = DamageType.None;
    }

    public void AddDamage(DamageType type, int amount)
    {
        int idx = DamageTypeUtility.TypeToIndex(type);
        if (idx >= 0) Damages[idx] += amount;
    }

    public void SetDamage(DamageType type, int amount)
    {
        int idx = DamageTypeUtility.TypeToIndex(type);
        if (idx >= 0) Damages[idx] = amount;
    }

    public void VetoDamageType(DamageType type)
    {
        VetoedMask |= type;
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType validBit = DamageTypeUtility.AllValidTypes[i];
            if ((type & validBit) == validBit)
            {
                Damages[i] = 0;
            }
        }
    }

    public bool IsTypeVetoed(DamageType type)
    {
        return (VetoedMask & type) == type;
    }

    public int GetTotalDamage()
    {
        int total = 0;
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            if (!IsTypeVetoed(DamageTypeUtility.AllValidTypes[i]))
            {
                total += Damages[i];
            }
        }
        return total;
    }

    public void Clear()
    {
        for (int i = 0; i < Damages.Length; i++) Damages[i] = 0;
    }
}

public struct DamageIntent
{
    public int DirectSourceID;
    public int RootSourceID;
    public int TargetID;
    public int WeaponUUID { get; private set; }

    public DamageBundle BaseDamageBundle;
    public DamageBundle FinalDamageBundle;
    public DamageSourceFlags SourceFlags { get; private set; }

    public FixedList32Bytes<DiceRecipe> DiceRecipes;

    public bool IsCritical;
    public bool IsEvaded;
    public bool IsGlance;
    public bool IsLethal;
    public bool IsInterrupted;

    public FixedList128Bytes<DamageAuditRecord> AuditTrail;

    public void Init(int sourceID, int targetID, DamageSourceFlags sourceFlags, int weaponUUID = 0, int rootSourceID = 0)
    {
        DirectSourceID = sourceID;
        TargetID = targetID;
        SourceFlags = sourceFlags;
        this.WeaponUUID = weaponUUID;
        RootSourceID = rootSourceID;

        BaseDamageBundle = new DamageBundle();
        BaseDamageBundle.Init();

        FinalDamageBundle = new DamageBundle();
        FinalDamageBundle.Init();

        DiceRecipes = new FixedList32Bytes<DiceRecipe>();

        IsCritical = IsEvaded = IsGlance = IsLethal = IsInterrupted = false;

        AuditTrail = new FixedList128Bytes<DamageAuditRecord>();
    }

    public DamageIntent(int sourceID, int targetID, DamageSourceFlags sourceFlags, int weaponUUID = 0, int rootSourceID = 0) : this()
    {
        Init(sourceID, targetID, sourceFlags, weaponUUID, rootSourceID);
    }

    public bool HasSourceFlag(DamageSourceFlags flag) => (SourceFlags & flag) == flag;

    public bool HasAnySourceFlag(DamageSourceFlags flags) => (SourceFlags & flags) != 0;

    public void AddBaseDice(DamageType type, int count, int sides) => DiceRecipes.Add(new DiceRecipe(type, count, sides));

    public void AddBaseDice(DamageType type, DiceFormula formula) => DiceRecipes.Add(new DiceRecipe(type, formula));

    public void AddBaseDice(DiceRecipe diceRecipe) => DiceRecipes.Add(diceRecipe);

    public void AddFlatDamage(DamageType type, int amount)
    {
        BaseDamageBundle.AddDamage(type, amount);
        FinalDamageBundle.AddDamage(type, amount);
    }

    public bool IsFullyVetoed
    {
        get
        {
            bool hasAnyDamage = false;
            for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
            {
                if (FinalDamageBundle.Damages[i] > 0)
                {
                    hasAnyDamage = true;
                    if (!FinalDamageBundle.IsTypeVetoed(DamageTypeUtility.AllValidTypes[i])) return false;
                }
            }
            return hasAnyDamage;
        }
    }

    public DamageOutcome Outcome
    {
        get
        {
            if (IsEvaded) return DamageOutcome.Evaded;
            if (IsFullyVetoed) return DamageOutcome.Immune;
            if (FinalDamageBundle.GetTotalDamage() <= 0) return DamageOutcome.ReducedToZero;
            return DamageOutcome.DamageTaken;
        }
    }
}

public struct DamageContext : IDisposable
{
    public DamageIntent Intent;
    public NativeList<DamageModifier> Modifiers;

    public int CurrentFactIndex;

    public void Initialize(Allocator allocator, ref DamageIntent intent)
    {
        Intent = intent;
        Modifiers = new NativeList<DamageModifier>(8, allocator);
        CurrentFactIndex = -1;
    }

    public void Dispose()
    {
        if (Modifiers.IsCreated) Modifiers.Dispose();
    }

    public void AddMathModifier(DamagePhase phase, int priority, OperationType opType, DamageType targetType, float value)
    {
        Modifiers.Add(new DamageModifier
        {
            FactIndex = this.CurrentFactIndex,
            Phase = phase,
            Priority = priority,
            OpType = opType,
            TargetDamageType = targetType,
            Value = value
        });
    }

    public void AddDiceModifier(DamagePhase phase, int priority, DamageType damageType, int diceCount, int diceSides)
    {
        Modifiers.Add(new DamageModifier
        {
            FactIndex = this.CurrentFactIndex,
            Phase = phase,
            Priority = priority,
            TargetDamageType = damageType,
            Formula = new DiceFormula(diceCount, diceSides, 0, 0)
        });
    }

    public void AddAdvantageModifier(DamageType targetType, int advantageChange)
    {
        Modifiers.Add(new DamageModifier
        {
            FactIndex = this.CurrentFactIndex,
            Phase = DamagePhase.BaseRollAndAdvantage,
            Priority = 0,
            TargetDamageType = targetType,
            Formula = new DiceFormula(0, 0, 0, advantageChange)
        });
    }

    public struct DamageAuditRecord
    {
        public int FactIndex; public OperationType Op; public float Value;
    }
}