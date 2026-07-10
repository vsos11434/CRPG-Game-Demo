using Unity.Collections;
using static Constants.AIEvaluationConfig;

public static class AIBoardEvaluator
{
    public static float CalculateUnitScore(ref BattleState battleState, int battleID, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB, in AIEvaluationConfig config)
    {
        if (!battleState.IsValidBattleID(battleID)) { return 0f; }

        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);

        if (unitState.IsEmpty || unitState.isDead)
            return 0f;

        float armorScore = 0f;
        armorScore += StatQueryPipeline.GetStat(ref battleState, in unitFactMap, battleID, StatQueryPhase.ArmorClass, in itemDB) * scorePerArmorClass;

        float statScore = 0f;

        statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Strength, in itemDB) * scorePerStatMod;
        statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Dexterity, in itemDB) * scorePerStatMod;
        statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Constitution, in itemDB) * scorePerStatMod;
        statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Spirit, in itemDB) * scorePerStatMod;
        statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Charisma, in itemDB) * scorePerStatMod;

        float actionScore = 0f;

        bool hasUnfinishedTurnThisRound = battleState.HasUnfinishedTurnThisRound(battleID);

        actionScore += unitState.actionPoints * scorePerAP;
        actionScore += unitState.bonusActionPoints * scorePerBAP;
        actionScore += unitState.currentMovePoints * scorePerMP;

        actionScore = hasUnfinishedTurnThisRound ? actionScore * multiplierForPotentialTurn : 0f;

        float hpScore = 0f;

        hpScore += unitState.currentHP * scorePerHP;

        int MaxHP = StatQueryPipeline.GetStat(ref battleState, in unitFactMap, battleID, StatQueryPhase.MaxHP, in itemDB);
        float hpRatio = MaxHP > 0 ? (float)unitState.currentHP / MaxHP : 0f;

        float unitFactScore = 0f;

        for (int i = 0; i < unitState.activeConditions.Length; i++)
        {
            UnitFactInstance instance = unitState.activeConditions[i];

            if (unitFactMap.TryGetValue(instance.unitFactID, out UnitFactData unitFactData))
            {
                unitFactScore += unitFactData.tacticalValueCache;
            }
        }

        return hpScore + 100;
    }

    public static void EvaluateBoard(BattleState battleState, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB, in AIEvaluationConfig config, out float playerAllianceScore, out float enemyAllianceScore)
    {
        playerAllianceScore = 0f;
        enemyAllianceScore = 0f;

        for (int i = 0; i < battleState.unitStates.Length; i++)
        {
            if (battleState.unitStates[i].IsEmpty || battleState.unitStates[i].isDead)
                continue;

            float unitScore = 0;

            if (battleState.IsUnitDirty(battleState.unitStates[i].battleID))
            {
                unitScore = CalculateUnitScore(ref battleState, battleState.unitStates[i].battleID, in unitFactMap, in itemDB, in config);

                battleState.SetUnitTacticalScore(battleState.unitStates[i].battleID, unitScore);
                battleState.MarkUnitClean(battleState.unitStates[i].battleID);
            }
            else
            {
                unitScore = battleState.GetUnitTacticalScore(battleState.unitStates[i].battleID);
            }

            if (battleState.unitStates[i].faction == UnitFaction.PlayerParty || battleState.unitStates[i].faction == UnitFaction.Ally)
            {
                playerAllianceScore += unitScore;
            }
            else if (battleState.unitStates[i].faction == UnitFaction.Enemy)
            {
                enemyAllianceScore += unitScore;
            }
        }
    }

    public static float GetAdvantageScore(BattleState battleState, UnitFaction perspective, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB, in AIEvaluationConfig config)
    {
        EvaluateBoard(battleState, in unitFactMap, in itemDB, in config, out float playerTeam, out float enemyTeam);

        if (perspective == UnitFaction.PlayerParty || perspective == UnitFaction.Ally)
        {
            return playerTeam - enemyTeam;
        }
        else if (perspective == UnitFaction.Enemy)
        {
            return enemyTeam - playerTeam;
        }

        return 0f;
    }
}