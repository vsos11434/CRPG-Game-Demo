using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[BurstCompile]
public static class RollPipeline
{
    public static void ProcessStandardRoll(ref BattleState battleState, RollIntent intent)
    {
        ProcessStandardRoll(ref battleState, ref intent, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);
    }

    public static void ProcessStandardRoll(ref BattleState battleState, ref RollIntent intent, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in itemDB,
            in SurfaceRegistry.SurfaceLookup,
            in unitFactMap,
            in SpellRegistry.BakedSpellData
        );

        ProcessStandardRoll(ref battleState, ref intent, in globalData);
    }

    public static void ProcessStandardRoll(ref BattleState battleState, ref RollIntent intent, in GlobalData globalData)
    {
        RollContext context = new RollContext();

        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        context.Initialize(Allocator.Temp, ref intent);

        try
        {
            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollIntentCreated, ReactionPayloadType.RollIntent, ref intent, in globalData);

            RulesEngine.GatherRollModifiers(ref battleState, context, in itemDB, in unitFactMap);

            context.Modifiers.Sort();

            bool advantageResolved = false;
            float percentBonus = 0f;

            foreach (var mod in context.Modifiers)
            {
                if (mod.Phase > RollPhase.AdvantageCalculation && !advantageResolved)
                {
                    ResolveDice(ref intent);
                    advantageResolved = true;
                }

                ApplyModifier(ref intent, mod, ref percentBonus);
            }

            if (percentBonus != 0f)
            {
                intent.PrecisionScoreCache *= (1f + percentBonus);
            }

            if (!advantageResolved)
            {
                ResolveDice(ref intent);
            }

            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollResultPreApply, ReactionPayloadType.RollIntent, ref intent, in globalData);

            if (battleState.isSimulation)
            {
            }
        }
        finally
        {
            context.Dispose();
        }
    }

    public static void ProcessContestedRoll(ref BattleState battleState, ref RollIntent intentA, ref RollIntent intentB, in GlobalData globalData)
    {
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        RollContext ctxA = new RollContext();
        RollContext ctxB = new RollContext();

        ctxA.Initialize(Allocator.Temp, ref intentA);
        ctxB.Initialize(Allocator.Temp, ref intentB);

        try
        {
            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollIntentCreated, ReactionPayloadType.RollIntent, ref intentA, in globalData);
            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollIntentCreated, ReactionPayloadType.RollIntent, ref intentB, in globalData);

            RulesEngine.GatherRollModifiers(ref battleState, ctxA, in itemDB, in unitFactMap);
            RulesEngine.GatherRollModifiers(ref battleState, ctxB, in itemDB, in unitFactMap);

            ctxA.Modifiers.Sort();
            ctxB.Modifiers.Sort();

            float percentBonusA = 0f;
            float percentBonusB = 0f;

            RunPipelineUpToPhase(ref intentA, ref ctxA, RollPhase.NormalBonus, ref percentBonusA);
            RunPipelineUpToPhase(ref intentB, ref ctxB, RollPhase.NormalBonus, ref percentBonusB);

            intentA.TargetDC = Mathf.FloorToInt(intentB.PrecisionScoreCache);
            intentB.TargetDC = Mathf.FloorToInt(intentA.PrecisionScoreCache);

            RunPipelinePhase(ref intentA, ref ctxA, RollPhase.PreliminaryResult, ref percentBonusA);
            RunPipelinePhase(ref intentB, ref ctxB, RollPhase.PreliminaryResult, ref percentBonusB);

            if (percentBonusA != 0f) intentA.PrecisionScoreCache *= (1f + percentBonusA);
            if (percentBonusB != 0f) intentB.PrecisionScoreCache *= (1f + percentBonusB);

            intentA.TargetDC = intentB.FinalTotalScore;
            intentB.TargetDC = intentA.FinalTotalScore;

            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollResultPreApply, ReactionPayloadType.RollIntent, ref intentA, in globalData);
            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollResultPreApply, ReactionPayloadType.RollIntent, ref intentB, in globalData);
        }
        finally
        {
            ctxA.Dispose();
            ctxB.Dispose();
        }
    }

    private static void RunPipelineUpToPhase(ref RollIntent intent, ref RollContext context, RollPhase maxPhase, ref float percentBonus)
    {
        bool advantageResolved = false;

        foreach (var mod in context.Modifiers)
        {
            if (mod.Phase > maxPhase) break;
            if (mod.Phase > RollPhase.AdvantageCalculation && !advantageResolved)
            {
                ResolveDice(ref intent);
                advantageResolved = true;
            }

            ApplyModifier(ref intent, mod, ref percentBonus);
        }

        if (maxPhase >= RollPhase.AdvantageCalculation && !advantageResolved)
        {
            ResolveDice(ref intent);
        }
    }

    private static void RunPipelinePhase(ref RollIntent intent, ref RollContext context, RollPhase targetPhase, ref float percentBonus)
    {
        foreach (var mod in context.Modifiers)
        {
            if (mod.Phase == targetPhase)
            {
                ApplyModifier(ref intent, mod, ref percentBonus);
            }
            else if (mod.Phase > targetPhase)
            {
                break;
            }
        }
    }

    private static void ResolveDice(ref RollIntent intent)
    {
        if (intent.IsDiceReplaced) return;

        float rawResult;
        if (intent.InjectedRollResult.HasValue)
        {
            rawResult = intent.InjectedRollResult.Value;
        }
        else if (intent.InjectedRollResults.Length > 0)
        {
            return;
        }
        else
        {
            rawResult = Dice.Roll(intent.Formula, false);
        }

        intent.NaturalRollFloat = rawResult;
        intent.PrecisionScoreCache += rawResult;
    }

    private static void ApplyModifier(ref RollIntent intent, RollModifier mod, ref float percentBonus)
    {
        switch (mod.Phase)
        {
            case RollPhase.DiceReplacement:
                intent.NaturalRollFloat = mod.Value; intent.IsDiceReplaced = true;
                intent.RollHistory.Add(Mathf.RoundToInt(mod.Value));
                intent.PrecisionScoreCache += mod.Value; break;

            case RollPhase.AdvantageCalculation:
                intent.Formula.Advantage += Mathf.RoundToInt(mod.Value);
                break;

            case RollPhase.CritSuccessThreshold:
                intent.CritSuccessThreshold = Mathf.Min(intent.CritSuccessThreshold, Mathf.RoundToInt(mod.Value));
                break;

            case RollPhase.CritFailThreshold:
                intent.CritFailThreshold = Mathf.Max(intent.CritFailThreshold, Mathf.RoundToInt(mod.Value));
                break;

            case RollPhase.NormalBonus:
            case RollPhase.PreliminaryResult:
                if (mod.OpType == OperationType.Add)
                    intent.PrecisionScoreCache += mod.Value;
                else if (mod.OpType == OperationType.Multiply)
                    intent.PrecisionScoreCache *= mod.Value;
                else if (mod.OpType == OperationType.Override)
                    intent.PrecisionScoreCache = mod.Value;
                else if (mod.OpType == OperationType.PercentAdd)
                    percentBonus += mod.Value;
                break;
        }

        Debug.Log($"<color=yellow>[命中检定修饰]</color> [{mod.OpType}] 生效！阶段:{mod.Phase} | 裸骰:{intent.NaturalRoll} | 当前总分:{intent.PrecisionScoreCache}");
    }
}