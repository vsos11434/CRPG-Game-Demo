using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public static class SpellRegistry
{
    private static Dictionary<int, SpellDefinition> _spellDefinitions;

    public static NativeHashMap<int, SpellData> BakedSpellData;

    private static Dictionary<SpellLogicType, FunctionPointer<SpellExecuteDelegate>> _logicPointers;

    public static void Initialize()
    {
        if (_spellDefinitions != null)
        {
            _spellDefinitions.Clear();
        }
        else
        {
            _spellDefinitions = new Dictionary<int, SpellDefinition>();
        }

        if (BakedSpellData.IsCreated)
        {
            BakedSpellData.Clear();
        }
        else
        {
            BakedSpellData = new NativeHashMap<int, SpellData>(64, Allocator.Persistent);
        }

        CompileAllPointers();

        SpellDefinition[] loadedSpells = Resources.LoadAll<SpellDefinition>("Spells");

        foreach (var spell in loadedSpells)
        {
            if (!_spellDefinitions.ContainsKey(spell.spellID))
            {
                _spellDefinitions.Add(spell.spellID, spell);

                SpellData pureData = BakeSpellToValueType(spell);
                BakedSpellData.Add(spell.spellID, pureData);

                Debug.Log($"<color=magenta>【系统】法术注册表：成功加载 [{spell.spellNameKey}] ID: {spell.spellID}</color>");
            }
            else
            {
                Debug.LogWarning($"<color=orange>【系统警告】法术注册表：发现重复的 SpellID [{spell.spellID}]! 将跳过加载 {spell.spellNameKey}。</color>");
            }
        }
    }

    private static void CompileAllPointers()
    {
        if (_logicPointers == null) _logicPointers = new Dictionary<SpellLogicType, FunctionPointer<SpellExecuteDelegate>>();
        _logicPointers.Clear();

        _logicPointers[SpellLogicType.Generic] = BurstCompiler.CompileFunctionPointer<SpellExecuteDelegate>(SpellExecuteLogics.GenericExecute);
        _logicPointers[SpellLogicType.LightningStrike] = BurstCompiler.CompileFunctionPointer<SpellExecuteDelegate>(SpellExecuteLogics.LightningStrikeExecute);
    }

    private static SpellData BakeSpellToValueType(SpellDefinition def)
    {
        SpellData data = new SpellData(
    def.spellID,
    def.castMinRange,
    def.castMaxRange,
    def.baseCooldown,
    def.needsLineOfSight,
    def.pattern,
    def.effectMinRange,
    def.effectMaxRange,
    def.effectPattern
);

        foreach (CostPair cost in def.Costs)
        {
            data.ResourceCosts.Add(cost);
        }

        if (def.effectDatas != null)
        {
            foreach (SpellEffectData effect in def.effectDatas)
            {
                data.Effects.Add(effect);
            }
        }

        if (_logicPointers.TryGetValue(def.logicType, out FunctionPointer<SpellExecuteDelegate> pointer))
        {
            data.ExecuteFunction = pointer;
        }
        else
        {
            Debug.LogError($"法术 {def.spellNameKey} 没找到对应的逻辑指针！请在 SpellRegistry 中注册。");
        }

        return data;
    }

    public static SpellData GetSpellData(int spellID, in NativeHashMap<int, SpellData> bakedSpellData)
    {
        if (bakedSpellData.TryGetValue(spellID, out SpellData data))
            return data;
        return default;
    }

    public static SpellDefinition GetSpellDefinition(int spellID)
    {
        if (_spellDefinitions.TryGetValue(spellID, out SpellDefinition def))
            return def;
        return null;
    }

    public static void Dispose()
    {
        _spellDefinitions?.Clear();

        if (BakedSpellData.IsCreated)
        {
            BakedSpellData.Dispose();
        }

        _logicPointers?.Clear();
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForPlayMode()
    {
        if (_spellDefinitions != null)
        {
            _spellDefinitions.Clear();
            _spellDefinitions = null;
        }
    }
}