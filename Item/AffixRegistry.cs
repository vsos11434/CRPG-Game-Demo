using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public static class AffixRegistry
{
    public static Dictionary<int, AffixDefinition> AffixPool;

    public static NativeHashMap<int, AffixModifier> affixModifierMap;
    public static NativeHashMap<int, AffixInstance> affixInstanceMap;

    public static void Initialize()
    {
        bool hasManagedPool = AffixPool != null;
        bool hasUnmanagedMap = affixInstanceMap.IsCreated;

        if (hasManagedPool && hasUnmanagedMap) return;

        if (hasManagedPool || hasUnmanagedMap)
        {
            Dispose();
        }

        AffixPool = new Dictionary<int, AffixDefinition>();

        AffixDefinition[] affixes = Resources.LoadAll<AffixDefinition>("Affixes");
        foreach (var affix in affixes)
        {
            if (!AffixPool.ContainsKey(affix.affixID))
            {
                AffixPool.Add(affix.affixID, affix);
            }
            else
            {
                Debug.LogError($"[词缀注册表] 发现重复的 AffixID: {affix.affixID}");
            }
        }

        AffixModifierDefinition[] modifiers = Resources.LoadAll<AffixModifierDefinition>("AffixModifiers");
        affixModifierMap = new NativeHashMap<int, AffixModifier>(modifiers.Length, Allocator.Persistent);
        affixInstanceMap = new NativeHashMap<int, AffixInstance>(affixes.Length, Allocator.Persistent);

        foreach (var modDef in modifiers)
        {
            if (affixModifierMap.ContainsKey(modDef.modifierID))
            {
                Debug.LogError($"[词缀注册表] 发现重复的 ModifierID: {modDef.modifierID}");
                continue;
            }

            AffixModifier unmanagedMod = new AffixModifier
            {
                Type = modDef.AffixModType
            };

            switch (modDef.AffixModType)
            {
                case AffixModType.GrantFact:
                    unmanagedMod.grantUnitFactID = modDef.grantUnitFactID;
                    break;

                case AffixModType.StatQuery:
                    unmanagedMod.statSub = modDef.statSubscription;
                    var statFunc = modDef.GetStatQueryDelegate();
                    if (statFunc != null) unmanagedMod.onStatQueryFunc = BurstCompiler.CompileFunctionPointer<StatQueryDelegate>(statFunc);
                    break;

                case AffixModType.Reaction:
                    unmanagedMod.reactionSub = modDef.reactionSubscription;
                    var reactionFunc = modDef.GetReactionsDelegate();
                    if (reactionFunc != null) unmanagedMod.checkReactionsFunc = BurstCompiler.CompileFunctionPointer<CheckReactionsDelegate>(reactionFunc);
                    break;

                case AffixModType.DamageIntercept:
                    var dmgFunc = modDef.GetDamageInterceptDelegate();
                    if (dmgFunc != null) unmanagedMod.onDamageInterceptFunc = BurstCompiler.CompileFunctionPointer<DamageInterceptDelegate>(dmgFunc);
                    break;

                case AffixModType.RollIntercept:
                    var rollFunc = modDef.GetRollInterceptDelegate();
                    if (rollFunc != null) unmanagedMod.onRollInterceptFunc = BurstCompiler.CompileFunctionPointer<RollInterceptDelegate>(rollFunc);
                    break;

                case AffixModType.HealIntercept:
                    var healFunc = modDef.GetHealInterceptDelegate();
                    if (healFunc != null) unmanagedMod.onHealInterceptFunc = BurstCompiler.CompileFunctionPointer<HealInterceptDelegate>(healFunc);
                    break;
            }

            affixModifierMap.Add(modDef.modifierID, unmanagedMod);
        }

        foreach (var affix in affixes)
        {
            if (affixInstanceMap.ContainsKey(affix.affixID))
            {
                Debug.LogError($"[词缀注册表] 发现重复的 AffixID: {affix.affixID}");
                continue;
            }
            AffixInstance instance = new AffixInstance(affix, Allocator.Persistent);

            affixInstanceMap.Add(affix.affixID, instance);
        }

        Debug.Log($"【系统】词缀注册表初始化完成！加载了 {AffixPool.Count} 个包装盒，烘焙了 {affixModifierMap.Count} 个底层修饰器。");
    }

    public static void Dispose()
    {
        Debug.LogWarning("<color=red>【抓鬼】谁动了我的词缀库？！看下面堆栈追踪：</color>\n" + StackTraceUtility.ExtractStackTrace());

        if (affixModifierMap.IsCreated) affixModifierMap.Dispose();

        if (affixInstanceMap.IsCreated)
        {
            foreach (var kvp in affixInstanceMap)
            {
                kvp.Value.Dispose();
            }

            affixInstanceMap.Dispose();
        }

        AffixPool?.Clear();
        AffixPool = null;
    }
}