using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static class UnitLifecycleProcessor
{
    public static bool EvaluateAndProcessDeath<T>(ref BattleState context, int unitID, ReactionPayloadType payloadType, ref T payload, in GlobalData globalData) where T : unmanaged
    {
        if (!context.IsValidBattleID(unitID)) { return false; }

        ref UnitState state = ref context.GetUnitState(unitID);

        if (state.isDead || state.currentHP > 0) return false;

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnUnitAboutToDie, payloadType, ref payload, in globalData);

        if (state.currentHP > 0)
        {
            return false;
        }

        ProcessDeath(ref context, unitID);

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnUnitDied, payloadType, ref payload, in globalData);

        return true;
    }

    public static bool EvaluateAndProcessResurrect<T>(ref BattleState context, int unitID, ReactionPayloadType payloadType, ref T payload) where T : unmanaged
    {
        if (!context.IsValidBattleID(unitID)) { return false; }

        ref UnitState state = ref context.GetUnitState(unitID);

        if (!state.isDead) return false;

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnUnitAboutToResurrect, payloadType, ref payload);

        if (state.currentHP <= 0)
        {
            return false;
        }

        ProcessRevive(ref context, unitID);

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnUnitResurrected, payloadType, ref payload);

        return true;
    }

    private static void ProcessDeath(ref BattleState context, int unitID)
    {
        ref UnitState state = ref context.GetUnitState(unitID);
        if (state.IsEmpty || state.isDead) return;

        state.isDead = true;

        Node2DDynamicState node = context.GetDynamicState(state.gridX, state.gridY);
        node.occupyingUnitID = -1;
        context.SetDynamicState(state.gridX, state.gridY, node);

        if (context.isSimulation) return;

        CombatLogExtractor.ExtractAndQueueUnitLifecycleLog(ref context, unitID, "UnitLifecycleVerbKnockDown");
    }

    private static void ProcessRevive(ref BattleState context, int unitID)
    {
        ref UnitState state = ref context.GetUnitState(unitID);
        if (state.IsEmpty || !state.isDead) return;

        state.isDead = false;

        GridPositionProcessor.UpdateLogicalPosition(ref context, state.battleID, state.gridX, state.gridY);
        TurnLifecycleProcessor.InsertUnitIntoActiveQueue(ref context, state.battleID);

        if (context.isSimulation) return;

        CombatLogExtractor.ExtractAndQueueUnitLifecycleLog(ref context, unitID, "UnitLifecycleRevive");

        UnityEngine.Debug.LogWarning($"💀 执行复活处理：生者ID {unitID}");
    }

    public static bool ExecuteUnit<T>(ref BattleState context, int targetID, ReactionPayloadType payloadType, ref T payload) where T : unmanaged
    {
        if (!context.IsValidBattleID(targetID)) return false;

        ref UnitState state = ref context.GetUnitState(targetID);

        if (state.isDead) return false;

        int previousHP = state.currentHP;
        state.currentHP = 0;

        context.MarkUnitDirty(targetID);

        ProcessDeath(ref context, targetID);

        if (!context.isSimulation)
        {
            DispatchExecuteVisuals(payloadType, targetID, previousHP, ref payload);
        }

        return true;
    }

    [BurstDiscard]
    private static void DispatchExecuteVisuals<T>(ReactionPayloadType payloadType, int targetID, int previousHP, ref T payload) where T : unmanaged
    {
        if (payloadType == ReactionPayloadType.PushIntent)
        {
            if (payload is PushIntent pushIntent)
            {
                DamageIntent intent = new DamageIntent(
                    pushIntent.PusherID,
                    targetID,
                    DamageSourceFlags.Push | DamageSourceFlags.Environment,
                    0,
                    pushIntent.PusherID
                );

                intent.AddFlatDamage(DamageType.TrueDamage, previousHP);
                intent.IsLethal = true;

                CombatDirector.Instance.RequestGroupHitSequence(
    CombatDirector.SequenceChoice.Main,
    new List<DamageIntent> { intent }
);
            }
        }
    }

    public static bool ReviveUnit<T>(
ref BattleState context,
int targetID,
int targetHPValue,
bool isPercentage, ReactionPayloadType payloadType,
ref T payload,
in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB) where T : unmanaged
    {
        if (!context.IsValidBattleID(targetID)) return false;

        ref UnitState state = ref context.GetUnitState(targetID);

        if (!state.isDead) return false;

        int maxHP = StatQueryPipeline.GetStat(ref context, in unitFactMap, targetID, StatQueryPhase.MaxHP, in itemDB);

        int finalTargetHP = targetHPValue;
        if (isPercentage)
        {
            float percentage = math.clamp(targetHPValue, 0, 100) / 100f;
            finalTargetHP = (int)math.round(maxHP * percentage);
        }

        state.currentHP = math.clamp(finalTargetHP, 1, maxHP);

        context.MarkUnitDirty(targetID);

        return EvaluateAndProcessResurrect(ref context, targetID, payloadType, ref payload);
    }

    public static bool ReviveUnit(
ref BattleState context,
int targetID,
int targetHPValue,
bool isPercentage,
in NativeHashMap<int, UnitFactData> unitFactMap,
in SharedItemDB itemDB)
    {
        int dummyPayload = 0;
        return ReviveUnit(
            ref context,
            targetID,
            targetHPValue,
            isPercentage,
            ReactionPayloadType.None,
            ref dummyPayload,
            in unitFactMap,
            in itemDB);
    }

    public static void ReviveDeadPlayerPartyMembers()
    {
        foreach (int globalID in GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs)
        {
            Unit unit = UnitRegistry.GetAvatar(globalID);
            int battleID = unit.GetStateRef().battleID;

            ref BattleState battleState = ref TurnManager.Instance.RealBattleState;

            List<HealIntent> intents = new List<HealIntent>();

            if (battleState.IsValidBattleID(battleID) && battleState.GetUnitState(battleID).isDead)
            {
                ReviveUnit(
    ref battleState,
    battleID,
    1,
    false, in UnitFactRegistry.GlobalFactDataMap,
    in RuntimeItemManager.ItemDB);

                HealIntent intent = new HealIntent(0, battleID, HealSourceFlags.None);

                intent.AddFlatHeal(1);
                intent.IsReviving = true;
                intent.FinalHealAmount = 1;
                intents.Add(intent);
            }

            if (intents.Count > 0)
            {
                Debug.LogError($"发现 {intents.Count} 个需要复活的玩家单位，正在请求治疗序列以触发相关反应...");
                CombatDirector.Instance.RequestGroupHealSequence(CombatDirector.SequenceChoice.Main, intents);
            }
        }
    }
}