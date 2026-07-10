using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Mathematics;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ActionPayload
{
    public int SourceUnitID;

    private short _targetGridX;

    private short _targetGridY;

    private ushort _itemUUID;

    private short _sourceGridX;
    private short _sourceGridY;

    public ActionID ActionID;

    public int2 TargetGridPos
    {
        get => new int2(_targetGridX, _targetGridY);
        set
        {
            _targetGridX = ClampToShort(value.x);
            _targetGridY = ClampToShort(value.y);
        }
    }

    public int2 SourceGridPos
    {
        get => new int2(_sourceGridX, _sourceGridY);
        set
        {
            _sourceGridX = ClampToShort(value.x);
            _sourceGridY = ClampToShort(value.y);
        }
    }

    public int ItemUUID
    {
        get => _itemUUID;
        set => _itemUUID = ClampToUShort(value);
    }

    public ActionPayload(Unit source, Node2D target = null, int itemUUID = 0, Node2D mockNode = null, ActionID actionID = 0)
    {
        this = default;

        SourceUnitID = source != null ? source.battleID : -1;
        ActionID = actionID;

        TargetGridPos = target != null ? new int2(target.gridX, target.gridY) : new int2(-1, -1);
        SourceGridPos = mockNode != null ? new int2(mockNode.gridX, mockNode.gridY) : new int2(-1, -1);
        ItemUUID = itemUUID;
    }

    public ActionPayload(int sourceID, int2 targetPos, int2 sourcePos, int itemUUID = 0, ActionID actionID = 0)
    {
        this = default;

        SourceUnitID = sourceID;
        ActionID = actionID;

        TargetGridPos = targetPos;
        SourceGridPos = sourcePos;
        ItemUUID = itemUUID;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static short ClampToShort(int value)
    {
        if (value > short.MaxValue) return short.MaxValue;
        if (value < short.MinValue) return short.MinValue;
        return (short)value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ushort ClampToUShort(int value)
    {
        if (value > ushort.MaxValue) return ushort.MaxValue;
        if (value < 0) return 0;
        return (ushort)value;
    }
}

[Flags]
public enum ActionID : uint
{
    None = 0,
    Move = 1 << 0,
    MainHandAttack = 1 << 1,
    OffHandAttack = 1 << 2,
    Dash = 1 << 3,
    Defend = 1 << 4,
    Disengage = 1 << 5,
    Push = 1 << 6,
    Consume = 1 << 7,
    Throw = 1 << 8,
    Jump = 1 << 9,
    EndTurn = 1 << 10,
    Wait = 1 << 11,
    Help = 1 << 12,
    Dip = 1 << 13,
    SpellCast = 1 << 14,
}