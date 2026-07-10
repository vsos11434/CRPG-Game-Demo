using System.Runtime.CompilerServices;
using Unity.Collections;

public static class GridSurfaceLifecycleProcessor
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static SurfaceData GetSurfaceData(in NativeArray<SurfaceData> lookupArray, SurfaceType type)
    {
        return lookupArray[(int)type];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetMovementPenalty(in NativeArray<SurfaceData> lookupArray, SurfaceType type)
    {
        return lookupArray[(int)type].movementPenalty;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsDippable(in NativeArray<SurfaceData> lookupArray, SurfaceType type)
    {
        return lookupArray[(int)type].isDippable;
    }
}