using System;
using UnityEngine;

public static class StatModifierProcessor
{
    public static int GetModifier(ref BattleState state, int unitID, StatType statType)
    {
        StatQueryPhase phase = MapToQueryPhase(statType);
        return GetModifier(ref state, unitID, phase);
    }

    public static int GetModifier(ref BattleState state, int unitID, StatQueryPhase phase)
    {
        int finalStatValue = StatQueryPipeline.GetStat(ref state, unitID, phase);

        return CalculateModifier(finalStatValue);
    }

    public static int CalculateModifier(int statValue)
    {
        return Mathf.FloorToInt((statValue - 10) / 2f);
    }

    private static StatQueryPhase MapToQueryPhase(StatType statType)
    {
        switch (statType)
        {
            case StatType.Strength: return StatQueryPhase.Strength;
            case StatType.Dexterity: return StatQueryPhase.Dexterity;
            case StatType.Constitution: return StatQueryPhase.Constitution;
            case StatType.Spirit: return StatQueryPhase.Spirit;
            case StatType.Charisma: return StatQueryPhase.Charisma;
            default:
                throw new ArgumentOutOfRangeException(nameof(statType), statType, null);
        }
    }
}