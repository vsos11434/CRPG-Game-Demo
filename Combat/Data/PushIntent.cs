using System;
using Unity.Collections;
using Unity.Mathematics;

public struct PushIntent : IDisposable
{
    public int PusherID;
    public int VictimID;

    public int2 PushDirection;

    public bool IsSuccess;

    public DisplacementResult Displacement;

    public bool IsRelayAttack;
    public bool IsBilliardsCollision;

    public NativeList<DamageIntent> ConsequenceDamages;

    public RollIntent PusherRollIntent;
    public RollIntent VictimRollIntent;

    public bool IsAllocated => ConsequenceDamages.IsCreated;

    public void Initialize(int pusherID, int victimID, int2 direction, Allocator allocator)
    {
        PusherID = pusherID;
        VictimID = victimID;
        PushDirection = direction;
        IsSuccess = false;
        Displacement = default;
        IsRelayAttack = false;
        IsBilliardsCollision = false;
        ConsequenceDamages = new NativeList<DamageIntent>(allocator);
    }

    public readonly bool IsCreated => ConsequenceDamages.IsCreated;

    public PushIntent(int pusherID, int victimID, int2 direction, Allocator allocator) : this()
    {
        Initialize(pusherID, victimID, direction, allocator);
    }

    public void Dispose()
    {
        if (ConsequenceDamages.IsCreated)
        {
            ConsequenceDamages.Dispose();
        }
    }
}