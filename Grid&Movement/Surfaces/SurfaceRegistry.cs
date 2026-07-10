using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public static class SurfaceRegistry
{
    private static Dictionary<SurfaceType, SurfaceBehavior> behaviors;
    public static NativeArray<SurfaceData> SurfaceLookup;

    private static bool isInitialized = false;

    public static unsafe void Initialize()
    {
        if (isInitialized) return;
        if (behaviors != null) return;
        behaviors = new Dictionary<SurfaceType, SurfaceBehavior>();

        int maxSurfaceType = Enum.GetNames(typeof(SurfaceType)).Length;
        SurfaceLookup = new NativeArray<SurfaceData>(maxSurfaceType, Allocator.Persistent);

        RegisterSurface(SurfaceType.Fire, 0, true, UnitFactID.None,
    FireSurfaceLogic.OnEnter, FireSurfaceLogic.OnLeave, FireSurfaceLogic.OnTurnStart);

        isInitialized = true;

        Debug.Log("【系统】地表行为注册表 (SurfaceRegistry) 初始化完成。");
    }

    private static void Register(SurfaceBehavior behavior)
    {
        if (!behaviors.ContainsKey(behavior.Type))
        {
            behaviors.Add(behavior.Type, behavior);

            SurfaceLookup[(int)behavior.Type] = new SurfaceData
            {
                movementPenalty = behavior.MovementPenalty,
                isDippable = behavior.IsDippable
            };
        }
    }

    private static void RegisterSurface(
        SurfaceType type,
        int movePenalty,
        bool dippable,
        UnitFactID dipFactID,
        SurfaceReactionDelegate onEnter,
        SurfaceReactionDelegate onLeave,
        SurfaceReactionDelegate onTurnStart)
    {
        SurfaceData data = new SurfaceData(movePenalty, dippable, dipFactID);

        if (onEnter != null)
            data.onUnitEnterFunc = BurstCompiler.CompileFunctionPointer<SurfaceReactionDelegate>(onEnter);

        if (onLeave != null)
            data.onUnitLeaveFunc = BurstCompiler.CompileFunctionPointer<SurfaceReactionDelegate>(onLeave);

        if (onTurnStart != null)
            data.onTurnStartFunc = BurstCompiler.CompileFunctionPointer<SurfaceReactionDelegate>(onTurnStart);

        SurfaceLookup[(int)type] = data;
    }

    public static void Dispose()
    {
        if (SurfaceLookup.IsCreated)
        {
            SurfaceLookup.Dispose();
        }

        behaviors = null;
        isInitialized = false;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForPlayMode()
    {
        Dispose();
    }

    public static SurfaceBehavior GetBehavior(SurfaceType type)
    {
        if (behaviors != null && behaviors.TryGetValue(type, out var behavior))
        {
            return behavior;
        }
        return null;
    }
}