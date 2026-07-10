using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public static class UnitFactRegistry
{
    private static Dictionary<int, UnitFactDefinition> registry;

    public static NativeHashMap<int, UnitFactData> GlobalFactDataMap;

    public static void Initialize()
    {
        bool hasManaged = registry != null;
        bool hasUnmanaged = GlobalFactDataMap.IsCreated;

        if (hasManaged && hasUnmanaged) return;
        if (hasUnmanaged)
        {
            GlobalFactDataMap.Dispose();
        }

        registry = new Dictionary<int, UnitFactDefinition>();

        UnitFactDefinition[] conditions = Resources.LoadAll<UnitFactDefinition>("Conditions");

        GlobalFactDataMap = new NativeHashMap<int, UnitFactData>(conditions.Length, Allocator.Persistent);

        foreach (var def in conditions)
        {
            if (!registry.ContainsKey(def.unitFactID))
            {
                registry.Add(def.unitFactID, def);
            }
            else
            {
                Debug.LogError($"[状态注册表] 发现重复的 ConditionID: {def.unitFactID}，请检查配置！");
                continue;
            }

            var unmanagedData = new UnitFactData
            {
                unitFactID = def.unitFactID,
                defaultTickTiming = def.defaultTickTiming,
                stackingMode = def.stackingMode,
                tacticalValueCache = def.tacticalValue,
                tags = def.tags,
            };

            if (def.Reactions != null)
            {
                foreach (var reaction in def.Reactions)
                {
                    unmanagedData.reactionSubscriptions.Add(reaction);
                }
            }

            if (def.Stats != null)
            {
                foreach (var stat in def.Stats)
                {
                    unmanagedData.statSubscriptions.Add(stat);
                }
            }

            var statDelegateFunc = def.GetStatQueryDelegate();
            if (statDelegateFunc != null)
            {
                unmanagedData.onStatQueryFunc = BurstCompiler.CompileFunctionPointer<StatQueryDelegate>(statDelegateFunc);
            }

            var reactionDelegateFunc = def.GetReactionsDelegate();
            if (reactionDelegateFunc != null)
            {
                unmanagedData.checkReactionsFunc = BurstCompiler.CompileFunctionPointer<CheckReactionsDelegate>(reactionDelegateFunc);
            }

            var damageInterceptDelegateFunc = def.GetDamageInterceptDelegate();
            if (damageInterceptDelegateFunc != null)
            {
                unmanagedData.onDamageInterceptFunc = BurstCompiler.CompileFunctionPointer<DamageInterceptDelegate>(damageInterceptDelegateFunc);
            }

            var rollInterceptDelegateFunc = def.GetRollInterceptDelegate();
            if (rollInterceptDelegateFunc != null)
            {
                unmanagedData.onRollInterceptFunc = BurstCompiler.CompileFunctionPointer<RollInterceptDelegate>(rollInterceptDelegateFunc);
            }

            var healInterceptDelegateFunc = def.GetHealInterceptDelegate();
            if (healInterceptDelegateFunc != null)
            {
                unmanagedData.onHealInterceptFunc = BurstCompiler.CompileFunctionPointer<HealInterceptDelegate>(healInterceptDelegateFunc);
            }

            GlobalFactDataMap.Add(def.unitFactID, unmanagedData);
        }

        Debug.Log($"【系统】状态注册表初始化完成，共加载了 {registry.Count} 个状态，并成功烘焙至非托管内存。");
    }

    public static void Dispose()
    {
        if (GlobalFactDataMap.IsCreated)
        {
            GlobalFactDataMap.Dispose();
        }
        registry?.Clear();
        registry = null;
    }

    public static UnitFactDefinition GetUnitFactDefinition(int conditionID)
    {
        if (registry != null && registry.TryGetValue(conditionID, out var def))
        {
            return def;
        }
        Debug.LogWarning($"[状态注册表] 找不到状态 ID: {conditionID}");
        return null;
    }

    public static float GetConditionTacticalValue(int conditionID)
    {
        UnitFactDefinition def = GetUnitFactDefinition(conditionID);
        if (def != null)
        {
            return def.tacticalValue;
        }
        return 0f;
    }
}