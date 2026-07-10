using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using static Constants.EquipmentConfig;

public struct GlobalData
{
    public SharedGridData GridData;
    public SharedItemDB ItemDB;

    [ReadOnly]
    public NativeArray<SurfaceData> SurfaceLookup;

    [ReadOnly]
    public NativeHashMap<int, UnitFactData> UnitFactMap;

    [ReadOnly]
    public NativeHashMap<int, SpellData> BakedSpellData;

    public GlobalData(
        in SharedGridData gridData = default,
        in SharedItemDB itemDB = default,
        in NativeArray<SurfaceData> surfaceLookup = default,
        in NativeHashMap<int, UnitFactData> unitFactMap = default,
        in NativeHashMap<int, SpellData> bakedSpellData = default)
    {
        GridData = gridData;
        ItemDB = itemDB;
        SurfaceLookup = surfaceLookup;
        UnitFactMap = unitFactMap;
        BakedSpellData = bakedSpellData;
    }
}

public struct ActionSimulationContext : IDisposable
{
    public int BattleID;
    public int ItemUUID;
    public NativeList<int2> ValidNodes;
    public ActionID ActionID;

    public bool IsCreated => ValidNodes.IsCreated;

    public ActionSimulationContext(
    int battleID,
    int2 sourceGridPos, int itemUUID,
    ActionID actionID,
    int validNodesCapacity = 128, Allocator allocator = Allocator.Temp) : this()
    {
        Initialize(battleID, sourceGridPos, itemUUID, actionID, validNodesCapacity, allocator);
    }

    private void Initialize(
    int battleID,
    int2 sourceGridPos, int itemUUID,
    ActionID actionID,
    int validNodesCapacity,
    Allocator allocator)
    {
        BattleID = battleID;
        ItemUUID = itemUUID;
        ActionID = actionID;

        ValidNodes = new NativeList<int2>(validNodesCapacity, allocator);
    }

    public void Dispose()
    {
        if (ValidNodes.IsCreated)
        {
            ValidNodes.Dispose();
        }
    }
}

public static class ActionSimulationUtility
{
    [BurstCompile]
    public static void GetValidActionNodesAtPosition(
        in BattleState battleState,
        in GlobalData globalData,
        ref ActionSimulationContext context,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ActionID action = context.ActionID;

        if (!context.ValidNodes.IsCreated) { return; }

        if (!battleState.IsValidBattleID(context.BattleID)) { return; }
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) { return; }

        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeArray<SurfaceData> surfaceLookup = ref globalData.SurfaceLookup;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        if (BitMath.HasFlag(action, ActionID.MainHandAttack))
        {
            GetValidActionNodesAtPositionForMainHandAttack(in battleState, ref context, in itemDB, in gridData, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Throw))
        {
            GetRecommandedActionNodesAtPositionForThrow(in battleState, ref context, in gridData, in itemDB, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Consume))
        {
            GetValidActionNodesAtPositionForConsume(in battleState, ref context, in itemDB, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Defend))
        {
            GetValidActionNodesAtPositionForDefend(in battleState, ref context, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Dash))
        {
            GetValidActionNodesAtPositionForDash(in battleState, ref context, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Disengage))
        {
            GetValidActionNodesAtPositionForDisengage(in battleState, ref context, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Dip))
        {
            GetValidActionNodesAtPositionForDip(in battleState, ref context, in itemDB, in surfaceLookup, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Help))
        {
            GetRecommandedActionNodesAtPositionForHelp(in battleState, ref context, in itemDB, in layerNodesSlice, ref outActions);
        }

        if (BitMath.HasFlag(action, ActionID.Push))
        {
            GetValidActionNodesAtPositionForPush(in battleState, ref context, in layerNodesSlice, ref outActions);
        }
    }

    private static void GetValidActionNodesAtPositionForMainHandAttack(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in SharedItemDB itemDB,
        in SharedGridData gridData,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        int battleID = context.BattleID;
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);

        if (unitState.equipmentUUIDs.Length <= MainHand) return;

        int weaponUUID = unitState.equipmentUUIDs[MainHand];

        int maxRange = 1;
        int minRange = 1;
        bool isMelee = true;
        if (RuntimeItemManager.TryGetEquip(in itemDB, weaponUUID, out EquipComponent weapon))
        {
            minRange = weapon.AttackMinRange;
            maxRange = weapon.AttackMaxRange;
            isMelee = (weapon.SupportedAttackSources & DamageSourceFlags.Melee) != 0;
        }

        RangePattern pattern = isMelee ? RangePattern.Cross : RangePattern.Diamond;
        bool shouldCrossFloor = !isMelee;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 currentMovePos = layerNodesSlice[i];

            context.ValidNodes.Clear();

            Node2DStaticState startState = GridPositionProcessor.GetStaticState(in gridData, currentMovePos.x, currentMovePos.y);

            PathfindingUtility.GetNodesInCombatRange(
    in gridData,
    startState,
    maxRange,
    ref context.ValidNodes,
    minRange,
    shouldCrossFloor,
    true,
    pattern);

            for (int j = 0; j < context.ValidNodes.Length; j++)
            {
                int2 targetPos = context.ValidNodes[j];
                Node2DDynamicState dynState = battleState.GetDynamicState(targetPos.x, targetPos.y);

                if (battleState.IsValidBattleID(dynState.occupyingUnitID))
                {
                    ref readonly UnitState targetUnit = ref battleState.GetUnitStateReadOnly(dynState.occupyingUnitID);

                    if (!UnitFactionUtility.AreAllies(in targetUnit, in unitState))
                    {
                        outActions.Add(new ActionPayload(
    battleID,
    targetPos, currentMovePos, context.ItemUUID,
    context.ActionID));
                    }
                }
            }
        }
    }

    private static void GetRecommandedActionNodesAtPositionForThrow(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in SharedGridData gridData,
        in SharedItemDB itemDB,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        int battleID = context.BattleID;
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);

        if (unitState.IsEmpty || unitState.isDead) return;

        int throwableUUID = context.ItemUUID;
        if (!RuntimeItemManager.TryGetThrow(in itemDB, throwableUUID, out ThrowComponent throwable)) return;

        int maxRange = StatQueryPipeline.GetStatReadOnly(in battleState, battleID, StatQueryPhase.MaxThrowRange);
        int minRange = throwable.ThrowMinRange;
        RangePattern pattern = throwable.ThrowAoePattern;

        NativeHashMap<int2, int2> uniqueTargetsMap = new NativeHashMap<int2, int2>(layerNodesSlice.Length * 4, Allocator.Temp);

        NativeList<int2> tempRangeList = new NativeList<int2>(64, Allocator.Temp);

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 currentMovePos = layerNodesSlice[i];

            Node2DStaticState startState = GridPositionProcessor.GetStaticState(in gridData, currentMovePos.x, currentMovePos.y);

            tempRangeList.Clear();

            PathfindingUtility.GetNodesInCombatRange(
    in gridData, in startState, maxRange, ref tempRangeList, 0, true, true, pattern);

            for (int j = 0; j < tempRangeList.Length; j++)
            {
                int2 targetPos = tempRangeList[j];

                uniqueTargetsMap.TryAdd(targetPos, currentMovePos);
            }
        }

        context.ValidNodes.Clear();

        NativeArray<int2> uniqueTargetKeys = uniqueTargetsMap.GetKeyArray(Allocator.Temp);
        if (uniqueTargetKeys.Length == 0)
        {
            uniqueTargetsMap.Dispose();
            tempRangeList.Dispose();
            uniqueTargetKeys.Dispose();
            return;
        }

        context.ValidNodes.AddRange(uniqueTargetKeys);
        uniqueTargetKeys.Dispose();

        PathfindingUtility.FindBestAoECenters(
gridData,
in battleState,
battleID,
throwable.ThrowAoeRadius,
ref context.ValidNodes,
minRange, true,
pattern,
true,
true,
true);

        for (int i = 0; i < context.ValidNodes.Length; i++)
        {
            int2 bestTargetPos = context.ValidNodes[i];

            if (uniqueTargetsMap.TryGetValue(bestTargetPos, out int2 requiredMovePos))
            {
                Node2DStaticState targetState = GridPositionProcessor.GetStaticState(in gridData, bestTargetPos.x, bestTargetPos.y);
                Node2DStaticState mySimulatedState = GridPositionProcessor.GetStaticState(in gridData, requiredMovePos.x, requiredMovePos.y);

                bool willHitSelf = PathfindingUtility.CanHitTarget(
                    gridData,
                    targetState,
                    mySimulatedState,
                    throwable.ThrowAoeRadius,
                    minRange,
                    true,
                    pattern,
                    true
                );

                if (willHitSelf)
                {
                    continue;
                }

                ActionPayload payload = new ActionPayload(
                    context.BattleID,
                    bestTargetPos,
                    requiredMovePos,
                    context.ItemUUID,
                    context.ActionID);

                outActions.Add(payload);
            }
        }

        uniqueTargetsMap.Dispose();
        tempRangeList.Dispose();
    }

    private static void GetValidActionNodesAtPositionForConsume(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in SharedItemDB itemDB,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        if (!RuntimeItemManager.TryGetConsume(in itemDB, context.ItemUUID, out ConsumeComponent consumable)) return;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            if (movePos.x == unitState.gridX && movePos.y == unitState.gridY)
            {
                outActions.Add(new ActionPayload(
    context.BattleID,
    movePos, movePos, context.ItemUUID,
    context.ActionID));
                break;
            }
        }
    }

    private static void GetValidActionNodesAtPositionForDefend(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        if (UnitFactProcessor.HasCondition(in unitState, UnitFactID.Defending)) return;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            if (movePos.x == unitState.gridX && movePos.y == unitState.gridY)
            {
                outActions.Add(new ActionPayload(
                    context.BattleID,
                    movePos,
                    movePos,
                    context.ItemUUID,
                    context.ActionID));
                break;
            }
        }
    }

    private static void GetValidActionNodesAtPositionForDash(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        if (UnitFactProcessor.HasCondition(in unitState, UnitFactID.Dashing)) return;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            if (movePos.x == unitState.gridX && movePos.y == unitState.gridY)
            {
                outActions.Add(new ActionPayload(
                    context.BattleID,
                    movePos,
                    movePos,
                    context.ItemUUID,
                    context.ActionID));
                break;
            }
        }
    }

    private static void GetValidActionNodesAtPositionForDisengage(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        if (UnitFactProcessor.HasCondition(in unitState, UnitFactID.Disengaging)) return;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            if (movePos.x == unitState.gridX && movePos.y == unitState.gridY)
            {
                outActions.Add(new ActionPayload(
                    context.BattleID,
                    movePos,
                    movePos,
                    context.ItemUUID,
                    context.ActionID));
                break;
            }
        }
    }

    private static void GetValidActionNodesAtPositionForPush(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            TryAddPushNode(in battleState, ref context, movePos, movePos + new int2(0, 1), ref outActions); TryAddPushNode(in battleState, ref context, movePos, movePos + new int2(0, -1), ref outActions); TryAddPushNode(in battleState, ref context, movePos, movePos + new int2(-1, 0), ref outActions); TryAddPushNode(in battleState, ref context, movePos, movePos + new int2(1, 0), ref outActions);
        }
    }

    private static void TryAddPushNode(
        in BattleState battleState,
        ref ActionSimulationContext context,
        int2 movePos,
        int2 targetPos,
        ref NativeList<ActionPayload> outActions)
    {
        int targetID = battleState.GetDynamicState(targetPos.x, targetPos.y).occupyingUnitID;
        if (!battleState.IsValidBattleID(targetID) || targetID == context.BattleID) { return; }

        outActions.Add(new ActionPayload(context.BattleID, targetPos, movePos, context.ItemUUID, context.ActionID));
    }

    private static void GetValidActionNodesAtPositionForDip(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in SharedItemDB itemDB,
        in NativeArray<SurfaceData> surfaceLookup,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        bool isCoatable = RuntimeItemManager.TryGetCoat(in itemDB, context.ItemUUID, out CoatComponent coatable);

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            TryAddDipNode(in battleState, ref context, movePos, movePos + new int2(0, 1), in surfaceLookup, ref outActions);
            TryAddDipNode(in battleState, ref context, movePos, movePos + new int2(0, -1), in surfaceLookup, ref outActions);
            TryAddDipNode(in battleState, ref context, movePos, movePos + new int2(-1, 0), in surfaceLookup, ref outActions);
            TryAddDipNode(in battleState, ref context, movePos, movePos + new int2(1, 0), in surfaceLookup, ref outActions);

            if (isCoatable)
            {
                outActions.Add(new ActionPayload(context.BattleID, movePos, movePos, context.ItemUUID, context.ActionID));
            }
        }
    }

    private static void TryAddDipNode(
        in BattleState battleState,
        ref ActionSimulationContext context,
        int2 movePos,
        int2 targetPos,
        in NativeArray<SurfaceData> surfaceLookup,
        ref NativeList<ActionPayload> outActions)
    {
        var surface = battleState.GetDynamicState(targetPos.x, targetPos.y).currentSurface;
        if (GridSurfaceLifecycleProcessor.IsDippable(in surfaceLookup, surface))
        {
            outActions.Add(new ActionPayload(context.BattleID, targetPos, movePos, context.ItemUUID, context.ActionID));
        }
    }

    private static void GetRecommandedActionNodesAtPositionForHelp(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in SharedItemDB itemDB,
        in NativeSlice<int2> layerNodesSlice,
        ref NativeList<ActionPayload> outActions)
    {
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(context.BattleID);
        if (unitState.IsEmpty || unitState.isDead) return;

        bool hasItem = RuntimeItemManager.TryGetConsume(in itemDB, context.ItemUUID, out ConsumeComponent consumable);

        for (int i = 0; i < layerNodesSlice.Length; i++)
        {
            int2 movePos = layerNodesSlice[i];

            TryAddHelpNode(in battleState, ref context, in unitState, movePos, movePos + new int2(0, 1), hasItem, ref outActions);
            TryAddHelpNode(in battleState, ref context, in unitState, movePos, movePos + new int2(0, -1), hasItem, ref outActions);
            TryAddHelpNode(in battleState, ref context, in unitState, movePos, movePos + new int2(-1, 0), hasItem, ref outActions);
            TryAddHelpNode(in battleState, ref context, in unitState, movePos, movePos + new int2(1, 0), hasItem, ref outActions);
        }
    }

    private static void TryAddHelpNode(
        in BattleState battleState,
        ref ActionSimulationContext context,
        in UnitState sourceUnit,
        int2 movePos,
        int2 targetPos,
        bool hasItem,
        ref NativeList<ActionPayload> outActions)
    {
        int targetID = battleState.GetDynamicState(targetPos.x, targetPos.y).occupyingUnitID;
        if (!battleState.IsValidBattleID(targetID)) return;

        ref readonly UnitState targetUnit = ref battleState.GetUnitStateReadOnly(targetID);

        bool isFriendly = !UnitFactionUtility.AreHostile(in targetUnit, in sourceUnit);
        bool needsHealing = targetUnit.currentHP < StatQueryPipeline.GetStatReadOnly(in battleState, targetID, StatQueryPhase.MaxHP);
        bool isDead = targetUnit.isDead;

        if (isFriendly && needsHealing && ((hasItem && !isDead) || isDead))
        {
            outActions.Add(new ActionPayload(context.BattleID, targetPos, movePos, context.ItemUUID, context.ActionID));
        }
    }
}