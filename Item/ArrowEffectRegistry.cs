using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[BurstCompile]
public static class ArrowEffectRegistry
{
    public static FunctionPointer<ArrowHitEffectDelegate> RoaringThunderArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> DarknessArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> MultiTargetArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> FireArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> AcidArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> LightningArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> ColdArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> TranspositionArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> ArcaneInterferenceArrowPtr;
    public static FunctionPointer<ArrowHitEffectDelegate> AntiHealingArrowPtr;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    public static void CompilePointers()
    {
        RoaringThunderArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(RoaringThunderArrowEffect);
        DarknessArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(DarknessArrowEffect);
        MultiTargetArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(MultiTargetArrowEffect);
        FireArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(FireArrowEffect);
        AcidArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(AcidArrowEffect);
        LightningArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(LightningArrowEffect);
        ColdArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(ColdArrowEffect);
        TranspositionArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(TranspositionArrowEffect);
        ArcaneInterferenceArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(ArcaneInterferenceArrowEffect);
        AntiHealingArrowPtr = BurstCompiler.CompileFunctionPointer<ArrowHitEffectDelegate>(AntiHealingArrowEffect);
    }

    public static bool GetArrowEffectPointer(SpecialArrowType arrowType, out FunctionPointer<ArrowHitEffectDelegate> pointer)
    {
        switch (arrowType)
        {
            case SpecialArrowType.RoaringThunder:
                pointer = RoaringThunderArrowPtr;
                return true;

            case SpecialArrowType.Darkness:
                pointer = DarknessArrowPtr;
                return true;

            case SpecialArrowType.MultiTarget:
                pointer = MultiTargetArrowPtr;
                return true;

            case SpecialArrowType.Fire:
                pointer = FireArrowPtr;
                return true;

            case SpecialArrowType.Acid:
                pointer = AcidArrowPtr;
                return true;

            case SpecialArrowType.Lightning:
                pointer = LightningArrowPtr;
                return true;

            case SpecialArrowType.Cold:
                pointer = ColdArrowPtr;
                return true;

            case SpecialArrowType.Transposition:
                pointer = TranspositionArrowPtr;
                return true;

            case SpecialArrowType.ArcaneInterference:
                pointer = ArcaneInterferenceArrowPtr;
                return true;

            case SpecialArrowType.AntiHealing:
                pointer = AntiHealingArrowPtr;
                return true;

            case SpecialArrowType.None:
            default:
                pointer = default;
                return false;
        }
    }

    [BurstCompile]
    public static void RoaringThunderArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void DarknessArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void MultiTargetArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void FireArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void AcidArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void LightningArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void ColdArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void TranspositionArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void ArcaneInterferenceArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void AntiHealingArrowEffect(
        ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref DamageIntent damageIntent, ref FixedList32Bytes<float> chances)
    {
    }
}