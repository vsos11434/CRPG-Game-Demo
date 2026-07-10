using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

public static class TurnLifecycleProcessor
{
    public static void StartNewRound(ref BattleState state)
    {
        state.currentRoundIndex++;

        CombatLogExtractor.ExtractAndQueueTurnPhaseLog(ref state, "StartRound");

        state.activeQueueIDs.Clear();
        state.waitStackIDs.Clear();

        for (int i = 0; i < state.initiativeSortedIDs.Length; i++)
        {
            int unitID = state.initiativeSortedIDs[i];

            if (!state.IsValidBattleID(unitID)) { continue; }

            ref UnitState uState = ref state.GetUnitState(unitID);

            uState.hasWaitedThisRound = false;

            state.activeQueueIDs.Add(unitID);
            uState.remainingRetaliations = StatQueryPipeline.GetStat(ref state, unitID, StatQueryPhase.RetaliationsPerRound);
            UnitFactProcessor.TickConditions(ref state, uState.battleID, UnitFactTickTiming.OnRoundStart);
        }

        if (state.activeQueueIDs.Length == 0)
        {
            return;
        }

        ScavengeCorpses(ref state);

        AdvanceNextTurn(ref state);
    }

    public static void ScavengeCorpses(ref BattleState state)
    {
        using NativeList<int> deadUnitIDs = new NativeList<int>(Allocator.Temp);

        for (int i = 0; i < state.initiativeSortedIDs.Length; i++)
        {
            int unitID = state.initiativeSortedIDs[i];
            if (!state.IsValidBattleID(unitID)) { continue; }

            ref UnitState uState = ref state.GetUnitState(unitID);
            if (!uState.IsEmpty && uState.isDead && uState.faction == UnitFaction.Enemy)
            {
                deadUnitIDs.Add(unitID);
            }
        }

        if (deadUnitIDs.Length == 0) return;

        ProcessScavengeEffects(ref state, in deadUnitIDs);

        for (int i = 0; i < deadUnitIDs.Length; i++)
        {
            state.GetUnitState(deadUnitIDs[i]) = default;
        }
    }

    [BurstDiscard]
    private static void ProcessScavengeEffects(ref BattleState state, in NativeList<int> deadUnitIDs)
    {
        List<Unit> deadAvatars = new List<Unit>(deadUnitIDs.Length);

        for (int i = 0; i < deadUnitIDs.Length; i++)
        {
            int unitID = deadUnitIDs[i];

            ref UnitState uState = ref state.GetUnitState(unitID);

            Unit dead = UnitRegistry.GetAvatarByBattleID(unitID);
            if (dead == null) continue;

            deadAvatars.Add(dead);

            LootPool lootPool = dead.templateSO.lootPool;
            FixedList32Bytes<int> droppedItems = new FixedList32Bytes<int>();
            if (RuntimeItemManager.TryGetLootPoolState(lootPool.id, out LootPoolState lootPoolState))
            {
                if (!AffixRegistry.affixInstanceMap.IsCreated)
                {
                    Debug.LogError("<color=orange>【午夜抢救】掉落前发现词缀库被幽灵销毁了！强行当场复活！</color>");
                    AffixRegistry.Initialize();
                }

                LootGenerator.RollLoot(in lootPoolState, ref droppedItems, in RuntimeItemManager.ItemDB, in AffixRegistry.affixInstanceMap);
            }

            int flatIndex = GridPositionProcessor.GetFlatIndex(uState.gridX, uState.gridY);

            CombatEvent.TriggerCorpseCleanupRequested(flatIndex, droppedItems);
        }

        CombatDirector.Instance.RequestScavengeCorpsesSequece(
    CombatDirector.SequenceChoice.Main,
    deadAvatars
);
    }

    public static void AdvanceNextTurn(ref BattleState state)
    {
        state.currentActiveBlockIDs.Clear();
        state.unitsFinishedThisBlockIDs.Clear();
        state.currentTurnUnitID = -1;
        int leadUnitID = -1;
        UnitFaction leadFaction = UnitFaction.PlayerParty;
        UnitController leadController = UnitController.Player;

        while (state.activeQueueIDs.Length > 0)
        {
            int candidateID = state.activeQueueIDs[0];

            if (!state.IsValidBattleID(candidateID))
            {
                state.activeQueueIDs.RemoveAt(0);
                continue;
            }

            ref UnitState candidate = ref state.GetUnitState(candidateID);

            if (candidate.IsEmpty)
            {
                state.activeQueueIDs.RemoveAt(0);
                continue;
            }

            if (leadUnitID == -1)
            {
                leadUnitID = candidateID;
                leadFaction = candidate.faction;
                leadController = candidate.controller;
                state.currentActiveBlockIDs.Add(state.activeQueueIDs[0]);
                state.activeQueueIDs.RemoveAt(0);
            }
            else
            {
                bool isSameController = candidate.controller == leadController;
                ref UnitState leadState = ref state.GetUnitState(leadUnitID);
                bool isAlliedWithLead = !leadState.IsEmpty && UnitFactionUtility.AreAllies(in candidate, in leadState);

                if (isSameController && isAlliedWithLead)
                {
                    state.currentActiveBlockIDs.Add(candidateID);
                    state.activeQueueIDs.RemoveAt(0);
                }
                else
                {
                    break;
                }
            }
        }

        if (state.currentActiveBlockIDs.Length == 0)
        {
            leadUnitID = -1;
            while (state.waitStackIDs.Length > 0)
            {
                int lastIndex = state.waitStackIDs.Length - 1;
                int candidateID = state.waitStackIDs[lastIndex];
                if (!state.IsValidBattleID(candidateID))
                {
                    state.waitStackIDs.RemoveAt(lastIndex);
                    continue;
                }

                ref UnitState candidate = ref state.GetUnitState(candidateID);

                if (candidate.IsEmpty)
                {
                    state.waitStackIDs.RemoveAt(lastIndex);
                    continue;
                }

                if (leadUnitID == -1)
                {
                    leadUnitID = candidateID;
                    leadFaction = candidate.faction;
                    leadController = candidate.controller;
                    state.currentActiveBlockIDs.Add(candidateID);
                    state.waitStackIDs.RemoveAt(lastIndex);
                }
                else if (candidate.controller == leadController)
                {
                    state.currentActiveBlockIDs.Add(candidateID);
                    state.waitStackIDs.RemoveAt(lastIndex);
                }
                else
                {
                    break;
                }
            }
        }

        if (state.currentActiveBlockIDs.Length > 0)
        {
            CombatLogExtractor.ExtractAndQueueTurnPhaseLog(ref state, "ActiveBlock", state.currentActiveBlockIDs[0]);

            for (int i = 0; i < state.currentActiveBlockIDs.Length; i++)
            {
                int id = state.currentActiveBlockIDs[i];
                ref UnitState uState = ref state.GetUnitState(id);
                if (!uState.IsEmpty)
                {
                    if (!uState.hasWaitedThisRound)
                    {
                        ExecuteNormalTurnStartLogic(ref state, id);
                    }
                    else
                    {
                        ExecuteDelayedTurnStartLogic(ref state, id);
                    }
                }
            }

            SwitchFocusToNextAvailableUnitInBlock(ref state);
        }
        else
        {
            StartNewRound(ref state);
        }
    }

    public static void SwitchFocusToNextAvailableUnitInBlock(ref BattleState state)
    {
        int nextFocusID = -1;

        for (int i = 0; i < state.currentActiveBlockIDs.Length; i++)
        {
            int unitID = state.currentActiveBlockIDs[i];

            if (state.unitsFinishedThisBlockIDs.IndexOf(unitID) == -1)
            {
                if (!state.IsValidBattleID(unitID)) continue;

                ref UnitState uState = ref state.GetUnitState(unitID);

                if (!uState.IsEmpty && !uState.isDead && !UnitFactProcessor.HasTag(ref uState, UnitFactTag.Incapacitated))
                {
                    nextFocusID = unitID;
                    break;
                }
            }
        }

        if (nextFocusID != -1)
        {
            state.currentTurnUnitID = nextFocusID;
        }
        else
        {
            for (int i = 0; i < state.currentActiveBlockIDs.Length; i++)
            {
                int id = state.currentActiveBlockIDs[i];
                if (state.unitsFinishedThisBlockIDs.IndexOf(id) == -1)
                {
                    state.unitsFinishedThisBlockIDs.Add(id);
                }
            }
            state.currentTurnUnitID = -1;
            AdvanceNextTurn(ref state);
        }
    }

    public static void EndTurn(ref BattleState state, int unitID)
    {
        if (state.unitsFinishedThisBlockIDs.IndexOf(unitID) == -1)
        {
            state.unitsFinishedThisBlockIDs.Add(unitID);
        }

        if (state.IsValidBattleID(unitID))
        {
            ref UnitState uState = ref state.GetUnitState(unitID);
            if (!uState.IsEmpty)
            {
                uState.isTurnActive = false;
            }
        }

        if (state.currentTurnUnitID == unitID)
        {
            state.currentTurnUnitID = -1;
        }

        if (state.unitsFinishedThisBlockIDs.Length >= state.currentActiveBlockIDs.Length)
        {
            AdvanceNextTurn(ref state);
        }
        else if (!state.IsValidBattleID(state.currentTurnUnitID))
        {
            SwitchFocusToNextAvailableUnitInBlock(ref state);
        }
    }

    public static void WaitTurn(ref BattleState state, int unitID)
    {
        ref UnitState uState = ref state.GetUnitState(unitID);
        if (!uState.IsEmpty)
        {
            uState.hasWaitedThisRound = true;
            uState.isTurnActive = false;
        }

        state.waitStackIDs.Add(unitID);

        if (state.unitsFinishedThisBlockIDs.IndexOf(unitID) == -1)
        {
            state.unitsFinishedThisBlockIDs.Add(unitID);
        }

        if (state.currentTurnUnitID == unitID)
        {
            state.currentTurnUnitID = -1;
        }

        if (state.unitsFinishedThisBlockIDs.Length >= state.currentActiveBlockIDs.Length)
        {
            AdvanceNextTurn(ref state);
        }
        else if (state.currentTurnUnitID == -1)
        {
            SwitchFocusToNextAvailableUnitInBlock(ref state);
        }
    }

    public static bool TryManualSwitchFocus(ref BattleState state, int targetUnitID)
    {
        if (state.currentActiveBlockIDs.IndexOf(targetUnitID) == -1) return false;

        if (state.unitsFinishedThisBlockIDs.IndexOf(targetUnitID) != -1) return false;

        ref UnitState uState = ref state.GetUnitState(targetUnitID);
        if (uState.IsEmpty || uState.isDead) return false;

        state.currentTurnUnitID = targetUnitID;
        return true;
    }

    public static void ExecuteNormalTurnStartLogic(ref BattleState state, int unitID)
    {
        ref UnitState uState = ref state.GetUnitState(unitID);
        if (uState.IsEmpty || uState.isDead) return;

        uState.hasWaitedThisRound = false;
        uState.currentMovePoints = StatQueryPipeline.GetStat(ref state, unitID, StatQueryPhase.MaxMovePoints);
        uState.actionPoints = StatQueryPipeline.GetStat(ref state, unitID, StatQueryPhase.MaxActionPoints);
        uState.bonusActionPoints = StatQueryPipeline.GetStat(ref state, unitID, StatQueryPhase.MaxBonusActionPoints);
        uState.remainingRetaliations = StatQueryPipeline.GetStat(ref state, unitID, StatQueryPhase.RetaliationsPerRound);

        UnitFactProcessor.TickConditions(ref state, uState.battleID, UnitFactTickTiming.OnNormalTurnStart);

        if (uState.isDead || UnitFactProcessor.HasTag(ref uState, UnitFactTag.Incapacitated))
        {
            uState.isTurnActive = false;
            return;
        }

        uState.isTurnActive = true;
    }

    public static void ExecuteDelayedTurnStartLogic(ref BattleState state, int unitID)
    {
        ref UnitState uState = ref state.GetUnitState(unitID);
        if (uState.IsEmpty || uState.isDead) return;

        UnitFactProcessor.TickConditions(ref state, uState.battleID, UnitFactTickTiming.OnDelayedTurnStart);

        if (uState.isDead || UnitFactProcessor.HasTag(ref uState, UnitFactTag.Incapacitated))
        {
            uState.isTurnActive = false;
            return;
        }

        uState.isTurnActive = true;
    }

    private struct UnitSortData : IComparable<UnitSortData>
    {
        public int battleID;
        public int initiative;

        public int CompareTo(UnitSortData other)
        {
            return other.initiative.CompareTo(this.initiative);
        }
    }

    public static void RebuildAndSortActiveQueue(ref BattleState state)
    {
        int count = state.activeQueueIDs.Length;
        if (count <= 1) return;

        Span<UnitSortData> sortBuffer = stackalloc UnitSortData[count];

        for (int i = 0; i < count; i++)
        {
            int id = state.activeQueueIDs[i];
            ref UnitState uState = ref state.GetUnitState(id);

            int init = !uState.IsEmpty ? uState.initiative : -999;

            sortBuffer[i] = new UnitSortData
            {
                battleID = id,
                initiative = init
            };
        }

        for (int i = 1; i < count; i++)
        {
            UnitSortData keyData = sortBuffer[i];
            int j = i - 1;

            while (j >= 0 && sortBuffer[j].initiative < keyData.initiative)
            {
                sortBuffer[j + 1] = sortBuffer[j];
                j--;
            }
            sortBuffer[j + 1] = keyData;
        }

        for (int i = 0; i < count; i++)
        {
            state.activeQueueIDs[i] = sortBuffer[i].battleID;
        }
    }

    public static void InsertUnitIntoActiveQueue(ref BattleState state, int unitID)
    {
        if (!state.IsValidBattleID(unitID)) { return; }
        ref UnitState uState = ref state.GetUnitState(unitID);
        if (uState.isDead) return;

        if (state.unitsFinishedThisBlockIDs.IndexOf(unitID) != -1 ||
    state.currentActiveBlockIDs.IndexOf(unitID) != -1 || state.activeQueueIDs.IndexOf(unitID) != -1)
        {
            return;
        }

        state.activeQueueIDs.Add(unitID);
        RebuildAndSortActiveQueue(ref state);

        Debug.Log($"[数据推演] 实体 {unitID} 已被成功编入常规队列并完成重排。");
    }

    public static void AddUnitToOngoingCombat(ref BattleState battleState, int unitID)
    {
        if (!battleState.IsValidBattleID(unitID)) return;
        ref UnitState uState = ref battleState.GetUnitState(unitID);
        if (uState.IsEmpty || uState.isDead) return;

        InsertIntoInitiativeList(ref battleState, unitID);

        if (uState.controller == UnitController.Player)
        {
            bool canJoinCurrentBlock = false;

            if (battleState.currentActiveBlockIDs.Length > 0)
            {
                int leadID = battleState.currentActiveBlockIDs[0]; ref UnitState leadState = ref battleState.GetUnitState(leadID);

                if (!leadState.IsEmpty &&
    leadState.controller == uState.controller &&
    UnitFactionUtility.AreAllies(in uState, in leadState))
                {
                    canJoinCurrentBlock = true;
                }
            }

            if (canJoinCurrentBlock)
            {
                battleState.currentActiveBlockIDs.Add(unitID);

                ExecuteNormalTurnStartLogic(ref battleState, unitID);

                if (!battleState.IsValidBattleID(battleState.currentTurnUnitID))
                {
                    SwitchFocusToNextAvailableUnitInBlock(ref battleState);
                }

                Debug.Log($"<color=green>[战术乱入]</color> 玩家实体 {unitID} 强行切入战场，并【直接搭车】加入了当前同动池！");
            }
            else
            {
                InsertUnitIntoActiveQueue(ref battleState, unitID);
                Debug.Log($"<color=green>[战术乱入]</color> 玩家实体 {unitID} 强行切入战场，已加入本轮行动序列排队！");
            }
        }
        else
        {
            Debug.Log($"<color=orange>[大判官执法]</color> 敌人 {unitID} 游荡进战场，先攻已登记，但被强行没收本轮行动权！");
        }
    }

    private static void InsertIntoInitiativeList(ref BattleState state, int unitID)
    {
        if (state.initiativeSortedIDs.IndexOf(unitID) != -1) return;

        int count = state.initiativeSortedIDs.Length;

        var targetState = state.GetUnitState(unitID);
        int targetInit = !targetState.IsEmpty ? targetState.initiative : -999;

        state.initiativeSortedIDs.Add(unitID);

        int i = count - 1;
        for (; i >= 0; i--)
        {
            int checkID = state.initiativeSortedIDs[i];
            var checkState = state.GetUnitState(checkID);
            int checkInit = !checkState.IsEmpty ? checkState.initiative : -999;

            if (checkInit >= targetInit)
            {
                break;
            }

            state.initiativeSortedIDs[i + 1] = checkID;
        }

        state.initiativeSortedIDs[i + 1] = unitID;
    }
}