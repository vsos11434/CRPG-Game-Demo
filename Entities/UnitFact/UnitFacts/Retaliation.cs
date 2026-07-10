using Unity.Burst;
using UnityEngine;

[CreateAssetMenu(fileName = "Retaliation", menuName = "Combat/Facts/Retaliation")]
public class Fact_Retaliation : UnitFactDefinition
{
    public override unsafe CheckReactionsDelegate GetReactionsDelegate()
    {
        return ProcessRetaliation;
    }

    [BurstCompile]
    public static unsafe void ProcessRetaliation(ref BattleState context, int ownerID, ref UnitFactInstance instance, ReactionPayloadType payloadType, void* payloadPtr, in GlobalData globalData)
    {
        if (payloadType != ReactionPayloadType.DamageIntent || payloadPtr == null) return;

        ref DamageIntent incomingDamage = ref *(DamageIntent*)payloadPtr;

        if ((incomingDamage.SourceFlags & DamageSourceFlags.Push) != 0) { return; }

        int attackerID = incomingDamage.DirectSourceID;

        if (!context.IsValidBattleID(ownerID) || !context.IsValidBattleID(attackerID)) return;

        ref UnitState myState = ref context.GetUnitState(ownerID);
        ref UnitState attackerState = ref context.GetUnitState(attackerID);

        if (myState.isDead || attackerState.isDead) return;

        if (!UnitFactionUtility.AreHostile(in myState, in attackerState) || UnitFactionUtility.AreAllies(in myState, in attackerState)) { return; }

        if (myState.remainingRetaliations <= 0 || UnitFactProcessor.HasTag(ref myState, UnitFactTag.Incapacitated))
        {
            return;
        }

        Node2D myNode = GridPositionProcessor.GetLogicalNode(ref myState);
        Node2D attackerNode = GridPositionProcessor.GetLogicalNode(ref attackerState);

        if (myNode == null || attackerNode == null) return;

        if (!PathfindingUtility.IsNodeThreatenedByUnit(ref context, ownerID, attackerNode, myNode))
        {
            return;
        }

        myState.remainingRetaliations--;

        int weaponUUID = CombatItemProcessor.GetEquipmentID(ref myState, EquipmentSlotIndex.MAIN_HAND);
        ItemInstance weapon = RuntimeItemManager.GetItem(weaponUUID);

        DamageSourceFlags baseFlags = weapon != null ? weapon.GetSupportedAttackSources() : DamageSourceFlags.Melee;
        DamageSourceFlags flags = baseFlags | DamageSourceFlags.CounterAttack;

        if (!context.isSimulation)
        {
            Unit me = UnitRegistry.GetAvatarByBattleID(ownerID);
            Node2D targetNode = GridPositionProcessor.GetLogicalNode(ref attackerState);
            CombatDirector.Instance.RequestAttackWindupSequence(CombatDirector.SequenceChoice.Main, me, targetNode);
        }

        RollIntent rollIntent = CombatCalculator.ProcessAttackRoll(ref context, ownerID, attackerID, flags);
        if (rollIntent.isInterrupted) return;

        DamageIntent counterDamage = CombatCalculator.BuildDamageIntent(ref context, rollIntent, weapon, flags);
        if (counterDamage.IsInterrupted) return;

        if (!context.isSimulation)
        {
            Unit oaAttacker = UnitRegistry.GetAvatarByBattleID(ownerID);
            AnimEventType type = (weapon == null || weapon.IsMelee()) ? AnimEventType.MeleeHit : AnimEventType.ShootArrow;

            Debug.Log($"[Retaliation_DEBUG] Frame:{Time.frameCount} | Time:{Time.time} | OwnerID:{ownerID} | TargetID:{attackerID} | RetaliationsLeft:{myState.remainingRetaliations} | WeaponID:{weaponUUID} | Flags:{flags}");
            CombatDirector.Instance.RequestCompleteAttackSequence(CombatDirector.SequenceChoice.Main, oaAttacker, 0);
        }

        DamagePipeline.ProcessDamage(ref context, ref counterDamage);
    }
}