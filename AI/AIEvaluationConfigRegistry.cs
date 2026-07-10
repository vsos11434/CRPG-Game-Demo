using Unity.Collections;
using UnityEngine;

public static class AIEvaluationConfigRegistry
{
    public static NativeHashMap<int, AIEvaluationConfig> AIConfigMap;

    public static void Initialize()
    {
        if (!AIConfigMap.IsCreated)
        {
            AIConfigMap = new NativeHashMap<int, AIEvaluationConfig>(2, Allocator.Persistent);
        }
        else
        {
            AIConfigMap.Clear();
        }

        AIEvaluationConfigSO[] configs = Resources.LoadAll<AIEvaluationConfigSO>("AIEvaluationConfigs");
        foreach (var config in configs)
        {
            if (!AIConfigMap.ContainsKey(config.configID))
            {
                AIConfigMap.Add(config.configID, new AIEvaluationConfig(
                    config.configID,
                    config.scorePerHP,
                    config.scorePerStatMod,
                    config.scorePerAP,
                    config.scorePerBAP,
                    config.scorePerMP,
                    config.multiplierForPotentialTurn
                    ));
            }
            else
            {
                Debug.LogError($"[AIEvaluation注册表] 发现重复的 AffixID: {config.configID}");
            }
        }
    }

    public static void RegisterConfig(AIEvaluationConfig config)
    {
        if (!AIConfigMap.ContainsKey(config.configID))
        {
            AIConfigMap.Add(config.configID, config);
        }
        else
        {
            Debug.LogWarning($"AIEvaluationConfig with ID {config.configID} is already registered. Skipping.");
        }
    }

    public static AIEvaluationConfig GetConfig(int configID)
    {
        if (AIConfigMap.TryGetValue(configID, out AIEvaluationConfig config))
        {
            return config;
        }
        else
        {
            Debug.LogError($"AIEvaluationConfig with ID {configID} not found. Returning default config.");
            return default;
        }
    }

    public static void Dispose()
    {
        if (AIConfigMap.IsCreated)
        {
            AIConfigMap.Dispose();
        }
    }
}