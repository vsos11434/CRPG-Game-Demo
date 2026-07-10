using System;
using static Constants.BattleConfig;

public static class BattleStateUtility
{
    public static void RebuildAllStatsAndRefillResources(ref BattleState battleState)
    {
        int triggerUnitID = -1;
        for (int i = 0; i < MaxUnits; i++)
        {
            if (!battleState.unitStates[i].IsEmpty && !battleState.unitStates[i].isDead)
            {
                triggerUnitID = battleState.unitStates[i].battleID;
                break;
            }
        }

        if (triggerUnitID == -1) return;

        foreach (StatQueryPhase phase in Enum.GetValues(typeof(StatQueryPhase)))
        {
            if (phase == StatQueryPhase.None) continue;

            StatQueryPipeline.GetStat(ref battleState, triggerUnitID, phase);
        }

        for (int i = 0; i < battleState.unitStates.Length; i++)
        {
            ref UnitState uState = ref battleState.GetUnitStateByRawIndex(i);

            if (uState.IsEmpty || uState.isDead) continue;

            uState.currentHP = uState.statsCache.maxHP;
            uState.currentMovePoints = uState.statsCache.maxMovePoints;
            uState.actionPoints = uState.statsCache.maxActionPoints;
            uState.bonusActionPoints = uState.statsCache.maxBonusActionPoints;
            uState.remainingRetaliations = uState.statsCache.RetaliationsPerRound;
        }
    }
}