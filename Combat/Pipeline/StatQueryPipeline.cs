using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public struct StatMathTracker
{
    public float BaseValue;
    public float FlatBonus;
    public float PercentBonus;
    public float OverrideValue;

    public int GetFinalResult()
    {
        if (OverrideValue >= 0f) return Mathf.FloorToInt(OverrideValue);
        return Mathf.FloorToInt((BaseValue + FlatBonus) * (1f + PercentBonus));
    }
}

public static class StatQueryPipeline
{
    [Obsolete]
    public static int GetStat(ref BattleState state, int unitID, StatQueryPhase phase)
    {
        return GetStat(ref state, in UnitFactRegistry.GlobalFactDataMap, unitID, phase, in RuntimeItemManager.ItemDB);
    }

    [BurstCompile]
    public static int GetStat(ref BattleState state, in NativeHashMap<int, UnitFactData> factMap, int unitID, StatQueryPhase phase, in SharedItemDB itemDB)
    {
        int phaseMask = (int)phase;

        if ((state.globalStatDirtyMask & phaseMask) != 0)
        {
            state.globalStatDirtyMask &= ~phaseMask;

            RebuildPhaseForAll(ref state, in factMap, phase, in itemDB, phaseMask);
        }

        ref UnitState unit = ref state.GetUnitState(unitID);
        if (Unsafe.IsNullRef(ref unit) || unit.IsEmpty)
        {
            return 0;
        }
        return ExtractStatFromCache(in unit.statsCache, phase);
    }

    public static int GetModifier(ref BattleState state, in NativeHashMap<int, UnitFactData> unitFactMap, int battleID, StatType statType, in SharedItemDB itemDB)
    {
        StatQueryPhase phase = MapToQueryPhase(statType);
        return GetModifier(ref state, in unitFactMap, battleID, phase, in itemDB);
    }

    public static int GetModifier(ref BattleState state, in NativeHashMap<int, UnitFactData> unitFactMap, int battleID, StatQueryPhase phase, in SharedItemDB itemDB)
    {
        int finalStatValue = GetStat(ref state, in unitFactMap, battleID, phase, in itemDB);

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

    public static int GetStatReadOnly(in BattleState state, int unitID, StatQueryPhase phase)
    {
        if ((state.globalStatDirtyMask & (int)phase) != 0) throw new Exception("脏标记未清空！");

        ref readonly UnitState unit = ref state.GetUnitStateReadOnly(unitID);
        if (unit.IsEmpty) return 0;
        return ExtractStatFromCache(in unit.statsCache, phase);
    }

    private static void RebuildPhaseForAll(ref BattleState state, in NativeHashMap<int, UnitFactData> factMap, StatQueryPhase phase, in SharedItemDB itemDB, int phaseMask)
    {
        for (int i = 0; i < state.unitStates.Length; i++)
        {
            ref UnitState unit = ref state.GetUnitStateByRawIndex(i);
            if (unit.IsEmpty || unit.isDead) continue;

            float baseStat = CalculateBaseOrDerivedStat(ref state, in factMap, unit.battleID, phase, itemDB);
            WriteStatToCache(ref unit.statsCache, phase, Mathf.FloorToInt(baseStat));
        }

        int registryIndex = BitMath.GetTrailingZeroCount((uint)phaseMask);
        if (registryIndex >= 32) return;

        ref NativeList<FactAddress> registry = ref GetStatRegistry(ref state, phase);

        for (int i = 0; i < registry.Length; i++)
        {
            FactAddress address = registry[i];
            ref UnitState unit = ref state.GetUnitState(address.unitID);

            if (unit.IsEmpty || unit.isDead) continue;

            UnitFactInstance instance = unit.activeConditions[address.factIndex];
            if (!instance.IsEmpty)
            {
                if (factMap.TryGetValue(instance.unitFactID, out var unmanagedData))
                {
                    StatMathTracker tracker = new StatMathTracker();

                    tracker.BaseValue = ExtractStatFromCache(in unit.statsCache, phase);

                    tracker.OverrideValue = -1f;

                    if (unmanagedData.onStatQueryFunc.IsCreated)
                    {
                        unmanagedData.onStatQueryFunc.Invoke(ref state, address.unitID, ref tracker);
                    }

                    WriteStatToCache(ref unit.statsCache, phase, tracker.GetFinalResult());
                }
            }
        }
    }

    private static float CalculateBaseOrDerivedStat(ref BattleState state, in NativeHashMap<int, UnitFactData> factMap, int unitID, StatQueryPhase phase, in SharedItemDB itemDB)
    {
        ref UnitState unitState = ref state.GetUnitState(unitID);

        switch (phase)
        {
            case StatQueryPhase.Strength: return unitState.baseStats.strength;
            case StatQueryPhase.Dexterity: return unitState.baseStats.dexterity;
            case StatQueryPhase.Constitution: return unitState.baseStats.constitution;
            case StatQueryPhase.Spirit: return unitState.baseStats.spirit;
            case StatQueryPhase.Charisma: return unitState.baseStats.charisma;
            case StatQueryPhase.ArmorClass:
                return CombatCalculator.CalculateArmorClass(ref state, unitID, in factMap, in itemDB);

            case StatQueryPhase.MaxHP: return unitState.baseStats.maxHP;
            case StatQueryPhase.MaxMovePoints: return unitState.baseStats.maxMovePoints;
            case StatQueryPhase.MaxActionPoints: return unitState.baseStats.maxActionPoints;
            case StatQueryPhase.MaxBonusActionPoints: return unitState.baseStats.maxBonusActionPoints;
            case StatQueryPhase.RetaliationsPerRound: return unitState.baseStats.RetaliationsPerRound;

            case StatQueryPhase.MaxJumpRange:
                int currentStr = GetStat(ref state, in factMap, unitID, StatQueryPhase.Strength, in itemDB);
                int strMod = Mathf.FloorToInt((currentStr - 10) / 2f);
                return Mathf.Max(1f, 3f + strMod);

            case StatQueryPhase.MaxThrowRange:
                int strForThrow = GetStat(ref state, in factMap, unitID, StatQueryPhase.Strength, in itemDB);
                int strModThrow = Mathf.FloorToInt((strForThrow - 10) / 2f);
                return Mathf.Max(1f, 3f + strModThrow);

            default: return 0f;
        }
    }

    private static void WriteStatToCache(ref StatCache cache, StatQueryPhase phase, int finalValue)
    {
        switch (phase)
        {
            case StatQueryPhase.Strength: cache.strength = finalValue; break;
            case StatQueryPhase.Dexterity: cache.dexterity = finalValue; break;
            case StatQueryPhase.Constitution: cache.constitution = finalValue; break;
            case StatQueryPhase.Spirit: cache.spirit = finalValue; break;
            case StatQueryPhase.Charisma: cache.charisma = finalValue; break;
            case StatQueryPhase.ArmorClass: cache.armorClass = finalValue; break;
            case StatQueryPhase.MaxHP: cache.maxHP = finalValue; break;
            case StatQueryPhase.MaxMovePoints: cache.maxMovePoints = finalValue; break;
            case StatQueryPhase.MaxActionPoints: cache.maxActionPoints = finalValue; break;
            case StatQueryPhase.MaxBonusActionPoints: cache.maxBonusActionPoints = finalValue; break;
            case StatQueryPhase.MaxJumpRange: cache.maxJumpRange = finalValue; break;
            case StatQueryPhase.MaxThrowRange: cache.maxThrowRange = finalValue; break;
            case StatQueryPhase.RetaliationsPerRound: cache.RetaliationsPerRound = finalValue; break;
        }
    }

    private static int ExtractStatFromCache(in StatCache cache, StatQueryPhase phase)
    {
        switch (phase)
        {
            case StatQueryPhase.Strength: return cache.strength;
            case StatQueryPhase.Dexterity: return cache.dexterity;
            case StatQueryPhase.Constitution: return cache.constitution;
            case StatQueryPhase.Spirit: return cache.spirit;
            case StatQueryPhase.Charisma: return cache.charisma;
            case StatQueryPhase.ArmorClass: return cache.armorClass;
            case StatQueryPhase.MaxHP: return cache.maxHP;
            case StatQueryPhase.MaxMovePoints: return cache.maxMovePoints;
            case StatQueryPhase.MaxActionPoints: return cache.maxActionPoints;
            case StatQueryPhase.MaxBonusActionPoints: return cache.maxBonusActionPoints;
            case StatQueryPhase.MaxJumpRange: return cache.maxJumpRange;
            case StatQueryPhase.MaxThrowRange: return cache.maxThrowRange;
            case StatQueryPhase.RetaliationsPerRound: return cache.RetaliationsPerRound;
            default: return 0;
        }
    }

    public static ref NativeList<FactAddress> GetStatRegistry(ref BattleState state, StatQueryPhase phase)
    {
        switch (phase)
        {
            case StatQueryPhase.MaxHP: return ref state.MaxHPQueryRegistry;
            case StatQueryPhase.MaxMovePoints: return ref state.MaxMovePointsQueryRegistry;
            case StatQueryPhase.ArmorClass: return ref state.ArmorClassQueryRegistry;
            case StatQueryPhase.Strength: return ref state.StrengthQueryRegistry;
            case StatQueryPhase.Dexterity: return ref state.DexterityQueryRegistry;
            case StatQueryPhase.Constitution: return ref state.ConstitutionQueryRegistry;
            case StatQueryPhase.Spirit: return ref state.SpiritQueryRegistry;
            case StatQueryPhase.Charisma: return ref state.CharismaQueryRegistry;
            case StatQueryPhase.MaxJumpRange: return ref state.MaxJumpRangeQueryRegistry;
            case StatQueryPhase.MaxThrowRange: return ref state.MaxThrowRangeQueryRegistry;
            case StatQueryPhase.MaxActionPoints: return ref state.MaxActionPointsQueryRegistry;
            case StatQueryPhase.MaxBonusActionPoints: return ref state.MaxBonusActionPointsQueryRegistry;
            case StatQueryPhase.RetaliationsPerRound: return ref state.RetaliationsPerRoundQueryRegistry;
            default: throw new System.Exception($"未定义的 StatQueryPhase: {phase}");
        }
    }
}