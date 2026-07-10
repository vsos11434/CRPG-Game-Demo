using System;
using System.Runtime.InteropServices;
using UnityEngine;

[Flags]
public enum StatQueryPhase : uint
{
    None = 0,
    MaxHP = 1 << 0,
    MaxMovePoints = 1 << 1,
    ArmorClass = 1 << 2,
    Strength = 1 << 3,
    Dexterity = 1 << 4,
    Constitution = 1 << 5,
    Spirit = 1 << 6,
    Charisma = 1 << 7,
    MaxJumpRange = 1 << 8,
    MaxThrowRange = 1 << 9,
    MaxActionPoints = 1 << 10,
    MaxBonusActionPoints = 1 << 11,
    RetaliationsPerRound = 1 << 12
}

[Serializable]
public struct FactAddress
{
    public int unitID;
    public int factIndex;

    public FactAddress(int id, int index)
    {
        unitID = id;
        factIndex = index;
    }

    public bool Equals(FactAddress other)
    {
        return unitID == other.unitID && factIndex == other.factIndex;
    }
}

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct StatCache
{
    [SerializeField] private ushort _maxHP;
    [SerializeField] private byte _maxMovePoints;
    [SerializeField] private byte _maxActionPoints;
    [SerializeField] private byte _maxBonusActionPoints;
    [SerializeField] private byte _retaliationsPerRound;
    [SerializeField] private byte _armorClass;
    [SerializeField] private byte _strength;
    [SerializeField] private byte _dexterity;
    [SerializeField] private byte _constitution;
    [SerializeField] private byte _spirit;
    [SerializeField] private byte _charisma;
    [SerializeField] private byte _maxJumpRange;
    [SerializeField] private byte _maxThrowRange;

    private static ushort ClampToUShort(int value)
    {
        if (value <= 0) return 0;
        if (value >= ushort.MaxValue) return ushort.MaxValue;
        return (ushort)value;
    }

    private static byte ClampToByte(int value)
    {
        if (value <= 0) return 0;
        if (value >= byte.MaxValue) return byte.MaxValue;
        return (byte)value;
    }

    public int maxHP
    {
        get => _maxHP;
        set => _maxHP = ClampToUShort(value);
    }

    public int maxMovePoints
    {
        get => _maxMovePoints;
        set => _maxMovePoints = ClampToByte(value);
    }

    public int maxActionPoints
    {
        get => _maxActionPoints;
        set => _maxActionPoints = ClampToByte(value);
    }

    public int maxBonusActionPoints
    {
        get => _maxBonusActionPoints;
        set => _maxBonusActionPoints = ClampToByte(value);
    }

    public int RetaliationsPerRound
    {
        get => _retaliationsPerRound;
        set => _retaliationsPerRound = ClampToByte(value);
    }

    public int armorClass
    {
        get => _armorClass;
        set => _armorClass = ClampToByte(value);
    }

    public int strength
    {
        get => _strength;
        set => _strength = ClampToByte(value);
    }

    public int dexterity
    {
        get => _dexterity;
        set => _dexterity = ClampToByte(value);
    }

    public int constitution
    {
        get => _constitution;
        set => _constitution = ClampToByte(value);
    }

    public int spirit
    {
        get => _spirit;
        set => _spirit = ClampToByte(value);
    }

    public int charisma
    {
        get => _charisma;
        set => _charisma = ClampToByte(value);
    }

    public int maxJumpRange
    {
        get => _maxJumpRange;
        set => _maxJumpRange = ClampToByte(value);
    }

    public int maxThrowRange
    {
        get => _maxThrowRange;
        set => _maxThrowRange = ClampToByte(value);
    }
}