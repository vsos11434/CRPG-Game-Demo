using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static CombatDirector;
using static Constants.EquipmentConfig;
using static Constants.Pathfinding;

[BurstCompile]
public static class UnitActionPipeline
{
    #region [EventBroadcast] 行动拦截

    [BurstDiscard]
    private static void InterceptAndBroadcastHostility(ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData, ref bool shouldIntercept)
    {
        if (battleState.IsInCombat(actionPayload.SourceUnitID)) { return; }

        ActionID actionID = actionPayload.ActionID;
        if (actionID != ActionID.MainHandAttack &&
            actionID != ActionID.Throw &&
            actionID != ActionID.OffHandAttack &&
            actionID != ActionID.SpellCast &&
            actionID != ActionID.Push
            ) { return; }

        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly NativeArray<SurfaceData> surfaceLookup = ref globalData.SurfaceLookup;
        ref readonly NativeHashMap<int, SpellData> bakedSpellData = ref globalData.BakedSpellData;

        switch (actionID)
        {
            case ActionID.MainHandAttack:
                CheckShouldInterceptMainHandAttack(in battleState, in actionPayload, in gridData, in itemDB, in unitFactMap, ref shouldIntercept);
                break;

            case ActionID.Push:
                CheckShouldInterceptPush(in battleState, in actionPayload, in unitFactMap, in gridData, in itemDB, ref shouldIntercept);
                break;

            case ActionID.Throw:
                CheckShouldInterceptThrow(ref battleState, in actionPayload, in unitFactMap, in gridData, in itemDB, ref shouldIntercept);
                break;

            case ActionID.OffHandAttack:
                CheckShouldInterceptOffHandAttack(in battleState, in actionPayload, in gridData, in itemDB, in unitFactMap, ref shouldIntercept);
                break;

            case ActionID.SpellCast:
                CheckShouldInterceptSpellCast(ref battleState, in actionPayload, in bakedSpellData, in gridData, in itemDB, ref shouldIntercept);
                break;
        }

        if (shouldIntercept)
        {
            HostileIntentContext context = new HostileIntentContext(actionPayload);
            ExplorationEvent.TriggerHostileIntent(context);
        }
    }

    [BurstDiscard]
    private static void CheckShouldInterceptMainHandAttack(
        in BattleState battleState,
        in ActionPayload actionPayload,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref bool shouldIntercept)
    {
        int attackerID = actionPayload.SourceUnitID;
        Node2DDynamicState targetNode = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData);
        int defenderID = targetNode.occupyingUnitID;
        if (!battleState.IsValidBattleID(attackerID) || !battleState.IsValidBattleID(defenderID)) return;

        ref readonly UnitState attackerState = ref battleState.GetUnitStateReadOnly(attackerID);
        ref readonly UnitState defenderState = ref battleState.GetUnitStateReadOnly(defenderID);

        if (attackerState.IsEmpty || defenderState.IsEmpty) { return; }
        if (attackerState.isDead || defenderState.isDead) { return; }

        if (!UnitFactionUtility.AreAllies(in attackerState, in defenderState)) { shouldIntercept = true; }
    }

    [BurstDiscard]
    private static void CheckShouldInterceptPush(
        in BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        ref bool shouldIntercept)
    {
        Node2DDynamicState targetNode = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData);

        int pusherID = actionPayload.SourceUnitID;
        int victimID = targetNode.occupyingUnitID;

        if (!battleState.IsValidBattleID(pusherID) || !battleState.IsValidBattleID(victimID))
        {
            return;
        }

        ref readonly UnitState pusherState = ref battleState.GetUnitStateReadOnly(pusherID);
        ref readonly UnitState victimState = ref battleState.GetUnitStateReadOnly(victimID);

        if (pusherState.IsEmpty || victimState.IsEmpty) { return; }
        if (pusherState.isDead || victimState.isDead) { return; }

        if (!UnitFactionUtility.AreAllies(in pusherState, in victimState)) { shouldIntercept = true; }
    }

    [BurstDiscard]
    private static void CheckShouldInterceptThrow(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        ref bool shouldIntercept)
    {
        if (!RuntimeItemManager.TryGetThrow(in itemDB, actionPayload.ItemUUID, out ThrowComponent throwComp))
        {
            return;
        }

        int attackerID = actionPayload.SourceUnitID;

        int targetX = actionPayload.TargetGridPos.x;
        int targetY = actionPayload.TargetGridPos.y;

        FixedList512Bytes<int> affectedUnitIDs = PathfindingUtility.GetUnitIDsInCombatRange(
    ref battleState, targetX, targetY, throwComp.ThrowMinRange, throwComp.ThrowAoeRadius, in gridData, false, true, throwComp.ThrowAoePattern, -1
);

        ref readonly UnitState attackerState = ref battleState.GetUnitStateReadOnly(attackerID);
        if (attackerState.IsEmpty || attackerState.isDead) { return; }

        for (int i = 0; i < affectedUnitIDs.Length; i++)
        {
            int victimID = affectedUnitIDs[i];
            ref readonly UnitState victimState = ref battleState.GetUnitStateReadOnly(victimID);
            if (victimState.IsEmpty || victimState.isDead) { continue; }
            if (!UnitFactionUtility.AreAllies(in attackerState, in victimState)) { shouldIntercept = true; return; }
        }
    }

    [BurstDiscard]
    private static void CheckShouldInterceptOffHandAttack(
        in BattleState battleState,
        in ActionPayload actionPayload,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref bool shouldIntercept)
    {
        CheckShouldInterceptMainHandAttack(
            in battleState,
            in actionPayload,
            in gridData,
            in itemDB,
            in unitFactMap,
            ref shouldIntercept);
    }

    [BurstDiscard]
    private static void CheckShouldInterceptSpellCast(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, SpellData> bakedSpellData,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        ref bool shouldIntercept)
    {
        if (!bakedSpellData.TryGetValue(actionPayload.ItemUUID, out SpellData spellData)) { return; }

        int casterID = actionPayload.SourceUnitID;

        int targetX = actionPayload.TargetGridPos.x;
        int targetY = actionPayload.TargetGridPos.y;

        bool isHostile = false;
        for (int i = 0; i < spellData.Effects.Length; i++)
        {
            if (spellData.Effects[i].IsHostile)
            {
                isHostile = true;
                break;
            }
        }
        if (!isHostile) { return; }

        FixedList512Bytes<int> affectedUnitIDs = PathfindingUtility.GetUnitIDsInCombatRange(
    ref battleState, targetX, targetY, spellData.EffectMinRange, spellData.EffectMaxRange, in gridData, false, true, spellData.EffectPattern, -1
);

        ref readonly UnitState casterState = ref battleState.GetUnitStateReadOnly(casterID);
        if (casterState.IsEmpty || casterState.isDead) { return; }

        for (int i = 0; i < affectedUnitIDs.Length; i++)
        {
            int victimID = affectedUnitIDs[i];
            ref readonly UnitState victimState = ref battleState.GetUnitStateReadOnly(victimID);
            if (victimState.IsEmpty || victimState.isDead) { continue; }
            if (!UnitFactionUtility.AreAllies(in casterState, in victimState)) { shouldIntercept = true; return; }
        }
    }

    private static bool CheckShouldIntercept(ref BattleState battleState, in ActionPayload actionPayload, in GlobalData globalData)
    {
        if (battleState.isSimulation) return false;
        bool shouldIntercept = false;
        InterceptAndBroadcastHostility(ref battleState, in actionPayload, in globalData, ref shouldIntercept);
        return shouldIntercept;
    }

    #endregion [EventBroadcast] 行动拦截

    #region [BurstDiscard] 表现层剥离

    [BurstDiscard]
    private static void PlayAttackWindup(bool isSimulation, int attackerID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Unit attacker = UnitRegistry.GetAvatarByBattleID(attackerID);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        CombatDirector.Instance.RequestAttackWindupSequence(CombatDirector.SequenceChoice.Main, attacker, targetNode);
    }

    [BurstDiscard]
    private static void PlayCompleteAttack(bool isSimulation, int attackerID, int itemUUID)
    {
        if (isSimulation) return;
        Unit attacker = UnitRegistry.GetAvatarByBattleID(attackerID);
        AnimEventType type = AnimEventType.MeleeHit;

        if (RuntimeItemManager.TryGetEquip(in RuntimeItemManager.ItemDB, itemUUID, out EquipComponent equipComp))
        {
            if (equipComp.IsRanged) { type = AnimEventType.ShootArrow; }
            else if (equipComp.IsMelee) { type = AnimEventType.MeleeHit; }
        }

        CombatDirector.Instance.RequestCompleteAttackSequence(CombatDirector.SequenceChoice.Main, attacker, type);
    }

    [BurstDiscard]
    private static void PlayShieldBashWindup(bool isSimulation, int attackerID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Unit attacker = UnitRegistry.GetAvatarByBattleID(attackerID);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        CombatDirector.Instance.RequestShieldBashWindupSequence(CombatDirector.SequenceChoice.Main, attacker, targetNode);
    }

    [BurstDiscard]
    private static void PlayCompleteShieldBash(bool isSimulation, int attackerID, int shieldID)
    {
        if (isSimulation) return;
        Unit attacker = UnitRegistry.GetAvatarByBattleID(attackerID);
        ItemInstance weapon = RuntimeItemManager.GetItem(shieldID);
        AnimEventType type = AnimEventType.MeleeHit;
        CombatDirector.Instance.RequestCompleteShieldBashSequence(CombatDirector.SequenceChoice.Main, attacker, type);
    }

    [BurstDiscard]
    private static void PlayPushWindup(bool isSimulation, int pusherID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Unit pusher = UnitRegistry.GetAvatarByBattleID(pusherID);
        Node2D target = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        CombatDirector.Instance.RequestPushSequence(CombatDirector.SequenceChoice.Main, pusher, target);
    }

    [BurstDiscard]
    private static void PlayPushStep(bool isSimulation, int victimID, int currentX, int currentY, int nextX, int nextY)
    {
        if (isSimulation) return;
        Node2D nextNode = GridPositionProcessor.GetLogicalNode(nextX, nextY);
        Node2D currentNode = GridPositionProcessor.GetLogicalNode(currentX, currentY);
        bool isFall = nextNode.floorHeight < currentNode.floorHeight;
        Unit victim = UnitRegistry.GetAvatarByBattleID(victimID);

        if (isFall)
            CombatDirector.Instance.RequestOneStepFallSequence(CombatDirector.SequenceChoice.Main, victim, nextNode);
        else
            CombatDirector.Instance.RequestOneStepForcedSlideSequence(CombatDirector.SequenceChoice.Main, victim, nextNode);
    }

    [BurstDiscard]
    private static void PlayConsume(bool isSimulation, int consumerID, int itemUUID)
    {
        if (isSimulation) return;
        Unit consumer = UnitRegistry.GetAvatarByBattleID(consumerID);
        ItemInstance itemInst = RuntimeItemManager.GetItem(itemUUID);
        CombatDirector.Instance.RequestConsumeSequence(CombatDirector.SequenceChoice.Main, consumer, itemInst);
    }

    [BurstDiscard]
    private static void PlaySmoothTurn(bool isSimulation, int moverID, in Node2DStaticState currentStaticNodeState, in Node2DStaticState nextStaticNodeState)
    {
        if (isSimulation) return;
        Vector3 dir = nextStaticNodeState.worldPosition - currentStaticNodeState.worldPosition;
        Unit mover = UnitRegistry.GetAvatarByBattleID(moverID);
        CombatDirector.Instance.RequestSmoothTurnSequence(SequenceChoice.Main, mover, dir);
    }

    [BurstDiscard]
    private static void GenerateMoveSnapShot(int battleID)
    {
        if (TurnManager.Instance == null) return;
        if (!TurnManager.Instance.RealBattleState.IsAllocated) return;
        if (!TurnManager.Instance.RealBattleState.IsValidBattleID(battleID)) return;
        if (!TurnManager.Instance.RealBattleState.IsInCombat(battleID) ||
            TurnManager.Instance.currentState != GameState.Combat) return;

        if (ActionHistorySystem.Instance == null) return;

        Unit mover = UnitRegistry.GetAvatarByBattleID(battleID);
        if (mover == null) return;

        Vector3 startLogicPos = mover.GetCurrentLogicalPosition();
        Node2D currentUnitNode = mover.GetCurrentLogicalNode();

        if (currentUnitNode == null) { return; }

        MoveSnapshot snapshot = new MoveSnapshot(mover, currentUnitNode, mover.GetStateRef().currentMovePoints, false);

        ActionHistorySystem.Instance.PushMoveSnapshot(snapshot);
    }

    [BurstDiscard]
    private static void PlayMoveStep(bool isSimulation, int moverID, int nextX, int nextY, bool isClimbing)
    {
        if (isSimulation) return;
        Unit mover = UnitRegistry.GetAvatarByBattleID(moverID);
        Node2D nextNode = GridPositionProcessor.GetLogicalNode(nextX, nextY);

        if (isClimbing)
            CombatDirector.Instance.RequestLadderClimbSequence(SequenceChoice.Main, mover, nextNode);
        else
            CombatDirector.Instance.RequestOneStepMove(SequenceChoice.Main, mover, nextNode);
    }

    [BurstDiscard]
    private static void PlayJumpTurn(bool isSimulation, int jumperID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Unit jumper = UnitRegistry.GetAvatarByBattleID(jumperID);
        Node2DStaticState staticState = GridPositionProcessor.GetStaticState(targetX, targetY);
        Vector3 dir = staticState.worldPosition + new Vector3(0, jumper.Presentation.visualOffsetY, 0) - jumper.transform.position;
        CombatDirector.Instance.RequestSmoothTurnSequence(CombatDirector.SequenceChoice.Main, jumper, dir);
    }

    [BurstDiscard]
    private static void PlayJump(bool isSimulation, int jumperID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        Unit jumper = UnitRegistry.GetAvatarByBattleID(jumperID);
        CombatDirector.Instance.RequestJumpSequence(CombatDirector.SequenceChoice.Main, jumper, targetNode);
    }

    [BurstDiscard]
    private static void PlayHelp(bool isSimulation, int helperID, int helpeeID, int itemUUID)
    {
        if (isSimulation) return;
        Unit helper = UnitRegistry.GetAvatarByBattleID(helperID);
        Unit helpee = UnitRegistry.GetAvatarByBattleID(helpeeID);
        ItemInstance item = RuntimeItemManager.GetItem(itemUUID);
        CombatDirector.Instance.RequestHelpSequence(CombatDirector.SequenceChoice.Main, helper, helpee, item);
    }

    [BurstDiscard]
    private static void PlayThrow(bool isSimulation, int throwerID, int itemUUID, int targetX, int targetY)
    {
        if (isSimulation) return;
        Unit thrower = UnitRegistry.GetAvatarByBattleID(throwerID);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        ItemInstance itemInst = RuntimeItemManager.GetItem(itemUUID);
        CombatDirector.Instance.RequestThrowItemSequence(CombatDirector.SequenceChoice.Main, thrower, itemInst, targetNode);
    }

    [BurstDiscard]
    private static void PlayTurnShift(int battleID, bool isWait = false)
    {
        if (TurnManager.Instance == null) return;
        if (!TurnManager.Instance.RealBattleState.IsAllocated) return;
        if (!TurnManager.Instance.RealBattleState.IsValidBattleID(battleID)) return;
        if (!TurnManager.Instance.RealBattleState.IsInCombat(battleID) ||
            TurnManager.Instance.currentState != GameState.Combat) return;

        Unit unit = UnitRegistry.GetAvatarByBattleID(battleID);
        if (unit == null) return;

        TurnManager.Instance.EndTurn(unit, isWait);
    }

    #endregion [BurstDiscard] 表现层剥离

    #region [CombatLog] 战斗日志

    [BurstDiscard]
    private static void ExtractAndQueueMainHandAttackLog(ref BattleState battleState, in ActionPayload actionPayload, in RollIntent rollIntent, in DamageIntent damageIntent)
    {
        CombatLogExtractor.ExtractAndQueueActionLog(ref battleState, in actionPayload, in rollIntent, in damageIntent);
    }

    [BurstDiscard]
    private static void ExtractAndQueueThrowLog(ref BattleState battleState, in ActionPayload actionPayload, in NativeArray<RollIntent> rollIntents, in NativeArray<DamageIntent> damageIntents)
    {
        CombatLogExtractor.ExtractAndQueueMultiTargetActionLog(ref battleState, in actionPayload, in rollIntents, in damageIntents);
    }

    [BurstDiscard]
    private static void ExtractAndQueueBasicAction(ref BattleState battleState, in ActionPayload actionPayload)
    {
        CombatLogExtractor.ExtractAndQueueSimpleActionLog(ref battleState, in actionPayload);
    }

    [BurstDiscard]
    private static void ExtractAndQueueStateChange(ref BattleState battleState, int targetID, int factID, bool isAdded)
    {
        CombatLogExtractor.ExtractAndQueueStateChangeLog(ref battleState, targetID, factID, isAdded);
    }

    [BurstDiscard]
    private static void ExtractAndQueueJumpLog(ref BattleState battleState, in ActionPayload actionPayload, bool hasFallDamage, in DamageIntent fallIntent)
    {
        int parentID = CombatLogExtractor.ExtractAndQueueSimpleActionLog(ref battleState, in actionPayload);

        if (hasFallDamage)
        {
            ActionPayload envPayload = new ActionPayload { SourceUnitID = -1, ActionID = ActionID.None };
            CombatLogExtractor.ExtractAndQueueActionLog(ref battleState, in envPayload, default, in fallIntent, parentID);
        }
    }

    [BurstDiscard]
    private static void ExtractAndQueueHealActionLog(ref BattleState battleState, in ActionPayload actionPayload, in HealIntent healIntent)
    {
        CombatLogExtractor.ExtractAndQueueHealLog(ref battleState, in actionPayload, in healIntent);
    }

    [BurstDiscard]
    private static void ExtractAndQueuePushActionLog(ref BattleState battleState, in ActionPayload actionPayload, in PushIntent pushIntent)
    {
        CombatLogExtractor.ExtractAndQueuePushLog(ref battleState, in actionPayload, in pushIntent);
    }

    #endregion [CombatLog] 战斗日志

    public static void ProcessAction(
ref BattleState battleState,
in ActionPayload actionPayload,
in GlobalData globalData,
ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly NativeArray<SurfaceData> surfaceLookup = ref globalData.SurfaceLookup;
        ref readonly NativeHashMap<int, SpellData> bakedSpellData = ref globalData.BakedSpellData;

        if (!battleState.IsAllocated) { return; }
        if (!gridData.IsAllocated) { return; }
        if (!itemDB.IsAllocated) { return; }
        if (!unitFactMap.IsCreated) { return; }
        if (!surfaceLookup.IsCreated) { return; }
        if (!bakedSpellData.IsCreated) { return; }

        int battleID = actionPayload.SourceUnitID;
        if (!battleState.IsValidBattleID(battleID)) { return; }

        ref UnitState unitState = ref battleState.GetUnitState(battleID);
        if (unitState.IsEmpty || unitState.isDead) { return; }

        chances.Clear();

        if (CheckShouldIntercept(ref battleState, in actionPayload, in globalData)) { return; }

        ActionID actionID = actionPayload.ActionID;

        if (actionID != ActionID.Move && actionID != ActionID.Wait && actionID != ActionID.EndTurn && actionID != ActionID.SpellCast)
        {
            UnitCostProcessor.SpendResourcesForAction(ref battleState, in actionPayload);
        }

        switch (actionID)
        {
            case ActionID.MainHandAttack:
                ProcessMainHandAttack(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.Dash:
                ProcessDash(ref battleState, in actionPayload, in unitFactMap, ref chances);
                break;

            case ActionID.Defend:
                ProcessDefend(ref battleState, in actionPayload, in unitFactMap, ref chances);
                break;

            case ActionID.Disengage:
                ProcessDisengage(ref battleState, in actionPayload, in unitFactMap, ref chances);
                break;

            case ActionID.Push:
                ProcessPush(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.Consume:
                ProcessConsume(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.Jump:
                ProcessJump(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.Help:
                ProcessHelp(ref battleState, in actionPayload, in unitFactMap, in gridData, in itemDB, ref chances);
                break;

            case ActionID.Dip:
                ProcessDip(ref battleState, in actionPayload, in unitFactMap, in gridData, in itemDB, in surfaceLookup, ref chances);
                break;

            case ActionID.Move:
                ProcessMove(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.Throw:
                ProcessThrow(ref battleState, in actionPayload, in globalData, ref chances);
                break;

            case ActionID.EndTurn:
                ProcessEndTurn(ref battleState, in actionPayload, ref chances);
                break;

            case ActionID.Wait:
                ProcessWait(ref battleState, in actionPayload, ref chances);
                break;

            case ActionID.OffHandAttack:
                ProcessShieldBash(ref battleState, in actionPayload, in gridData, in itemDB, in unitFactMap, ref chances);
                break;

            case ActionID.SpellCast:
                ProcessSpellCast(ref battleState, in actionPayload, in globalData, ref chances);
                break;
        }
    }

    private static void ProcessMainHandAttack(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        int attackerID = actionPayload.SourceUnitID;

        var targetDynamic = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);
        int defenderID = targetDynamic.occupyingUnitID;

        if (!battleState.IsValidBattleID(attackerID) || !battleState.IsValidBattleID(defenderID)) return;

        ref readonly var attackerState = ref battleState.GetUnitStateReadOnly(attackerID);

        int weaponUUID = attackerState.equipmentUUIDs[MainHand];
        int ammoUUID = actionPayload.ItemUUID;

        DamageSourceFlags sourceFlags = DamageSourceFlags.Melee;
        if (RuntimeItemManager.TryGetEquip(in globalData.ItemDB, weaponUUID, out var weaponComp))
        {
            sourceFlags = weaponComp.SupportedAttackSources;
        }

        PlayAttackWindup(battleState.isSimulation, attackerID, actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);

        RollIntent rollIntent = CombatCalculator.ProcessAttackRoll(ref battleState, in unitFactMap, attackerID, defenderID, sourceFlags, in itemDB);

        if (rollIntent.isInterrupted)
        {
            if (battleState.isSimulation) chances.Add(0f);
            return;
        }

        if (battleState.isSimulation)
        {
            float successProb = CalculateProbabilityFromIntent(in rollIntent, ref battleState, attackerID, defenderID, in unitFactMap, in itemDB);
            chances.Add(math.saturate(successProb));
        }

        DamageIntent damageIntent = CombatCalculator.BuildDamageIntent(
    ref battleState,
    ref rollIntent,
    weaponUUID,
    sourceFlags,
    in unitFactMap,
    in itemDB);

        if (ammoUUID > 0 && RuntimeItemManager.TryGetArrow(in itemDB, ammoUUID, out var arrowComp))
        {
            arrowComp.OnHitEffect.Invoke(ref battleState, in actionPayload, in globalData, ref damageIntent, ref chances);

            InventoryProcessor.RemoveItem(ref battleState, attackerID, ammoUUID, 1);
        }

        if (!damageIntent.IsInterrupted)
        {
            PlayCompleteAttack(battleState.isSimulation, attackerID, weaponUUID);
            DamagePipeline.ProcessDamage(ref battleState, ref damageIntent, in globalData);
            ExtractAndQueueMainHandAttackLog(ref battleState, in actionPayload, in rollIntent, in damageIntent);
        }
    }

    private static void ProcessShieldBash(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref FixedList32Bytes<float> chances)
    {
        int attackerID = actionPayload.SourceUnitID;

        var targetDynamic = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);
        int defenderID = targetDynamic.occupyingUnitID;

        if (!battleState.IsValidBattleID(attackerID) || !battleState.IsValidBattleID(defenderID)) return;

        DamageSourceFlags sourceFlags = DamageSourceFlags.Melee;
        if (RuntimeItemManager.TryGetEquip(in itemDB, actionPayload.ItemUUID, out var component))
        {
            sourceFlags = component.SupportedAttackSources;
        }

        PlayShieldBashWindup(battleState.isSimulation, attackerID, actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);

        RollIntent rollIntent = CombatCalculator.ProcessAttackRoll(ref battleState, in unitFactMap, attackerID, defenderID, sourceFlags, in itemDB);

        if (rollIntent.isInterrupted)
        {
            if (battleState.isSimulation) chances.Add(0f);
            return;
        }

        if (battleState.isSimulation)
        {
            float successProb = CalculateProbabilityFromIntent(in rollIntent, ref battleState, attackerID, defenderID, in unitFactMap, in itemDB);
            chances.Add(math.saturate(successProb));
        }

        DamageIntent damageIntent = CombatCalculator.BuildDamageIntent(ref battleState, ref rollIntent, actionPayload.ItemUUID, sourceFlags, in unitFactMap, in itemDB);

        if (!damageIntent.IsInterrupted)
        {
            PlayCompleteShieldBash(battleState.isSimulation, attackerID, actionPayload.ItemUUID);
            DamagePipeline.ProcessDamage(ref battleState, ref damageIntent, in unitFactMap, in itemDB);
        }
    }

    private static void ProcessPush(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        Node2DDynamicState targetNode = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData);

        int pusherID = actionPayload.SourceUnitID;
        int victimID = targetNode.occupyingUnitID;

        if (!battleState.IsValidBattleID(pusherID) || !battleState.IsValidBattleID(victimID))
        {
            return;
        }

        ref UnitState pusherState = ref battleState.GetUnitState(pusherID);
        ref UnitState victimState = ref battleState.GetUnitState(victimID);

        int2 diff = new int2(victimState.gridX - pusherState.gridX, victimState.gridY - pusherState.gridY);
        int2 pushDirection = math.select(0, math.sign(diff), diff != 0);

        PushIntent pushIntent = new PushIntent(pusherID, victimID, pushDirection, Allocator.Temp);

        try
        {
            CombatCalculator.CreatePushIntent(
ref battleState,
pusherID, victimID,
new int2(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y),
pushDirection,
in globalData,
ref pushIntent);

            if (battleState.isSimulation)
            {
                float winProb = CalculateContestedProbabilityFromPushIntent(in battleState, in pushIntent, in unitFactMap);
                chances.Add(math.saturate(winProb));
            }

            if (!pushIntent.IsSuccess && !battleState.isSimulation)
            {
                ExtractAndQueuePushActionLog(ref battleState, in actionPayload, in pushIntent);
                return;
            }

            PlayPushWindup(battleState.isSimulation, actionPayload.SourceUnitID, actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);

            int2 currentPos = new int2(victimState.gridX, victimState.gridY);

            Node2DStaticState startStaticState = GridPositionProcessor.GetStaticState(in gridData, currentPos.x, currentPos.y);
            int originalStartFloor = startStaticState.floorHeight;

            DisplacementResult displacement = GridDisplacementEngine.CalculatePushTrajectory(ref battleState, pusherID, actionPayload.TargetGridPos, pushDirection, in gridData);

            for (int i = 0; i < displacement.PathSteps.Length; i++)
            {
                int2 nextPos = displacement.PathSteps[i];
                MoveIntent pushMoveIntent = new MoveIntent(victimID, currentPos, nextPos, false, true);

                RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnBeforeMove, ReactionPayloadType.MoveIntent, ref pushMoveIntent, in globalData);

                if (victimState.isDead) break;

                GridPositionProcessor.UpdateLogicalPosition(ref battleState, victimID, nextPos.x, nextPos.y);

                PlayPushStep(battleState.isSimulation, victimID, currentPos.x, currentPos.y, nextPos.x, nextPos.y);

                RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnMoveCompleted, ReactionPayloadType.ContestedRollPayload, ref pushMoveIntent, in globalData);

                if (victimState.isDead) break;

                currentPos = nextPos;

                if (i == displacement.PathSteps.Length - 1 && !victimState.isDead)
                {
                    CombatCalculator.ProcessPushConsequences(ref battleState, pusherID, ref pushIntent, ref pushMoveIntent, in displacement, originalStartFloor, in globalData);
                }
            }

            if (!battleState.isSimulation)
            {
                ExtractAndQueuePushActionLog(ref battleState, in actionPayload, in pushIntent);
            }
        }
        finally
        {
            if (pushIntent.IsCreated) { pushIntent.Dispose(); }
        }
    }

    private static void ProcessThrow(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        if (!RuntimeItemManager.TryGetThrow(in itemDB, actionPayload.ItemUUID, out ThrowComponent throwComp))
        {
            return;
        }

        int attackerID = actionPayload.SourceUnitID;

        int targetX = actionPayload.TargetGridPos.x;
        int targetY = actionPayload.TargetGridPos.y;

        FixedList512Bytes<int> affectedUnitIDs = PathfindingUtility.GetUnitIDsInCombatRange(
ref battleState, targetX, targetY, throwComp.ThrowMinRange, throwComp.ThrowAoeRadius, in gridData, false, true, throwComp.ThrowAoePattern, -1
);

        NativeList<RollIntent> rollIntents = new NativeList<RollIntent>(affectedUnitIDs.Length, Allocator.Temp);

        try
        {
            for (int i = 0; i < affectedUnitIDs.Length; i++)
            {
                int victimID = affectedUnitIDs[i];

                RollIntent rollIntent = CombatCalculator.ProcessAttackRoll(ref battleState, in unitFactMap, attackerID, victimID, DamageSourceFlags.Thrown, in itemDB);

                if (rollIntent.isInterrupted)
                {
                    chances.Add(0f);
                }
                else
                {
                    float prob = CalculateProbabilityFromIntent(in rollIntent, ref battleState, attackerID, victimID, in unitFactMap, in itemDB);

                    if (chances.Length < chances.Capacity)
                    {
                        chances.Add(math.saturate(prob));
                    }
                }

                rollIntents.Add(rollIntent);
            }

            InventoryProcessor.RemoveItem(ref battleState, attackerID, actionPayload.ItemUUID, 1);

            PlayThrow(battleState.isSimulation, attackerID, actionPayload.ItemUUID, targetX, targetY);

            if (affectedUnitIDs.Length == 0) { return; }

            NativeList<DamageIntent> batchIntents = new NativeList<DamageIntent>(affectedUnitIDs.Length, Allocator.Temp);
            try
            {
                for (int i = 0; i < affectedUnitIDs.Length; i++)
                {
                    int victimID = affectedUnitIDs[i];

                    DamageIntent intent = CombatCalculator.CreateThrowIntent(
    ref battleState,
    attackerID,
    victimID,
    actionPayload.ItemUUID,
    DamageSourceFlags.Thrown,
    targetX,
    targetY,
    rollIntents[i],
    in itemDB,
    in unitFactMap
);

                    batchIntents.Add(intent);
                }

                DamagePipeline.ProcessDamage(ref battleState, batchIntents, in globalData);

                ExtractAndQueueThrowLog(ref battleState, in actionPayload, rollIntents.AsArray(), batchIntents.AsArray());
            }
            finally
            {
                if (batchIntents.IsCreated) { batchIntents.Dispose(); }
            }
        }
        finally
        {
            if (rollIntents.IsCreated) { rollIntents.Dispose(); }
        }
    }

    private static void ProcessDash(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref FixedList32Bytes<float> chances)
    {
        if (battleState.isSimulation) { chances.Add(1f); }

        UnitFactProcessor.AddCondition(ref battleState, actionPayload.SourceUnitID, UnitFactID.Dashing, in unitFactMap, 1);

        ExtractAndQueueBasicAction(ref battleState, in actionPayload);
    }

    private static void ProcessDefend(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref FixedList32Bytes<float> chances)
    {
        if (battleState.isSimulation) { chances.Add(1f); }

        UnitFactProcessor.AddCondition(ref battleState, actionPayload.SourceUnitID, UnitFactID.Defending, in unitFactMap, 1);

        ExtractAndQueueBasicAction(ref battleState, in actionPayload);
    }

    private static void ProcessDisengage(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        ref FixedList32Bytes<float> chances)
    {
        if (battleState.isSimulation) { chances.Add(1f); }

        UnitFactProcessor.AddCondition(ref battleState, actionPayload.SourceUnitID, UnitFactID.Disengaging, in unitFactMap, 1);

        ExtractAndQueueBasicAction(ref battleState, in actionPayload);
    }

    private static void ProcessConsume(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        int itemID = actionPayload.ItemUUID;
        int battleID = actionPayload.SourceUnitID;

        if (battleState.isSimulation)
        {
            chances.Add(1f);
        }

        if (!RuntimeItemManager.TryGetConsume(in itemDB, itemID, out ConsumeComponent consume))
        {
            return;
        }

        InventoryProcessor.RemoveItem(ref battleState, battleID, itemID, 1);

        PlayConsume(battleState.isSimulation, battleID, itemID);

        if (consume.ConsumeEffectType == EffectType.Heal)
        {
            HealIntent healIntent = new HealIntent(battleID, battleID, HealSourceFlags.Potion);

            for (int i = 0; i < consume.ConsumeDice.Length; i++)
            {
                healIntent.AddBaseDice(consume.ConsumeDice[i].Formula);
            }

            HealPipeline.ProcessHeal(ref battleState, ref healIntent, in unitFactMap, in itemDB);

            ExtractAndQueueHealActionLog(ref battleState, in actionPayload, in healIntent);
        }
        else if (consume.ConsumeEffectType == EffectType.Damage)
        {
            DamageIntent damageIntent = new DamageIntent(battleID, battleID, DamageSourceFlags.Consume, itemID, rootSourceID: battleID);
            for (int i = 0; i < consume.ConsumeDice.Length; i++)
            {
                damageIntent.DiceRecipes.Add(consume.ConsumeDice[i]);
            }
            DamagePipeline.ProcessDamage(ref battleState, ref damageIntent, in unitFactMap, in itemDB);

            ExtractAndQueueMainHandAttackLog(ref battleState, in actionPayload, default, in damageIntent);
        }
    }

    private static void ProcessJump(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        int battleID = actionPayload.SourceUnitID;
        ref UnitState unitState = ref battleState.GetUnitState(battleID);

        int2 startPos = new int2(actionPayload.SourceGridPos.x, actionPayload.SourceGridPos.y);
        int2 targetPos = new int2(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y);

        int distance = PathfindingUtility.GetTileDistance(startPos, targetPos, in gridData);
        int moveCost = Mathf.CeilToInt(distance * DistanceToMovePointRatio);
        UnitCostProcessor.SpendMovePoints(ref unitState, moveCost);

        MoveIntent jumpIntent = new MoveIntent(battleID, startPos, targetPos);

        RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnBeforeMove, ReactionPayloadType.MoveIntent, ref jumpIntent, in globalData);

        if (unitState.IsEmpty || unitState.isDead || jumpIntent.isInterrupted)
        {
            if (battleState.isSimulation) chances.Add(0f);
            return;
        }

        if (battleState.isSimulation)
        {
            chances.Add(1f);
        }

        PlayJumpTurn(battleState.isSimulation, battleID, targetPos.x, targetPos.y);

        DamageIntent fallIntent = default;
        Node2DStaticState startState = GridPositionProcessor.GetStaticState(in gridData, startPos.x, startPos.y);
        Node2DStaticState targetState = GridPositionProcessor.GetStaticState(in gridData, targetPos.x, targetPos.y);

        GridPositionProcessor.UpdateLogicalPosition(ref battleState, battleID, targetPos.x, targetPos.y);

        PlayJump(battleState.isSimulation, battleID, targetPos.x, targetPos.y);

        int fallDice = CombatCalculator.GetFallDamageDiceCount(ref battleState, battleID, startState.floorHeight, targetState.floorHeight, true);

        if (fallDice > 0)
        {
            fallIntent = new DamageIntent(0, battleID, DamageSourceFlags.Environment | DamageSourceFlags.Push);

            fallIntent.AddBaseDice(DamageType.Physical, fallDice, 6);

            DamagePipeline.ProcessDamage(ref battleState, ref fallIntent, in unitFactMap, in itemDB);
        }

        ExtractAndQueueJumpLog(ref battleState, in actionPayload, fallDice > 0, in fallIntent);

        if (unitState.IsEmpty || unitState.isDead) { return; }

        RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnMoveCompleted, ReactionPayloadType.MoveIntent, ref jumpIntent, in globalData);
    }

    private static void ProcessMove(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeArray<SurfaceData> surfaceLookUp = ref globalData.SurfaceLookup;

        if (!battleState.isSimulation) { GenerateMoveSnapShot(actionPayload.SourceUnitID); }

        int moverID = actionPayload.SourceUnitID;

        if (battleState.isSimulation) chances.Add(1f);

        ref UnitState unitState = ref battleState.GetUnitState(moverID);

        NativeList<int2> finalPath = new NativeList<int2>(Allocator.Temp);

        try
        {
            PathfindingUtility.FindPath(
    ref battleState,
    actionPayload.SourceGridPos,
    actionPayload.TargetGridPos,
    moverID,
    in gridData,
    in surfaceLookUp,
    ref finalPath,
    0.01f, unitState.currentMovePoints, moverID);
            if (finalPath.Length < 2)
            {
                finalPath.Dispose();
                return;
            }

            for (int i = 0; i < finalPath.Length - 1; i++)
            {
                int2 currentPos = finalPath[i];
                int2 nextPos = finalPath[i + 1];
                MoveIntent moveIntent = new MoveIntent(moverID, currentPos, nextPos, false);

                Node2DStaticState currentStaticNodeState = GridPositionProcessor.GetStaticState(in gridData, currentPos.x, currentPos.y);
                Node2DStaticState nextStaticNodeState = GridPositionProcessor.GetStaticState(in gridData, nextPos.x, nextPos.y);

                if (currentStaticNodeState.floorHeight != nextStaticNodeState.floorHeight)
                {
                    moveIntent.isClimbing = true;
                }

                PlaySmoothTurn(battleState.isSimulation, moverID, in currentStaticNodeState, in nextStaticNodeState);

                RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnBeforeMove, ReactionPayloadType.MoveIntent, ref moveIntent, in globalData);

                if (unitState.IsEmpty || unitState.isDead || moveIntent.isInterrupted) break;

                GridPositionProcessor.UpdateLogicalPosition(ref battleState, unitState.battleID, nextPos.x, nextPos.y);

                PlayMoveStep(battleState.isSimulation, moverID, nextPos.x, nextPos.y, moveIntent.isClimbing);

                int stepCost = PathfindingUtility.CalculateStepMovePoints(ref battleState, currentPos, nextPos, in gridData, in surfaceLookUp);

                UnitCostProcessor.SpendMovePoints(ref unitState, stepCost);

                RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnMoveCompleted, ReactionPayloadType.MoveIntent, ref moveIntent, in globalData);

                if (unitState.IsEmpty || unitState.isDead || moveIntent.isInterrupted) break;
            }
        }
        finally
        {
            if (finalPath.IsCreated) { finalPath.Dispose(); }
        }
    }

    private static void ProcessHelp(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        ref FixedList32Bytes<float> chances)
    {
        Node2DDynamicState targetnode = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData);

        FixedList32Bytes<int> occupants = new FixedList32Bytes<int>();

        int count = battleState.FindOccupyingUnit(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData, ref occupants, true);

        int helpeeID = 0;

        ref readonly UnitState helperState = ref battleState.GetUnitStateReadOnly(actionPayload.SourceUnitID);

        for (int i = 0; i < count; i++)
        {
            int occupantID = occupants[i];
            if (battleState.IsValidBattleID(occupantID))
            {
                ref UnitState occupantState = ref battleState.GetUnitState(occupantID);
                if (!occupantState.IsEmpty && occupantState.isDead &&
                    !UnitFactionUtility.AreHostile(in occupantState, in helperState))
                {
                    helpeeID = occupants[i];
                    break;
                }
            }
        }

        if (battleState.isSimulation) chances.Add(1f);

        PlayHelp(battleState.isSimulation, actionPayload.SourceUnitID, helpeeID, actionPayload.ItemUUID);

        int healAmount = 1;

        HealIntent healIntent = new HealIntent(actionPayload.SourceUnitID, helpeeID, HealSourceFlags.Potion, actionPayload.ItemUUID);

        if (RuntimeItemManager.TryGetConsume(in itemDB, actionPayload.ItemUUID, out ConsumeComponent consume))
        {
            if (consume.ConsumeEffectType == EffectType.Heal)
            {
                for (int i = 0; i < consume.ConsumeDice.Length; i++)
                {
                    healIntent.AddBaseDice(consume.ConsumeDice[i].Formula);
                }
                HealPipeline.ProcessHeal(ref battleState, ref healIntent, in unitFactMap, in itemDB);

                ExtractAndQueueHealActionLog(ref battleState, in actionPayload, in healIntent);
            }
            else if (consume.ConsumeEffectType == EffectType.Damage)
            {
                DamageIntent damageIntent = new DamageIntent(actionPayload.SourceUnitID, helpeeID, DamageSourceFlags.Consume, actionPayload.ItemUUID, rootSourceID: actionPayload.SourceUnitID);
                for (int i = 0; i < consume.ConsumeDice.Length; i++)
                {
                    damageIntent.DiceRecipes.Add(consume.ConsumeDice[i]);
                }
                DamagePipeline.ProcessDamage(ref battleState, ref damageIntent, in unitFactMap, in itemDB);

                ExtractAndQueueMainHandAttackLog(ref battleState, in actionPayload, default, in damageIntent);
            }
        }
        else
        {
            healIntent.AddFlatHeal(healAmount);
            HealPipeline.ProcessHeal(ref battleState, ref healIntent, in unitFactMap, in itemDB);

            ExtractAndQueueHealActionLog(ref battleState, in actionPayload, in healIntent);
        }
    }

    private static void ProcessDip(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        in NativeArray<SurfaceData> surfaceLookup,
        ref FixedList32Bytes<float> chances)
    {
        int battleID = actionPayload.SourceUnitID;

        if (battleState.isSimulation) chances.Add(1f);

        ref UnitState unitState = ref battleState.GetUnitState(battleID);

        if (unitState.equipmentUUIDs.Length < EquipmentSlotCount) { return; }

        int weaponID = unitState.equipmentUUIDs[MainHand];

        if (!RuntimeItemManager.TryGetEquip(in itemDB, weaponID, out EquipComponent weapon)) { return; }

        if (RuntimeItemManager.TryGetCoat(in itemDB, actionPayload.ItemUUID, out CoatComponent component))
        {
            InventoryProcessor.RemoveItem(ref battleState, battleID, actionPayload.ItemUUID, 1);
            UnitFactProcessor.AddCondition(ref battleState, battleID, component.UnitFactID, in unitFactMap, 1);

            ExtractAndQueueBasicAction(ref battleState, in actionPayload);
        }
        else
        {
            Node2DDynamicState targetNode = battleState.GetDynamicState(actionPayload.TargetGridPos.x, actionPayload.TargetGridPos.y, in gridData);

            UnitFactProcessor.AddCondition(ref battleState, battleID, surfaceLookup[(int)targetNode.currentSurface].dipUnitFactID, in unitFactMap, 1);

            ExtractAndQueueBasicAction(ref battleState, in actionPayload);
        }
    }

    private static void ProcessEndTurn(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        ref FixedList32Bytes<float> chances)
    {
        if (battleState.isSimulation) chances.Add(1f);

        if (battleState.isSimulation)
        {
            TurnLifecycleProcessor.EndTurn(ref battleState, actionPayload.SourceUnitID);
        }
        else
        {
            PlayTurnShift(actionPayload.SourceUnitID, false);
            ExtractAndQueueBasicAction(ref battleState, in actionPayload);
            PlayTurnShift(actionPayload.SourceUnitID, false);
        }
    }

    private static void ProcessWait(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        ref FixedList32Bytes<float> chances)
    {
        if (battleState.isSimulation) chances.Add(1f);

        if (battleState.isSimulation)
        {
            TurnLifecycleProcessor.WaitTurn(ref battleState, actionPayload.SourceUnitID);
        }
        else
        {
            PlayTurnShift(actionPayload.SourceUnitID, true);
            ExtractAndQueueBasicAction(ref battleState, in actionPayload);
            PlayTurnShift(actionPayload.SourceUnitID, false);
        }
    }

    private static void ProcessSpellCast(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        int spellID = actionPayload.ItemUUID;
        ref readonly NativeHashMap<int, SpellData> bakedSpellData = ref globalData.BakedSpellData;

        if (!bakedSpellData.TryGetValue(spellID, out SpellData spell)) { return; }
        if (!spell.ExecuteFunction.IsCreated) { return; }

        ref UnitState unitState = ref battleState.GetUnitState(actionPayload.SourceUnitID);

        for (int i = 0; i < spell.ResourceCosts.Length; i++)
        {
            CostPair costPair = spell.ResourceCosts[i];

            switch (costPair.actionResourceType)
            {
                case ActionResourceType.Action:
                    UnitCostProcessor.SpendActionPoints(ref unitState, costPair.costAmount);
                    break;

                case ActionResourceType.BonusAction:
                    UnitCostProcessor.SpendBonusActionPoints(ref unitState, costPair.costAmount);
                    break;

                case ActionResourceType.Move:
                    UnitCostProcessor.SpendMovePoints(ref unitState, costPair.costAmount);
                    break;

                default:
                    break;
            }
        }

        for (int i = 0; i < unitState.knownSpells.Length; i++)
        {
            if (unitState.knownSpells[i].spellID != spellID) { continue; }

            SpellState spellState = unitState.knownSpells[i];
            spellState.currentCooldown = spell.BaseCooldown;
            unitState.knownSpells[i] = spellState;

            CoolingSpellPointer coolingSpellPointer = new CoolingSpellPointer(actionPayload.SourceUnitID, i);
            battleState.coolingSpellsRegistry.Add(coolingSpellPointer);

            break;
        }

        spell.ExecuteFunction.Invoke(
        ref battleState,
        in spell,
        in actionPayload,
        in globalData,
        ref chances);
    }

    #region [ChanceOfSuccessUtility] 概率计算

    [BurstCompile]
    private static float CalculateProbabilityFromIntent(
        in RollIntent intent,
        ref BattleState battleState,
        int attackerID,
        int defenderID,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedItemDB itemDB)
    {
        FixedList32Bytes<byte> rollResults = intent.InjectedRollResults;
        if (rollResults.Length == 0) return 0f;

        int count = intent.Formula.Count;
        int sides = intent.Formula.Sides;
        int advantage = intent.Formula.Advantage;

        int atkDexMod = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, attackerID, StatQueryPhase.Dexterity, in itemDB);
        int defDexMod = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, defenderID, StatQueryPhase.Dexterity, in itemDB);
        bool hasDexAdvantage = atkDexMod >= defDexMod;

        float winProb = 0f;
        int maxFace = count * sides;

        for (int face = count; face <= maxFace; face++)
        {
            if (face >= rollResults.Length) break;

            int finalResult = rollResults[face];

            float faceProb = Dice.GetFaceProbability(count, sides, advantage, face);

            if (face >= intent.CritSuccessThreshold)
            {
                winProb += faceProb;
                continue;
            }
            else if (face <= intent.CritFailThreshold)
            {
                continue;
            }

            if (finalResult >= intent.TargetDC)
            {
                winProb += faceProb;
            }
            else if (hasDexAdvantage)
            {
                winProb += faceProb * 0.5f;
            }
        }

        return winProb;
    }

    [BurstCompile]
    private static float CalculateContestedProbabilityFromPushIntent(
        in BattleState battleState,
        in PushIntent pushIntent,
        in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        ref readonly UnitState victimState = ref battleState.GetUnitState(pushIntent.VictimID);

        if (UnitFactProcessor.HasTag(in victimState, UnitFactTag.Incapacitated, in unitFactMap)) return 1f;

        FixedList32Bytes<byte> pusherRollResults = pushIntent.PusherRollIntent.InjectedRollResults;
        FixedList32Bytes<byte> victimRollResults = pushIntent.VictimRollIntent.InjectedRollResults;

        int pAdvantage = pushIntent.PusherRollIntent.Formula.Advantage;
        int vAdvantage = pushIntent.VictimRollIntent.Formula.Advantage;

        float pusherWinProb = 0f;

        int pCount = pushIntent.PusherRollIntent.Formula.Count;
        int vCount = pushIntent.VictimRollIntent.Formula.Count;
        int pSides = pushIntent.PusherRollIntent.Formula.Sides;
        int vSides = pushIntent.VictimRollIntent.Formula.Sides;

        int pCritSuccessThresh = pushIntent.PusherRollIntent.CritSuccessThreshold;
        int pCritFailThresh = pushIntent.PusherRollIntent.CritFailThreshold;
        int vCritSuccessThresh = pushIntent.VictimRollIntent.CritSuccessThreshold;
        int vCritFailThresh = pushIntent.VictimRollIntent.CritFailThreshold;

        for (int pFace = pCount; pFace <= pCount * pSides; pFace++)
        {
            byte pFinalResult = pusherRollResults[pFace];

            float pProb = Dice.GetFaceProbability(pCount, pSides, pAdvantage, pFace);

            bool isPusherCritSuccess = pFace >= pCritSuccessThresh;
            bool isPusherCritFail = pFace <= pCritFailThresh;

            for (int vFace = vCount; vFace <= vCount * vSides; vFace++)
            {
                byte vFinalResult = victimRollResults[vFace];

                float vProb = Dice.GetFaceProbability(vCount, vSides, vAdvantage, vFace);

                bool isVictimCritSuccess = vFace >= pushIntent.VictimRollIntent.CritSuccessThreshold;
                bool isVictimCritFail = vFace <= pushIntent.VictimRollIntent.CritFailThreshold;

                bool specialWin = isPusherCritSuccess | isVictimCritFail;
                bool specialLoss = isPusherCritFail | isVictimCritSuccess;
                bool scoreWin = pFinalResult >= vFinalResult;

                bool isWin = specialWin | (!specialLoss & scoreWin);

                pusherWinProb += math.select(0f, pProb * vProb, isWin);
            }
        }

        return pusherWinProb;
    }

    #endregion [ChanceOfSuccessUtility] 概率计算
}