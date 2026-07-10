using System.Text;
using Unity.Burst;
using UnityEngine;

public static class HealProbe
{
    private static bool _enableLog = true;

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [BurstDiscard]
    public static void LogPhase1_Gateway(int depth, HealIntent intent)
    {
#if !BURST_COMPILER
        if (!_enableLog) return;
        Debug.Log($"<color=#00FFFF>[HealProbe|Depth:{depth}] 1. 意图进入</color> | 来源:{intent.SourceID} -> 目标:{intent.TargetID} | 基础治疗:{intent.BaseHealAmount}");
#endif
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [BurstDiscard]
    public static void LogPhase2_ModifiersGathered(HealIntent intent, HealContext context)
    {
#if !BURST_COMPILER
        if (!_enableLog) return;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<color=#FFA500>[HealProbe] 2. 修饰器组装完成 (共 {context.Modifiers.Length} 个)</color> | 目标:{intent.TargetID}");
        for (int i = 0; i < context.Modifiers.Length; i++)
        {
            var mod = context.Modifiers[i];
            sb.AppendLine($"   [{i}] Phase:{mod.Phase} | Op:{mod.OpType} | Value:{mod.Value}");
        }
        Debug.Log(sb.ToString());
#endif
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [BurstDiscard]
    public static void LogPhase3_MathCollapsed(int depth, HealIntent intent, float cachedVal, float percentVal)
    {
#if !BURST_COMPILER
        if (!_enableLog) return;
        string vetoStatus = intent.IsVetoed ? "<color=red>[已否决(Veto)]</color>" : "<color=green>[通过]</color>";
        Debug.Log($"<color=#FF69B4>[HealProbe|Depth:{depth}] 3. 算盘结算完毕</color> {vetoStatus} | 缓存池结算前:{cachedVal} | 最终百分比加成:{percentVal * 100}% | <b>最终注入量:{intent.FinalHealAmount}</b>");
#endif
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [BurstDiscard]
    public static void LogPhase4_HPApplied(HealIntent intent, int oldHp, int rawNewHp, int maxHp, int finalHp)
    {
#if !BURST_COMPILER
        if (!_enableLog) return;
        int actualHeal = finalHp - oldHp;
        string overflowWarning = (rawNewHp > maxHp) ? $" <color=yellow>(溢出 {rawNewHp - maxHp} 点被截断)</color>" : "";
        Debug.Log($"<color=#32CD32>[HealProbe] 4. 生命注入执行</color> | 目标:{intent.TargetID} | HP: {oldHp} -> {finalHp} | 实际恢复: <b>{actualHeal}</b> / {intent.FinalHealAmount} {overflowWarning}\n-----------------------------------------");
#endif
    }
}