using Newtonsoft.Json;
using System;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[Flags]
public enum UnitFactTag
{
    None = 0,

    Anchored = 1 << 2, Clumsy = 1 << 3, Disarmed = 1 << 4, Immobilized = 1 << 5,
    Incapacitated = 1 << 7, Invincible = 1 << 8, Revealed = 1 << 9, Silenced = 1 << 10, Unhealable = 1 << 11, Unkillable = 1 << 12, Untargetable = 1 << 13
}

[Flags]
public enum UnitFactTickTiming
{
    None = 0,

    Never = 1 << 0, OnDelayedTurnEnd = 1 << 1, OnDelayedTurnStart = 1 << 2, OnNormalTurnEnd = 1 << 3, OnNormalTurnStart = 1 << 4, OnRoundEnd = 1 << 5, OnRoundStart = 1 << 6, ByCount = 1 << 7, EquipmentProvided = 1 << 8
}

public enum UnitFactStackingMode
{
    Stack, Refresh, Unique
}

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct UnitFactInstance
{
    [SerializeField] private ushort _unitFactID;
    [SerializeField] private byte _lifespan;

    [JsonIgnore]
    public int unitFactID
    {
        get => (int)_unitFactID;
        set => _unitFactID = (ushort)value;
    }

    [JsonIgnore]
    public int lifespan
    {
        get => _lifespan;
        set => _lifespan = (byte)value;
    }

    public UnitFactInstance(int id, int customDuration = -1)
    {
        _unitFactID = (ushort)id;

        if (customDuration > 0)
        {
            _lifespan = (byte)customDuration;
        }
        else
        {
            var def = UnitFactRegistry.GetUnitFactDefinition(id);
            _lifespan = (byte)(def != null ? def.defaultDuration : 1);
        }
    }

    [JsonIgnore]
    public bool IsEmpty => _unitFactID == 0;

    [JsonIgnore]
    public UnitFactDefinition Definition => UnitFactRegistry.GetUnitFactDefinition((int)_unitFactID);

    [JsonIgnore]
    public UnitFactTickTiming TickTiming => Definition?.defaultTickTiming ?? UnitFactTickTiming.OnNormalTurnStart;

    [JsonIgnore]
    public UnitFactStackingMode StackingMode => Definition?.stackingMode ?? UnitFactStackingMode.Refresh;
}

public delegate void StatQueryDelegate(ref BattleState state, int targetID, ref StatMathTracker tracker);

public struct UnitFactData
{
    public int unitFactID;
    public UnitFactTickTiming defaultTickTiming;
    public UnitFactStackingMode stackingMode;
    public UnitFactTag tags;

    public float tacticalValueCache;

    public FixedList32Bytes<StatSubscription> statSubscriptions;
    public FixedList32Bytes<ReactionSubscription> reactionSubscriptions;

    public FunctionPointer<StatQueryDelegate> onStatQueryFunc;
    public FunctionPointer<CheckReactionsDelegate> checkReactionsFunc;

    public FunctionPointer<DamageInterceptDelegate> onDamageInterceptFunc;
    public FunctionPointer<RollInterceptDelegate> onRollInterceptFunc;
    public FunctionPointer<HealInterceptDelegate> onHealInterceptFunc;
}

public unsafe delegate void CheckReactionsDelegate(
    ref BattleState context,
    int unitID,
    ref UnitFactInstance cond,
    ReactionPayloadType payloadType,
    void* payloadPtr, in GlobalData globalData
);

public delegate void DamageInterceptDelegate(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, ref DamageContext dmgContext);

public delegate void RollInterceptDelegate(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, ref RollContext rollContext);

public delegate void HealInterceptDelegate(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, ref HealContext healContext);