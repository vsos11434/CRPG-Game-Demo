using System.Collections.Generic;
using System.Diagnostics;
using Unity.Collections;
using Debug = UnityEngine.Debug;

public static class CombatDebugLogger
{
    private const string PREFIX = "<b><color=#FF55FF>[Combat Tracker]</color></b> ";

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void LogAOEScan(int sourceID, int centerX, int centerY, int radius, FixedList512Bytes<int> affectedIDs)
    {
        string ids = "";
        for (int i = 0; i < affectedIDs.Length; i++) ids += affectedIDs[i] + ", ";

        Debug.Log($"{PREFIX} 💥 <b>AOE扫描</b> | 来源ID:{sourceID} | 爆点:({centerX},{centerY}) | 半径:{radius} | 抓取到 {affectedIDs.Length} 个目标: [{ids}]");
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void LogIntentCreated(DamageIntent intent)
    {
        Debug.Log($"{PREFIX} 📝 <b>生成意图</b> | 目标ID:{intent.TargetID} | 来源Flags:{intent.SourceFlags} | 包含 {intent.DiceRecipes.Length} 个伤害配方");
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void LogPipelineIntake(List<DamageIntent> intents)
    {
        if (intents == null || intents.Count == 0) return;
        Debug.Log($"{PREFIX} 🚚 <b>管线接收</b> | 收到批处理请求，共计 {intents.Count} 份伤害意图。");
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void LogPipelineTargetInvalid(int targetID, string reason)
    {
        Debug.LogWarning($"{PREFIX} 🚫 <b>意图废弃</b> | 目标ID:{targetID} 被管线拦截。原因: {reason}");
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void LogDamageApplied(int targetID, int totalDamage, int remainingHP, bool isDead)
    {
        string deathTag = isDead ? "<color=red><b>[致死]</b></color>" : "";
        Debug.Log($"{PREFIX} 🩸 <b>扣血落地</b> | 目标ID:{targetID} | 扣除血量:{totalDamage} | 剩余血量:{remainingHP} {deathTag}");
    }
}