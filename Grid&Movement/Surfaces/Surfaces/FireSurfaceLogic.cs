using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;

[BurstCompile]
public static class FireSurfaceLogic
{
    private const int FireDamage = 10;

    [BurstCompile]
    public static unsafe void OnEnter(ref BattleState battleState, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.MoveIntent || payloadPtr == null)
        {
            return;
        }

        ref MoveIntent moveIntent = ref UnsafeUtility.AsRef<MoveIntent>(payloadPtr);

        Node2DDynamicState nodeState = battleState.GetDynamicState(moveIntent.targetPos.x, moveIntent.targetPos.y);

        ref UnitState unit = ref battleState.GetUnitState(moveIntent.moverID);

        if (unit.IsEmpty || unit.isDead) return;

        DamageIntent damageIntent = new DamageIntent(0, moveIntent.moverID, DamageSourceFlags.Environment, 0, nodeState.surfaceInstance.sourceUnitID);

        damageIntent.AddFlatDamage(DamageType.Fire, FireDamage);

        DamagePipeline.ProcessDamage(ref battleState, ref damageIntent, in globalData);
    }

    [BurstCompile]
    public static unsafe void OnLeave(ref BattleState battleState, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
    }

    [BurstCompile]
    public static unsafe void OnTurnStart(ref BattleState battleState, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
    }
}