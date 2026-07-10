using CombatLogSystem;
using System;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using static CombatDirector;

public static class CombatLogExtractor
{
    [BurstDiscard]
    public static void ExtractAndQueueActionLog(
        ref BattleState state,
        in ActionPayload payload,
        in RollIntent rollIntent,
        in DamageIntent damageIntent,
        int parentHistoryID = -1)
    {
        if (state.isSimulation) return;

        int exactTargetID = ExtractTargetIDFromIntent(in rollIntent, in damageIntent);

        ActionLogDTO logDTO = new ActionLogDTO(
sourceUnitID: payload.SourceUnitID,
targetUnitID: state.IsValidBattleID(exactTargetID) ? exactTargetID : payload.SourceUnitID,
actionID: payload.ActionID,
uUID: payload.ItemUUID
);

        logDTO.ParentHistoryID = parentHistoryID;
        RollTooltipData rollData = new RollTooltipData(rollIntent);
        logDTO.RollDetails.Add(rollData);

        if (state.IsValidBattleID(damageIntent.TargetID))
        {
            DamageTooltipData dmgData = new DamageTooltipData(damageIntent);

            for (int d = 0; d < DamageTypeUtility.ValidTypeCount; d++)
            {
                DamageType type = DamageTypeUtility.AllValidTypes[d];
                int amt = damageIntent.FinalDamageBundle.Damages[d];
                if (amt > 0)
                {
                    dmgData.DamageBreakdown[type] = amt;
                }
            }

            logDTO.DamageDetails.Add(dmgData);
        }

        int newHistoryID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);

        if (parentHistoryID <= 0)
        {
            CombatLogEntryDTO parentLog = CombatLogHistorySystem.Instance.GetLogEntry(parentHistoryID);
            if (parentLog != null) parentLog.ChildHistoryIDs.Add(newHistoryID);

            if (CombatDirector.Instance != null)
                CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newHistoryID);
        }
        else
        {
            if (CombatDirector.Instance != null && newHistoryID != -1)
                CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newHistoryID);
        }
    }

    [BurstDiscard]
    public static void ExtractAndQueueMultiTargetActionLog(
ref BattleState state,
in ActionPayload actionPayload,
in NativeArray<RollIntent> rollIntents,
in NativeArray<DamageIntent> damageIntents)
    {
        if (state.isSimulation) return;

        if (rollIntents.Length != damageIntents.Length)
        {
            Debug.LogError("RollIntents 和 DamageIntents 数量不匹配！");
            return;
        }

        if (rollIntents.Length == 1 && damageIntents.Length == 1)
        {
            ExtractAndQueueActionLog(ref state, in actionPayload, rollIntents[0], damageIntents[0]);
            return;
        }

        ActionLogDTO headerDTO = new ActionLogDTO(
    sourceUnitID: actionPayload.SourceUnitID,
    actionID: actionPayload.ActionID,
    uUID: actionPayload.ItemUUID
);

        int parentID = CombatLogHistorySystem.Instance.RegisterLog(headerDTO);
        if (parentID == -1) return;

        for (int i = 0; i < damageIntents.Length; i++)
        {
            var dmgIntent = damageIntents[i];

            if (!state.IsValidBattleID(dmgIntent.TargetID)) continue;

            ActionLogDTO entryDTO = new ActionLogDTO(
                sourceUnitID: actionPayload.SourceUnitID,
                targetUnitID: dmgIntent.TargetID,
                actionID: actionPayload.ActionID,
                uUID: actionPayload.ItemUUID
            );

            entryDTO.ParentHistoryID = parentID;

            if (i < rollIntents.Length)
            {
                RollIntent rollIntent = rollIntents[i];
                entryDTO.RollDetails.Add(new RollTooltipData(rollIntent));
            }

            DamageTooltipData dmgData = new DamageTooltipData(dmgIntent);

            for (int d = 0; d < DamageTypeUtility.ValidTypeCount; d++)
            {
                DamageType type = DamageTypeUtility.AllValidTypes[d];
                int amt = dmgIntent.FinalDamageBundle.Damages[d];
                if (amt > 0) dmgData.DamageBreakdown[type] = amt;
            }
            entryDTO.DamageDetails.Add(dmgData);

            int childID = CombatLogHistorySystem.Instance.RegisterLog(entryDTO);
            headerDTO.ChildHistoryIDs.Add(childID);
        }

        if (CombatDirector.Instance != null)
        {
            CombatDirector.Instance.RequestPrintLogSequence(SequenceChoice.Main, parentID);
            foreach (int childID in headerDTO.ChildHistoryIDs)
            {
                CombatDirector.Instance.RequestPrintLogSequence(SequenceChoice.Main, childID);
            }
        }
    }

    public static int ExtractAndQueueSimpleActionLog(ref BattleState state, in ActionPayload payload)
    {
        if (state.isSimulation) return -1;

        ActionLogDTO logDTO = new ActionLogDTO(
            sourceUnitID: payload.SourceUnitID,
            actionID: payload.ActionID,
            uUID: payload.ItemUUID
                );

        int newID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);
        if (CombatDirector.Instance != null && newID != -1)
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newID);

        return newID;
    }

    public static void ExtractAndQueueStateChangeLog(ref BattleState state, int targetID, int unitFactID, bool isAdded)
    {
        if (state.isSimulation) return;

        StateChangeLogDTO logDTO = new StateChangeLogDTO(targetID, unitFactID, isAdded);

        int newID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);
        if (CombatDirector.Instance != null && newID != -1)
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newID);
    }

    [BurstDiscard]
    public static void ExtractAndQueueHealLog(
    ref BattleState state,
    in ActionPayload payload,
    in HealIntent healIntent)
    {
        if (state.isSimulation) return;

        ActionLogDTO logDTO = new(payload.SourceUnitID, payload.ActionID, payload.ItemUUID, healIntent.TargetID);

        HealTooltipData healData = new HealTooltipData(
    totalHeal: healIntent.FinalHealAmount,
    isVetoed: healIntent.IsVetoed,
    isRevive: healIntent.IsReviving
);

        logDTO.HealDetails.Add(healData);

        int newHistoryID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);
        if (CombatDirector.Instance != null && newHistoryID != -1)
        {
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newHistoryID);
        }
    }

    [BurstDiscard]
    public static void ExtractAndQueuePushLog(
        ref BattleState state,
        in ActionPayload payload,
        in PushIntent pushIntent)
    {
        if (state.isSimulation) return;

        ActionLogDTO parentDTO = new ActionLogDTO(
    sourceUnitID: payload.SourceUnitID,
    actionID: payload.ActionID,
    uUID: payload.ItemUUID,
    targetUnitID: pushIntent.VictimID,
    isSuccess: pushIntent.IsSuccess
);

        if (pushIntent.PusherRollIntent.Type == RollType.ContestedCheck)
        {
            RollTooltipData rollData = new RollTooltipData(
                rollType: RollType.ContestedCheck,
                naturalRoll: pushIntent.PusherRollIntent.NaturalRollFloat,
                finalScore: pushIntent.PusherRollIntent.PrecisionScoreCache,
                targetDC: pushIntent.VictimRollIntent.FinalTotalScore, isCritSuccess: false, isCritFail: false);
            parentDTO.RollDetails.Add(rollData);
        }

        int parentID = CombatLogHistorySystem.Instance.RegisterLog(parentDTO);
        if (CombatDirector.Instance != null && parentID != -1)
        {
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, parentID);
        }

        if (pushIntent.IsSuccess && pushIntent.ConsequenceDamages.IsCreated)
        {
            for (int i = 0; i < pushIntent.ConsequenceDamages.Length; i++)
            {
                DamageIntent dmgIntent = pushIntent.ConsequenceDamages[i];

                int damageSourceID = dmgIntent.DirectSourceID > 0 ? dmgIntent.DirectSourceID : -1;

                ActionPayload childPayload = new ActionPayload
                {
                    SourceUnitID = damageSourceID,
                    ActionID = ActionID.None
                };

                ExtractAndQueueActionLog(ref state, in childPayload, default, in dmgIntent, parentID);
            }
        }
    }

    [BurstDiscard]
    public static void ExtractAndQueueTurnPhaseLog(ref BattleState state, string phaseType, int unitID = -1)
    {
        if (state.isSimulation) return;

        Enum.TryParse(phaseType, true, out TurnLifecyclePhase parsedPhase);

        TurnPhaseLogDTO logDTO = new TurnPhaseLogDTO(unitID, state.currentRoundIndex, parsedPhase);

        int newID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);
        if (CombatDirector.Instance != null && newID != -1)
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newID);
    }

    [BurstDiscard]
    public static void ExtractAndQueueUnitLifecycleLog(ref BattleState state, int unitID, string verbKey)
    {
        if (state.isSimulation) return;

        UnitLifecycleLogDTO logDTO = new UnitLifecycleLogDTO(unitID, verbKey);

        int newID = CombatLogHistorySystem.Instance.RegisterLog(logDTO);
        if (CombatDirector.Instance != null && newID != -1)
            CombatDirector.Instance.RequestPrintLogSequence(CombatDirector.SequenceChoice.Main, newID);
    }

    private static int ExtractTargetIDFromIntent(in RollIntent rollIntent, in DamageIntent damageIntent)
    {
        int exactTargetID = -1;

        if (damageIntent.TargetID > 0)
        {
            exactTargetID = damageIntent.TargetID;
        }
        else if (rollIntent.RollerID > 0)
        {
            switch (rollIntent.Type)
            {
                case RollType.AttackRoll:
                    exactTargetID = rollIntent.Payload.Attack.DefenderID;
                    break;

                case RollType.SavingThrow:
                    exactTargetID = rollIntent.Payload.SavingThrow.CasterID; break;
                case RollType.ContestedCheck:
                    exactTargetID = rollIntent.Payload.Contested.OpponentID;
                    break;
            }
        }

        return exactTargetID;
    }
}