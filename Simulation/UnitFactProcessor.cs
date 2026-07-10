using System;
using Unity.Collections;
using UnityEngine;

public struct UnitFactApplyIntent
{
    public int targetUnitID;
    public int unitFactID;

    public UnitFactApplyIntent(int targetUnitID, int unitFactID)
    {
        this.targetUnitID = targetUnitID;
        this.unitFactID = unitFactID;
    }
}

public static class UnitFactProcessor
{
    public static bool HasTag(ref UnitState state, UnitFactTag targetTag)
    {
        if (state.IsEmpty || state.activeConditions == null) return false;
        for (int i = 0; i < state.activeConditions.Length; i++)
        {
            UnitFactInstance instance = state.activeConditions[i];
            if (!instance.IsEmpty && instance.Definition != null)
            {
                if (instance.Definition.tags.HasFlag(targetTag)) return true;
            }
        }
        return false;
    }

    public static bool HasTag(in UnitState state, UnitFactTag targetTag, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        if (state.IsEmpty || state.activeConditions == null) return false;
        for (int i = 0; i < state.activeConditions.Length; i++)
        {
            UnitFactInstance instance = state.activeConditions[i];
            if (unitFactMap.TryGetValue(instance.unitFactID, out UnitFactData unitFactData))
            {
                if (unitFactData.tags.HasFlag(targetTag)) return true;
            }
        }
        return false;
    }

    public static bool HasCondition(in UnitState state, int conditionID)
    {
        if (state.IsEmpty) return false;
        for (int i = 0; i < state.activeConditions.Length; i++)
        {
            if (!state.activeConditions[i].IsEmpty && state.activeConditions[i].unitFactID == conditionID) return true;
        }
        return false;
    }

    public static bool HasCondition(in UnitState state, UnitFactID unitFactID)
    {
        int conditionID = (int)unitFactID;

        if (state.IsEmpty || state.activeConditions == null) return false;
        for (int i = 0; i < state.activeConditions.Length; i++)
        {
            if (!state.activeConditions[i].IsEmpty && state.activeConditions[i].unitFactID == conditionID) return true;
        }
        return false;
    }

    [Obsolete]
    public static void AddCondition(ref BattleState context, int unitID, int unitFactID, int customDuration = -1)
    {
        AddCondition(ref context, unitID, unitFactID, in UnitFactRegistry.GlobalFactDataMap, customDuration);
    }

    [Obsolete]
    public static void AddCondition(ref BattleState context, int unitID, UnitFactID unitFactID, in NativeHashMap<int, UnitFactData> unitFactMap, int customDuration = 1)
    {
        AddCondition(ref context, unitID, (int)unitFactID, in unitFactMap, customDuration);
    }

    [Obsolete]
    public static void AddCondition(ref BattleState context, int unitID, int unitFactID, in NativeHashMap<int, UnitFactData> unitFactMap, int customDuration = 1)
    {
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in unitFactMap,
            in SpellRegistry.BakedSpellData
        );
        AddCondition(ref context, unitID, unitFactID, in globalData, customDuration);
    }

    public static void AddCondition(ref BattleState context, int unitID, int unitFactID, in GlobalData globalData, int customDuration = 1)
    {
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        if (!unitFactMap.TryGetValue(unitFactID, out UnitFactData unitFactData))
        {
            return;
        }

        if (!context.IsValidBattleID(unitID)) return;

        UnitFactApplyIntent intent = new UnitFactApplyIntent(unitID, unitFactID);

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnUnitFactPreApply, ReactionPayloadType.UnitFactApplyIntent, ref intent, in globalData);

        ref UnitState targetState = ref context.GetUnitState(unitID);
        if (targetState.IsEmpty || targetState.isDead) return;

        int finalDuration = customDuration;
        int emptySlotIndex = -1;
        int existingSlotIndex = -1;

        for (int i = 0; i < targetState.activeConditions.Length; i++)
        {
            UnitFactInstance current = targetState.activeConditions[i];

            if (current.IsEmpty)
            {
                if (emptySlotIndex == -1) emptySlotIndex = i;
            }
            else if (current.unitFactID == unitFactData.unitFactID)
            {
                existingSlotIndex = i;
                break;
            }
        }

        if (existingSlotIndex != -1)
        {
            UnitFactInstance existingInstance = targetState.activeConditions[existingSlotIndex];
            switch (unitFactData.stackingMode)
            {
                case UnitFactStackingMode.Unique: return;
                case UnitFactStackingMode.Refresh:
                    existingInstance.lifespan = Mathf.Max(existingInstance.lifespan, finalDuration);
                    targetState.activeConditions[existingSlotIndex] = existingInstance; return;
                case UnitFactStackingMode.Stack:
                    existingInstance.lifespan += finalDuration;
                    targetState.activeConditions[existingSlotIndex] = existingInstance; return;
            }
        }

        if (emptySlotIndex != -1)
        {
            UnitFactInstance newInstance = new UnitFactInstance(unitFactData.unitFactID, finalDuration);
            targetState.activeConditions[emptySlotIndex] = newInstance;

            FactAddress address = new FactAddress(unitID, emptySlotIndex);

            int statLength = unitFactData.statSubscriptions.Length;
            int reactionLength = unitFactData.reactionSubscriptions.Length;

            int maxLength = Mathf.Max(statLength, reactionLength);
            int minLength = Mathf.Min(statLength, reactionLength);

            for (int i = 0; i < maxLength; i++)
            {
                if (i < minLength)
                {
                    StatQueryPipeline.GetStatRegistry(ref context, unitFactData.statSubscriptions[i].Phase).Add(address);
                    InsertReactionSorted(ref context, unitFactData.reactionSubscriptions[i].Phase, address, unitFactData.reactionSubscriptions[i].Priority);
                    context.globalStatDirtyMask |= (int)unitFactData.statSubscriptions[i].Phase;
                }
                else if (i >= statLength)
                {
                    InsertReactionSorted(ref context, unitFactData.reactionSubscriptions[i].Phase, address, unitFactData.reactionSubscriptions[i].Priority);
                }
                else if (i >= reactionLength)
                {
                    StatQueryPipeline.GetStatRegistry(ref context, unitFactData.statSubscriptions[i].Phase).Add(address);
                    context.globalStatDirtyMask |= (int)unitFactData.statSubscriptions[i].Phase;
                }
            }

            if (unitFactData.onDamageInterceptFunc.IsCreated)
            {
                context.damageInterceptRegistry.Add(address);
            }

            if (unitFactData.onRollInterceptFunc.IsCreated)
            {
                context.rollInterceptRegistry.Add(address);
            }

            if (unitFactData.onHealInterceptFunc.IsCreated)
            {
                context.healInterceptRegistry.Add(address);
            }

            ExtractAndQueueStateChange(ref context, unitID, unitFactID, true);
        }
        else
        {
            LogOverflowWarning(unitID, unitFactData.unitFactID);
        }
    }

    [Unity.Burst.BurstDiscard]
    private static void LogOverflowWarning(int unitID, int factID)
    {
        UnityEngine.Debug.LogWarning($"<color=red>状态超载！</color> 单位 {unitID} 的状态槽位已满，无法添加 {factID}");
    }

    public static void InsertReactionSorted(ref BattleState context, ReactionPhase currentPhase, FactAddress newAddress, int newPriority)
    {
        ref NativeList<FactAddress> registry = ref RulesEngine.GetReactionRegistry(ref context, currentPhase);
        int insertIndex = 0;

        while (insertIndex < registry.Length)
        {
            FactAddress existingAddress = registry[insertIndex];
            ref UnitState existingState = ref context.GetUnitState(existingAddress.unitID);

            if (!existingState.IsEmpty)
            {
                UnitFactInstance cond = existingState.activeConditions[existingAddress.factIndex];
                if (!cond.IsEmpty && cond.Definition != null && cond.Definition.Reactions != null)
                {
                    int existingPriority = 0;
                    for (int j = 0; j < cond.Definition.Reactions.Length; j++)
                    {
                        if (cond.Definition.Reactions[j].Phase == currentPhase)
                        {
                            existingPriority = cond.Definition.Reactions[j].Priority;
                            break;
                        }
                    }

                    if (newPriority > existingPriority)
                    {
                        break;
                    }
                }
            }
            insertIndex++;
        }

        registry.Add(default);
        for (int i = registry.Length - 1; i > insertIndex; i--)
        {
            registry[i] = registry[i - 1];
        }
        registry[insertIndex] = newAddress;
    }

    public static void RemoveCondition(ref BattleState context, int unitID, int unitFactID)
    {
        ref UnitState targetState = ref context.GetUnitState(unitID);
        if (targetState.IsEmpty) return;

        for (int i = 0; i < targetState.activeConditions.Length; i++)
        {
            UnitFactInstance instance = targetState.activeConditions[i];
            if (!instance.IsEmpty && instance.unitFactID == unitFactID)
            {
                UnitFactDefinition def = instance.Definition;
                FactAddress addressToRemove = new FactAddress(unitID, i);

                if (def.statSubscriptionsObselete != StatQueryPhase.None)
                {
                    int statMask = (int)def.statSubscriptionsObselete;
                    for (int bit = 0; bit < 32; bit++)
                    {
                        int currentBit = 1 << bit;
                        if ((statMask & currentBit) != 0)
                        {
                            RemoveUnordered(ref StatQueryPipeline.GetStatRegistry(ref context, (StatQueryPhase)currentBit), addressToRemove);
                        }
                    }
                    context.globalStatDirtyMask |= statMask;
                }

                if (def.Reactions != null && def.Reactions.Length > 0)
                {
                    for (int j = 0; j < def.Reactions.Length; j++)
                    {
                        ReactionPhase phase = def.Reactions[j].Phase;
                        if (phase != ReactionPhase.None)
                        {
                            RemoveOrdered(ref RulesEngine.GetReactionRegistry(ref context, phase), addressToRemove);
                        }
                    }
                }

                if (def.interceptsDamage) RemoveUnordered(ref context.damageInterceptRegistry, addressToRemove);
                if (def.interceptsRoll) RemoveUnordered(ref context.rollInterceptRegistry, addressToRemove);

                ExtractAndQueueStateChange(ref context, unitID, unitFactID, false);

                targetState.activeConditions[i] = default;
                break;
            }
        }
    }

    public static void TickConditions(ref BattleState context, int unitID, UnitFactTickTiming currentTiming)
    {
        ref UnitState targetState = ref context.GetUnitState(unitID);
        if (targetState.IsEmpty) return;

        for (int i = targetState.activeConditions.Length - 1; i >= 0; i--)
        {
            UnitFactInstance instance = targetState.activeConditions[i];

            if (!instance.IsEmpty && instance.TickTiming.HasFlag(currentTiming))
            {
                if (instance.lifespan > 0)
                {
                    instance.lifespan--;

                    if (instance.lifespan <= 0)
                    {
                        RemoveCondition(ref context, unitID, instance.unitFactID);
                    }
                    else
                    {
                        targetState.activeConditions[i] = instance;
                    }
                }
            }
        }
    }

    private static void RemoveOrdered(ref NativeList<FactAddress> list, FactAddress target)
    {
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].Equals(target))
            {
                list.RemoveAt(i);
                return;
            }
        }
    }

    private static void RemoveUnordered(ref NativeList<FactAddress> list, FactAddress target)
    {
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].Equals(target))
            {
                list.RemoveAtSwapBack(i);
                return;
            }
        }
    }

    [Unity.Burst.BurstDiscard]
    private static void ExtractAndQueueStateChange(ref BattleState state, int targetID, int unitFactID, bool isAdded)
    {
        CombatLogExtractor.ExtractAndQueueStateChangeLog(ref state, targetID, unitFactID, isAdded);
    }
}