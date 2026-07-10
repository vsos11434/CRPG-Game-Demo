using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using static DamageContext;

[BurstCompile]
public static class DamagePipeline
{
    private const int MAX_PIPELINE_DEPTH = 3;

    [ThreadStatic]
    private static List<DamageIntent> s_backdoorList;

    [Obsolete]
    public static void ProcessDamage(ref BattleState battleState, ref DamageIntent intent)
    {
        using (NativeList<DamageIntent> nativeIntents = new NativeList<DamageIntent>(1, Allocator.Temp))
        {
            nativeIntents.Add(intent);
            ProcessDamage(ref battleState, nativeIntents, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);
            intent = nativeIntents[0];
        }
    }

    [Obsolete]
    public static void ProcessDamage(ref BattleState battleState, ref DamageIntent intent, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        using (NativeList<DamageIntent> nativeIntents = new NativeList<DamageIntent>(1, Allocator.Temp))
        {
            nativeIntents.Add(intent);
            ProcessDamage(ref battleState, nativeIntents, in unitFactMap, in itemDB);
            intent = nativeIntents[0];
        }
    }

    [Obsolete]
    public static void ProcessDamage(ref BattleState battleState, NativeList<DamageIntent> intents, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in itemDB,
            in SurfaceRegistry.SurfaceLookup,
            in unitFactMap,
            in SpellRegistry.BakedSpellData
        );

        ProcessDamage(ref battleState, intents, in globalData);
    }

    public static void ProcessDamage(ref BattleState battleState, ref DamageIntent intent, in GlobalData globalData)
    {
        using (NativeList<DamageIntent> nativeIntents = new NativeList<DamageIntent>(1, Allocator.Temp))
        {
            nativeIntents.Add(intent);

            ProcessDamage(ref battleState, nativeIntents, in globalData);

            intent = nativeIntents[0];
        }
    }

    public static void ProcessDamage(ref BattleState battleState, NativeList<DamageIntent> intents, in GlobalData globalData)
    {
        if (intents.Length == 0) return;

        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly NativeArray<SurfaceData> surfaceLookup = ref globalData.SurfaceLookup;
        ref readonly NativeHashMap<int, SpellData> bakedSpellData = ref globalData.BakedSpellData;

        if (battleState.damagePipelineDepth >= MAX_PIPELINE_DEPTH)
        {
            Debug.LogError("[DamagePipeline] 触发无限递归嵌套！已强制终止。请检查 UnitFact 的互相触发配置！");
            throw new InvalidOperationException("Damage Pipeline Recursive Overflow");
        }

        battleState.damagePipelineDepth++;

        NativeList<int> validIndices = new NativeList<int>(intents.Length, Allocator.Temp);

        try
        {
            DamageIntent firstIntent = intents[0];
            bool isSimulation = battleState.isSimulation;

            for (int i = 0; i < intents.Length; i++)
            {
                DamageIntent intent = intents[i];

                if (!IsTargetValid(ref battleState, ref intent)) continue;

                DamageContext context = new DamageContext();
                context.Initialize(Allocator.Temp, ref intent);

                try
                {
                    RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnDamageIntentCreated, ReactionPayloadType.DamageIntent, ref intent, in globalData);

                    RulesEngine.GatherDamageModifiers(ref battleState, context, in itemDB, in unitFactMap);
                    context.Modifiers.Sort();

                    CalculateIntentMath(ref intent, ref context);

                    RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnDamagePreApply, ReactionPayloadType.DamageIntent, ref intent, in globalData);
                }
                finally
                {
                    context.Dispose();
                }

                intents[i] = intent;
            }

            for (int i = 0; i < intents.Length; i++)
            {
                DamageIntent intent = intents[i];
                if (!IsTargetValid(ref battleState, ref intent)) continue;

                ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);
                int finalTotalDamage = intent.FinalDamageBundle.GetTotalDamage();

                if (!intent.IsFullyVetoed && !intent.IsEvaded && finalTotalDamage > 0)
                {
                    targetState.currentHP = Mathf.Max(0, targetState.currentHP - finalTotalDamage);
                    battleState.MarkUnitDirty(intent.TargetID);
                }

                validIndices.Add(i);
            }

            if (!isSimulation)
            {
                DispatchToDirector(isSimulation, intents, validIndices);
            }

            for (int i = 0; i < intents.Length; i++)
            {
                DamageIntent intent = intents[i];
                if (!IsTargetValid(ref battleState, ref intent)) continue;

                ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);

                if (targetState.currentHP <= 0 && !targetState.isDead)
                {
                    bool actuallyDied = UnitLifecycleProcessor.EvaluateAndProcessDeath(ref battleState, targetState.battleID, ReactionPayloadType.DamageIntent, ref intent, in globalData);
                    if (actuallyDied)
                    {
                        intent.IsLethal = true;
                    }
                }
                intents[i] = intent;
            }

            for (int i = 0; i < intents.Length; i++)
            {
                DamageIntent intent = intents[i];
                if (!IsTargetValid(ref battleState, ref intent)) continue;

                RulesEngine.ProcessReactions(
                    ref battleState,
                    ReactionPhase.OnDamagePostApply,
                    ReactionPayloadType.DamageIntent,
                    ref intent, in globalData);
                intents[i] = intent;
            }

            if (!isSimulation)
            {
                SyncLethalStateToDirector(isSimulation, intents, validIndices);
            }
        }
        finally
        {
            battleState.damagePipelineDepth--;
        }
    }

    [BurstDiscard]
    private static void DispatchToDirector(bool isSimulation, NativeList<DamageIntent> intents, NativeList<int> validIndices)
    {
        if (isSimulation) return;

        s_backdoorList = new List<DamageIntent>(validIndices.Length);
        for (int i = 0; i < validIndices.Length; i++)
        {
            s_backdoorList.Add(intents[validIndices[i]]);
        }

        CombatDirector.Instance.RequestGroupHitSequence(CombatDirector.SequenceChoice.Main, s_backdoorList);
    }

    [BurstDiscard]
    private static void SyncLethalStateToDirector(bool isSimulation, NativeList<DamageIntent> intents, NativeList<int> validIndices)
    {
        if (isSimulation || s_backdoorList == null) return;

        var shadow = Unsafe.As<List<DamageIntent>, ListShadow<DamageIntent>>(ref s_backdoorList);

        DamageIntent[] internalArray = shadow.items;

        for (int i = 0; i < validIndices.Length; i++)
        {
            int originalIndex = validIndices[i];

            internalArray[i] = intents[originalIndex];
        }

        s_backdoorList = null;
    }

    private static unsafe void CalculateIntentMath(ref DamageIntent intent, ref DamageContext context)
    {
        bool diceResolved = false;

        float* precisionCache = stackalloc float[DamageTypeUtility.ValidTypeCount];
        float* percentCache = stackalloc float[DamageTypeUtility.ValidTypeCount];

        UnsafeUtility.MemClear(percentCache, sizeof(float) * DamageTypeUtility.ValidTypeCount);
        UnsafeUtility.MemClear(precisionCache, sizeof(float) * DamageTypeUtility.ValidTypeCount);

        foreach (DamageModifier mod in context.Modifiers)
        {
            if (mod.Phase > DamagePhase.TypeConversion && !diceResolved)
            {
                InitPrecisionCache(ref intent, precisionCache);
                ResolveDiceRolls(ref intent, precisionCache);
                diceResolved = true;
            }

            if (diceResolved)
                ApplyModifierMath(precisionCache, percentCache, mod, ref intent);
            else
                ApplyDiceModifier(ref intent, mod);
        }

        if (!diceResolved)
        {
            InitPrecisionCache(ref intent, precisionCache);
            ResolveDiceRolls(ref intent, precisionCache);
        }

        FinalizeDamageResults(ref intent, precisionCache, percentCache);
    }

    private static unsafe void FinalizeDamageResults(ref DamageIntent intent, float* precisionCache, float* percentCache)
    {
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            if (percentCache[i] != 0f) precisionCache[i] *= (1f + percentCache[i]);
        }

        intent.FinalDamageBundle.Clear();
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType dt = DamageTypeUtility.AllValidTypes[i];
            if (!intent.FinalDamageBundle.IsTypeVetoed(dt))
            {
                int finalVal = intent.IsGlance ? Mathf.FloorToInt(precisionCache[i] / 2) : Mathf.RoundToInt(precisionCache[i]);
                if (finalVal > 0) intent.FinalDamageBundle.SetDamage(dt, finalVal);
            }
        }
    }

    private static bool IsTargetValid(ref BattleState battleState, ref DamageIntent intent)
    {
        if (intent.TargetID <= 0) return false;
        ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);
        if (Unsafe.IsNullRef(ref targetState)) return false;
        return !targetState.IsEmpty && !targetState.isDead;
    }

    private static unsafe void InitPrecisionCache(ref DamageIntent intent, float* cache)
    {
        UnsafeUtility.MemClear(cache, sizeof(float) * DamageTypeUtility.ValidTypeCount);

        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType dt = DamageTypeUtility.AllValidTypes[i];
            int idx = DamageTypeUtility.TypeToIndex(dt);

            if (idx >= 0 && !intent.BaseDamageBundle.IsTypeVetoed(dt))
            {
                cache[i] = intent.BaseDamageBundle.Damages[idx];
            }
        }
    }

    private static unsafe void ResolveDiceRolls(ref DamageIntent intent, float* cache)
    {
        for (int j = 0; j < intent.DiceRecipes.Length; j++)
        {
            var recipe = intent.DiceRecipes[j];
            float rawResult = Dice.Roll(recipe.Formula);

            for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
            {
                DamageType dt = DamageTypeUtility.AllValidTypes[i];
                if ((recipe.Type & dt) != 0)
                {
                    cache[i] += rawResult;
                }
            }
        }
    }

    private static unsafe void ApplyModifierMath(float* cache, float* percentCache, DamageModifier mod, ref DamageIntent intent)
    {
        if (mod.OpType == OperationType.Veto)
        {
            intent.FinalDamageBundle.VetoDamageType(mod.TargetDamageType);
            for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
            {
                if ((mod.TargetDamageType & DamageTypeUtility.AllValidTypes[i]) != 0) cache[i] = 0f;
            }

            intent.AuditTrail.Add(new DamageAuditRecord { FactIndex = mod.FactIndex, Op = mod.OpType, Value = 0 });
            return;
        }

        if (mod.OpType == OperationType.PercentAdd)
        {
            bool applied = false;
            for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
            {
                DamageType dt = DamageTypeUtility.AllValidTypes[i];
                if ((dt & mod.TargetDamageType) != 0 && cache[i] > 0)
                {
                    percentCache[i] += mod.Value;
                    applied = true;
                }
            }

            if (applied)
                intent.AuditTrail.Add(new DamageAuditRecord { FactIndex = mod.FactIndex, Op = mod.OpType, Value = mod.Value });
            return;
        }

        bool hasMatchedAny = false;

        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType dt = DamageTypeUtility.AllValidTypes[i];
            if ((dt & mod.TargetDamageType) != 0 && cache[i] > 0)
            {
                hasMatchedAny = true;
                cache[i] = CalculateSingleType(cache[i], ref mod);
            }
        }

        if (!hasMatchedAny && (mod.OpType == OperationType.Add || mod.OpType == OperationType.Override))
        {
            for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
            {
                DamageType dt = DamageTypeUtility.AllValidTypes[i];
                if ((mod.TargetDamageType & dt) != 0)
                {
                    hasMatchedAny = true;
                    cache[i] = CalculateSingleType(cache[i], ref mod);
                    cache[i] = Mathf.Max(0f, cache[i]);
                }
            }
        }

        if (hasMatchedAny)
            intent.AuditTrail.Add(new DamageAuditRecord { FactIndex = mod.FactIndex, Op = mod.OpType, Value = mod.Value });
    }

    private static float CalculateSingleType(float currentVal, ref DamageModifier mod)
    {
        switch (mod.OpType)
        {
            case OperationType.Add: return Mathf.Max(0f, currentVal + mod.Value);
            case OperationType.Multiply: return Mathf.Max(0f, currentVal * mod.Value);
            case OperationType.Override: return Mathf.Max(0f, mod.Value);
            default:
                Debug.LogWarning("怎么跑到这里来了？");
                return currentVal;
        }
    }

    private static void ApplyDiceModifier(ref DamageIntent intent, DamageModifier mod)
    {
        if (mod.OpType == OperationType.Veto)
        {
            for (int i = intent.DiceRecipes.Length - 1; i >= 0; i--)
            {
                if ((intent.DiceRecipes[i].Type & mod.TargetDamageType) != 0)
                {
                    intent.DiceRecipes.RemoveAt(i);
                }
            }
            return;
        }

        switch (mod.Phase)
        {
            case DamagePhase.BaseRollAndAdvantage:
                for (int i = 0; i < intent.DiceRecipes.Length; i++)
                {
                    var recipe = intent.DiceRecipes[i];
                    if ((recipe.Type & mod.TargetDamageType) != 0)
                    {
                        recipe.Formula.Advantage += mod.Formula.Advantage;
                        intent.DiceRecipes[i] = recipe;
                    }
                }
                break;

            case DamagePhase.ExtraDamageDice:
                if (mod.Formula.Count > 0 && mod.Formula.Sides > 0)
                {
                    intent.AddBaseDice(mod.DamageType, mod.Formula);
                }
                break;

            case DamagePhase.TypeConversion:
                for (int i = 0; i < intent.DiceRecipes.Length; i++)
                {
                    var recipe = intent.DiceRecipes[i];
                    if ((recipe.Type & mod.TargetDamageType) != 0)
                    {
                        recipe.Type = mod.DamageType;
                        intent.DiceRecipes[i] = recipe;
                    }
                }
                break;
        }
    }

    internal class ListShadow<T>
    {
        public T[] items;
    }
}