using Unity.Burst;
using UnityEngine;

[CreateAssetMenu(fileName = "OpportunityAttack", menuName = "Combat/Facts/Opportunity Attack")]
public class Fact_OpportunityAttack : UnitFactDefinition
{
    public override unsafe CheckReactionsDelegate GetReactionsDelegate()
    {
        return ProcessOpportunityAttack;
    }

    [BurstCompile]
    public static unsafe void ProcessOpportunityAttack(ref BattleState context, int ownerID, ref UnitFactInstance instance, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.MoveIntent || payloadPtr == null) return;

        ref MoveIntent moveIntent = ref *(MoveIntent*)payloadPtr;

        if (moveIntent.isPush) { return; }

        int movingUnitID = moveIntent.moverID;

        if (movingUnitID == ownerID) return;

        if (!context.IsValidBattleID(ownerID) || !context.IsValidBattleID(movingUnitID)) return;

        ref UnitState myState = ref context.GetUnitState(ownerID);
        ref UnitState targetState = ref context.GetUnitState(movingUnitID);

        if (myState.isDead || targetState.isDead) return;

        if (!UnitFactionUtility.AreHostile(in myState, in targetState) || UnitFactionUtility.AreAllies(in myState, in targetState)) { return; }

        if (UnitFactProcessor.HasTag(ref myState, UnitFactTag.Incapacitated)) return;

        Node2D myNode = GridPositionProcessor.GetLogicalNode(ref myState);

        Node2D leaveNode = GridPositionProcessor.GetLogicalNode(moveIntent.sourcePos.x, moveIntent.sourcePos.y);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(moveIntent.targetPos.x, moveIntent.targetPos.y);

        if (myNode == null || leaveNode == null || targetNode == null) return;

        if ((!PathfindingUtility.IsNodeThreatenedByUnit(ref context, ownerID, leaveNode, myNode)) ||
     (PathfindingUtility.IsNodeThreatenedByUnit(ref context, ownerID, targetNode, myNode)))
        {
            return;
        }

        ItemInstance weapon = RuntimeItemManager.GetItem(CombatItemProcessor.GetEquipmentID(ref myState, EquipmentSlotIndex.MAIN_HAND));
        DamageSourceFlags baseFlags = weapon != null ? weapon.GetSupportedAttackSources() : DamageSourceFlags.Melee;
        DamageSourceFlags oaFlags = baseFlags | DamageSourceFlags.OpportunityAttack;
        if (!context.isSimulation)
        {
            Unit oaAttacker = UnitRegistry.GetAvatarByBattleID(ownerID);
            CombatDirector.Instance.RequestAttackWindupSequence(CombatDirector.SequenceChoice.Main, oaAttacker, leaveNode);
        }

        RollIntent rollIntent = CombatCalculator.ProcessAttackRoll(ref context, ownerID, movingUnitID, oaFlags);
        if (rollIntent.isInterrupted) return;

        DamageIntent damageIntent = CombatCalculator.BuildDamageIntent(ref context, rollIntent, weapon, oaFlags);
        if (damageIntent.IsInterrupted) return;

        if (!context.isSimulation)
        {
            Unit oaAttacker = UnitRegistry.GetAvatarByBattleID(ownerID);
            AnimEventType type = (weapon == null || weapon.IsMelee()) ? AnimEventType.MeleeHit : AnimEventType.ShootArrow;
            CombatDirector.Instance.RequestCompleteAttackSequence(CombatDirector.SequenceChoice.Main, oaAttacker, type);
        }

        DamagePipeline.ProcessDamage(ref context, ref damageIntent);

        return;
    }
}