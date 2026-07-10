using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using static DamagePipeline;

public static class HealPipeline
{
    private const int MAX_PIPELINE_DEPTH = 3;

    [ThreadStatic]
    private static List<HealIntent> s_backdoorList;

    public static void ProcessHeal(ref BattleState battleState, ref HealIntent intent)
    {
        ProcessHeal(ref battleState, ref intent, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);
    }

    public static void ProcessHeal(ref BattleState battleState, ref HealIntent intent, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        using (NativeList<HealIntent> nativeIntents = new NativeList<HealIntent>(1, Allocator.Temp))
        {
            nativeIntents.Add(intent);
            ProcessHeal(ref battleState, nativeIntents, in unitFactMap, in itemDB);
            intent = nativeIntents[0];
        }
    }

    public static void ProcessHeal(ref BattleState battleState, List<HealIntent> intents)
    {
        if (intents == null || intents.Count == 0) return;

        using (NativeList<HealIntent> nativeIntents = new NativeList<HealIntent>(intents.Count, Allocator.Temp))
        {
            for (int i = 0; i < intents.Count; i++)
            {
                nativeIntents.Add(intents[i]);
            }

            ProcessHeal(ref battleState, nativeIntents, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);

            for (int i = 0; i < intents.Count; i++)
            {
                intents[i] = nativeIntents[i];
            }
        }
    }

    [BurstCompile]
    public static void ProcessHeal(ref BattleState battleState, NativeList<HealIntent> intents, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        if (intents.Length == 0) return;

        if (battleState.healPipelineDepth >= MAX_PIPELINE_DEPTH)
        {
            Debug.LogWarning("[回血管线] 触发了过深的递归计算，强制终止防死锁！");
            return;
        }
        battleState.healPipelineDepth++;

        NativeList<int> validIndices = new NativeList<int>(intents.Length, Allocator.Temp);

        try
        {
            HealIntent firstIntent = intents[0];
            bool isSimulation = battleState.isSimulation;

            for (int i = 0; i < intents.Length; i++)
            {
                HealIntent intent = intents[i];

                if (!IsTargetValid(ref battleState, ref intent)) continue;

                HealContext context = new HealContext();
                context.Initialize(Allocator.Temp, ref intent);

                try
                {
                    RulesEngine.GatherHealModifiers(ref battleState, context, in itemDB, in unitFactMap);
                    context.Modifiers.Sort();

                    if (!isSimulation)
                    {
                        HealProbe.LogPhase2_ModifiersGathered(intent, context);
                    }

                    CalculateIntentMath(ref intent, ref context);
                }
                finally
                {
                    context.Dispose();
                }

                intents[i] = intent;
            }

            for (int i = 0; i < intents.Length; i++)
            {
                HealIntent intent = intents[i];
                if (!IsTargetValid(ref battleState, ref intent)) continue;

                validIndices.Add(i);

                if (intent.IsVetoed || intent.FinalHealAmount <= 0) continue;

                ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);

                int maxHP = StatQueryPipeline.GetStat(ref battleState, in unitFactMap, intent.TargetID, StatQueryPhase.MaxHP, in itemDB);

                int oldHP = targetState.currentHP;
                int rawNewHP = oldHP + intent.FinalHealAmount;

                targetState.currentHP = Mathf.Clamp(rawNewHP, 0, maxHP);

                battleState.MarkUnitDirty(intent.TargetID);

                if (!isSimulation)
                {
                    HealProbe.LogPhase4_HPApplied(intent, oldHP, rawNewHP, maxHP, targetState.currentHP);
                }
            }

            if (!isSimulation)
            {
                ProcessHealLog(ref battleState, intents, firstIntent);

                DispatchToDirector(isSimulation, intents, validIndices);
            }

            for (int i = 0; i < intents.Length; i++)
            {
                HealIntent intent = intents[i];
                if (!IsTargetValid(ref battleState, ref intent)) continue;

                ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);

                if (targetState.isDead && targetState.currentHP > 0)
                {
                    intent.IsReviving = UnitLifecycleProcessor.EvaluateAndProcessResurrect(ref battleState, intent.TargetID, ReactionPayloadType.HealIntent, ref intent);
                    intents[i] = intent;
                }
            }

            if (!isSimulation)
            {
                SyncStateToDirector(isSimulation, intents, validIndices);
            }
        }
        finally
        {
            battleState.healPipelineDepth--;
            validIndices.Dispose();
        }
    }

    [BurstDiscard]
    private static void DispatchToDirector(bool isSimulation, NativeList<HealIntent> intents, NativeList<int> validIndices)
    {
        if (isSimulation) return;

        s_backdoorList = new List<HealIntent>(validIndices.Length);
        for (int i = 0; i < validIndices.Length; i++)
        {
            s_backdoorList.Add(intents[validIndices[i]]);
        }

        CombatDirector.Instance.RequestGroupHealSequence(CombatDirector.SequenceChoice.Main, s_backdoorList);
    }

    [BurstDiscard]
    private static void SyncStateToDirector(bool isSimulation, NativeList<HealIntent> intents, NativeList<int> validIndices)
    {
        if (isSimulation || s_backdoorList == null) return;

        var shadow = Unsafe.As<List<HealIntent>, ListShadow<HealIntent>>(ref s_backdoorList);
        HealIntent[] internalArray = shadow.items;

        for (int i = 0; i < validIndices.Length; i++)
        {
            int originalIndex = validIndices[i];

            internalArray[i] = intents[originalIndex];
        }

        s_backdoorList = null;
    }

    private static void CalculateIntentMath(ref HealIntent intent, ref HealContext context)
    {
        bool diceResolved = false;

        float currentHeal = 0f;
        float currentPercent = 0f;

        foreach (HealModifier mod in context.Modifiers)
        {
            if (mod.Phase > HealPhase.ExtraDice && !diceResolved)
            {
                currentHeal = intent.BaseHealAmount; ResolveDiceRolls(ref intent, ref currentHeal);
                diceResolved = true;
            }

            if (diceResolved)
            {
                ApplyModifierMath(mod, ref currentHeal, ref currentPercent, ref intent);
            }
            else
            {
                ApplyDiceModifier(ref intent, mod);
            }
        }

        if (!diceResolved)
        {
            currentHeal = intent.BaseHealAmount;
            ResolveDiceRolls(ref intent, ref currentHeal);
        }

        if (currentPercent != 0f)
        {
            currentHeal *= (1f + currentPercent);
        }

        if (!intent.IsVetoed)
        {
            int finalHealValue = Mathf.Max(0, Mathf.RoundToInt(currentHeal));
            intent.FinalHealAmount = finalHealValue;
        }
        else
        {
            intent.FinalHealAmount = 0;
        }
    }

    private static void ResolveDiceRolls(ref HealIntent intent, ref float currentHeal)
    {
        for (int i = 0; i < intent.DiceRecipes.Length; i++)
        {
            float rawResult = Dice.Roll(intent.DiceRecipes[i]);
            currentHeal += rawResult;
        }
    }

    private static void ApplyModifierMath(HealModifier mod, ref float currentHeal, ref float currentPercent, ref HealIntent intent)
    {
        if (mod.OpType == OperationType.Veto)
        {
            intent.VetoHeal();
            currentHeal = 0f;
            return;
        }

        if (mod.OpType == OperationType.PercentAdd)
        {
            currentPercent += mod.Value;
            return;
        }

        switch (mod.OpType)
        {
            case OperationType.Add:
                currentHeal += mod.Value;
                break;

            case OperationType.Multiply:
                currentHeal *= mod.Value;
                break;

            case OperationType.Override:
                currentHeal = mod.Value;
                break;
        }

        currentHeal = Mathf.Max(0f, currentHeal);
    }

    private static void ApplyDiceModifier(ref HealIntent intent, HealModifier mod)
    {
        if (mod.OpType == OperationType.Veto)
        {
            intent.DiceRecipes.Clear();
            return;
        }

        switch (mod.Phase)
        {
            case HealPhase.BaseRoll:
                for (int i = 0; i < intent.DiceRecipes.Length; i++)
                {
                    var recipe = intent.DiceRecipes[i];
                    recipe.Advantage += mod.Formula.Advantage;
                    intent.DiceRecipes[i] = recipe;
                }
                break;

            case HealPhase.ExtraDice:
                if (mod.Formula.Count > 0 && mod.Formula.Sides > 0)
                {
                    intent.AddBaseDice(mod.Formula);
                }
                break;
        }
    }

    private static bool IsTargetValid(ref BattleState battleState, ref HealIntent intent)
    {
        if (intent.TargetID <= 0) return false;

        ref UnitState targetState = ref battleState.GetUnitState(intent.TargetID);

        if (Unsafe.IsNullRef(ref targetState)) return false;

        return !targetState.IsEmpty;
    }

    [BurstDiscard]
    private static void ProcessHealLog(ref BattleState battleState, Unity.Collections.NativeList<HealIntent> intents, HealIntent firstIntent)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append($"<color=green>[回血表现层分发]</color> 来源ID: {firstIntent.SourceID} | 批处理目标数: {intents.Length}\n结算详情: ");

        for (int i = 0; i < intents.Length; i++)
        {
            HealIntent intent = intents[i];

            string targetStateStr = "有效治疗";
            if (!IsTargetValid(ref battleState, ref intent)) targetStateStr = "无效目标";
            else if (intent.IsVetoed) targetStateStr = "禁疗/免疫";

            if (battleState.IsValidBattleID(intent.TargetID))
            {
                ref UnitState state = ref battleState.GetUnitState(intent.TargetID);
                string reviveMark = (state.isDead && state.currentHP > 0) ? " <color=yellow>[预测复活]</color>" : "";
                sb.Append($"[目标{intent.TargetID}: {targetStateStr}(最终回血:{intent.FinalHealAmount}){reviveMark}]  ");
            }
        }

        Debug.Log(sb.ToString());
#endif
    }
}