using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public enum RollType : byte
{
    None = 0,
    AttackRoll = 1,
    SavingThrow = 2,
    AbilityCheck = 3,
    ContestedCheck = 4,
    InitiativeRoll = 5
}

public enum RollPhase : byte
{
    DiceReplacement = 0,
    AdvantageCalculation = 1,
    CritSuccessThreshold = 2,
    CritFailThreshold = 3,
    NormalBonus = 4,
    PreliminaryResult = 5
}

public struct AttackRollPayload
{
    public int AttackerID;
    public int DefenderID;
    public DamageSourceFlags SourceType;
}

public struct SavingThrowPayload
{
    public int CasterID;
    public StatType SaveStat;
    public DamageType AssociatedDamage;

    public SavingThrowPayload(int casterID, StatType saveStat, DamageType associatedDamage)
    {
        CasterID = casterID;
        SaveStat = saveStat;
        AssociatedDamage = associatedDamage;
    }
}

public struct ContestedRollPayload
{
    public int OpponentID;
    public StatType MyStat;
    public StatType OpponentStat;
}

public struct AbilityCheckPayload
{
    public StatType CheckStat;
}

public struct InitiativeRollPayload
{
    public bool isSurprised;
}

[StructLayout(LayoutKind.Explicit)]
public struct RollPayload
{
    [FieldOffset(0)] public AttackRollPayload Attack;
    [FieldOffset(0)] public SavingThrowPayload SavingThrow;
    [FieldOffset(0)] public ContestedRollPayload Contested;
    [FieldOffset(0)] public AbilityCheckPayload Ability;
    [FieldOffset(0)] public InitiativeRollPayload Initiative;
}

public struct RollModifier : IComparable<RollModifier>
{
    public RollPhase Phase;
    public int Priority;
    public OperationType OpType;
    public float Value;

    public int CompareTo(RollModifier other)
    {
        int phaseResult = this.Phase.CompareTo(other.Phase);
        if (phaseResult != 0) return phaseResult;
        return other.Priority.CompareTo(this.Priority);
    }
}

public struct SafeByteList32
{
    public FixedList32Bytes<byte> Raw;

    public int this[int index]
    {
        get => Raw[index];
        set
        {
            Raw[index] = (byte)math.clamp(value, 0, 255);
        }
    }

    public void Add(int value)
    {
        Raw.Add((byte)math.clamp(value, 0, 255));
    }

    public int Length => Raw.Length;

    public static implicit operator FixedList32Bytes<byte>(SafeByteList32 safe) => safe.Raw;

    public static implicit operator SafeByteList32(FixedList32Bytes<byte> raw) => new SafeByteList32 { Raw = raw };
}

public struct RollIntent
{
    public int? InjectedRollResult { get; set; }
    public SafeByteList32 InjectedRollResults;

    public bool isInterrupted;

    public int RollerID;
    public RollType Type;
    public RollPayload Payload;

    public int TargetDC;
    public DiceFormula Formula;

    public float NaturalRollFloat { get; set; }
    public int NaturalRoll => Mathf.FloorToInt(NaturalRollFloat);

    public bool IsDiceReplaced;

    public FixedList32Bytes<int> RollHistory;

    public int CritSuccessThreshold;
    public int CritFailThreshold;

    public float PrecisionScoreCache;
    public int FinalTotalScore => Mathf.FloorToInt(PrecisionScoreCache);

    public bool IsCriticalSuccess => (NaturalRoll >= CritSuccessThreshold) && Type != RollType.None;
    public bool IsCriticalFailure => (NaturalRoll <= CritFailThreshold) && Type != RollType.None;
    public bool IsSuccess => (IsCriticalSuccess || (!IsCriticalFailure && FinalTotalScore >= TargetDC)) && Type != RollType.None;

    public void Init(int rollerID, RollType type, RollPayload payload, int targetDC = 0, DiceFormula formula = default)
    {
        RollerID = rollerID;
        Type = type;
        Payload = payload;
        TargetDC = targetDC;

        Formula = formula.Count > 0 ? formula : new DiceFormula(1, 20);

        PrecisionScoreCache = 0f;
        isInterrupted = false;
        IsDiceReplaced = false;

        CritSuccessThreshold = 20;
        CritFailThreshold = 1;
        InjectedRollResult = null;
        InjectedRollResults = new FixedList32Bytes<Byte>();

        RollHistory = new FixedList32Bytes<int>();
    }

    public RollIntent(int rollerID, RollType type, RollPayload payload, int targetDC = 0, DiceFormula formula = default) : this()
    {
        Init(rollerID, type, payload, targetDC, formula);
    }
}

public struct RollContext : IDisposable
{
    public RollIntent Intent;

    public NativeList<RollModifier> Modifiers;

    public void Initialize(Allocator allocator, ref RollIntent intent)
    {
        Intent = intent;
        Modifiers = new NativeList<RollModifier>(8, allocator);
    }

    public void Dispose()
    {
        if (Modifiers.IsCreated) Modifiers.Dispose();
    }
}