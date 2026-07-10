using Unity.Collections.LowLevel.Unsafe;

public static class SurfaceEngine
{
    public static unsafe void ProcessSurfaceReactions<T>(
    ref BattleState context,
    ReactionPhase phase,
    ReactionPayloadType payloadType,
    ref T payload,
    in GlobalData globalData) where T : unmanaged
    {
        void* ptr = UnsafeUtility.AddressOf(ref payload);

        switch (phase)
        {
            case ReactionPhase.OnNormalTurnPreStart:
                HandleNormalTurnPreStart(ref context, payloadType, ptr, in globalData);
                break;

            case ReactionPhase.OnBeforeMove:
                HandleOnBeforeMove(ref context, payloadType, ptr, in globalData);
                break;

            case ReactionPhase.OnMoveCompleted:
                HandleMoveComplete(ref context, payloadType, ptr, in globalData);
                break;
        }
    }

    private static unsafe void HandleOnBeforeMove(ref BattleState context, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.MoveIntent || payloadPtr == null) return;

        ref MoveIntent moveIntent = ref UnsafeUtility.AsRef<MoveIntent>(payloadPtr);

        Node2DDynamicState nodeState = context.GetDynamicState(moveIntent.sourcePos.x, moveIntent.sourcePos.y);

        if (nodeState.currentSurface != SurfaceType.None)
        {
            SurfaceData data = globalData.SurfaceLookup[(int)nodeState.currentSurface];

            if (data.onUnitLeaveFunc.IsCreated)
            {
                data.onUnitLeaveFunc.Invoke(ref context, payloadType, payloadPtr, in globalData);
            }
        }
    }

    private static unsafe void HandleMoveComplete(ref BattleState context, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.MoveIntent || payloadPtr == null) return;

        ref MoveIntent moveIntent = ref UnsafeUtility.AsRef<MoveIntent>(payloadPtr);
        Node2DDynamicState nodeState = context.GetDynamicState(moveIntent.targetPos.x, moveIntent.targetPos.y);

        if (nodeState.currentSurface != SurfaceType.None)
        {
            SurfaceData data = globalData.SurfaceLookup[(int)nodeState.currentSurface];

            if (data.onUnitEnterFunc.IsCreated)
            {
                data.onUnitEnterFunc.Invoke(ref context, payloadType, payloadPtr, in globalData);
            }
        }
    }

    private static unsafe void HandleNormalTurnPreStart(ref BattleState context, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.TurnIntent || payloadPtr == null) return;

        return;
    }
}