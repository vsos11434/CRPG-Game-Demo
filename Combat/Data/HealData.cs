using System;
using Unity.Collections;

[Flags]
public enum HealSourceFlags
{
    None = 0,
    Spell = 1 << 0,
    Potion = 1 << 1,
    Environment = 1 << 2,
    LifeSteal = 1 << 3,
    Regeneration = 1 << 4,
    All = ~0
}

public enum HealOutcome
{
    Healed,
    Vetoed,
    ReducedToZero
}

public enum HealPhase
{
    BaseRoll = 0,
    ExtraDice = 1,
    Addition = 2,
    Multiplier = 3,
    PreliminaryResult = 4
}

[Serializable]
public struct HealDiceRecipe
{
    public DiceFormula Formula;

    public HealDiceRecipe(int count, int sides, int bonus = 0)
    {
        Formula = new DiceFormula(count, sides, bonus, 0);
    }

    public HealDiceRecipe(DiceFormula formula)
    {
        Formula = formula;
    }
}

public struct HealModifier : IComparable<HealModifier>
{
    public HealPhase Phase;
    public int Priority;
    public OperationType OpType;
    public float Value;
    public DiceFormula Formula;

    public int CompareTo(HealModifier other)
    {
        int phaseResult = this.Phase.CompareTo(other.Phase);
        if (phaseResult != 0) return phaseResult;
        return other.Priority.CompareTo(this.Priority);
    }
}

public struct HealIntent
{
    public int SourceID;
    public int TargetID;
    public int id;

    public HealSourceFlags SourceFlags;
    public FixedList32Bytes<DiceFormula> DiceRecipes;
    public int BaseHealAmount;
    public int FinalHealAmount;
    public bool IsVetoed;
    public bool IsReviving;

    public void Init(int sourceID, int targetID, HealSourceFlags sourceFlags, int id = 0)
    {
        SourceID = sourceID;
        TargetID = targetID;
        SourceFlags = sourceFlags;
        this.id = id;

        DiceRecipes = new FixedList32Bytes<DiceFormula>();
        BaseHealAmount = 0;
        FinalHealAmount = 0;
        IsVetoed = false;
        IsReviving = false;
    }

    public HealIntent(int sourceID, int targetID, HealSourceFlags flags, int id = 0) : this()
    {
        Init(sourceID, targetID, flags, id);
    }

    public bool HasSourceFlag(HealSourceFlags flag) => (SourceFlags & flag) == flag;

    public void AddBaseDice(DiceFormula formula) => DiceRecipes.Add(formula);

    public void AddFlatHeal(int amount) => BaseHealAmount += amount;

    public void VetoHeal() => IsVetoed = true;

    public HealOutcome Outcome
    {
        get
        {
            if (IsVetoed) return HealOutcome.Vetoed;
            if (FinalHealAmount <= 0) return HealOutcome.ReducedToZero;
            return HealOutcome.Healed;
        }
    }
}

public struct HealContext : IDisposable
{
    public HealIntent Intent;
    public NativeList<HealModifier> Modifiers;

    public void Initialize(Allocator allocator, ref HealIntent intent)
    {
        Intent = intent;
        Modifiers = new NativeList<HealModifier>(4, allocator);
    }

    public void Dispose()
    {
        if (Modifiers.IsCreated) Modifiers.Dispose();
    }

    public void AddMathModifier(HealPhase phase, int priority, OperationType opType, float value)
    {
        Modifiers.Add(new HealModifier
        {
            Phase = phase,
            Priority = priority,
            OpType = opType,
            Value = value
        });
    }

    public void AddDiceModifier(HealPhase phase, int priority, int diceCount, int diceSides)
    {
        Modifiers.Add(new HealModifier
        {
            Phase = phase,
            Priority = priority,
            Formula = new DiceFormula(diceCount, diceSides, 0, 0)
        });
    }
}