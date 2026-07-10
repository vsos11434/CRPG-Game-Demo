using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Assertions;
using static Constants.BattleConfig;

public struct CoolingSpellPointer
{
    public int ownerID;
    public int spellIndex;

    public CoolingSpellPointer(int id, int spellIndex)
    {
        ownerID = id;
        this.spellIndex = spellIndex;
    }
}

public struct BattleState
{
    [MarshalAs(UnmanagedType.U1)]
    public bool isSimulation;

    public NativeArray<UnitState> unitStates;
    public NativeArray<int> slotGenerations;

    public int globalStatDirtyMask;
    public ulong globalUnitStateDirtyMask;

    public NativeParallelHashMap<int, Node2DDynamicState> dynamicGridStates;

    public int gridSizeX;
    public int gridSizeY;

    public NativeList<FactAddress> MaxHPQueryRegistry;
    public NativeList<FactAddress> MaxMovePointsQueryRegistry;
    public NativeList<FactAddress> ArmorClassQueryRegistry;
    public NativeList<FactAddress> StrengthQueryRegistry;
    public NativeList<FactAddress> DexterityQueryRegistry;
    public NativeList<FactAddress> ConstitutionQueryRegistry;
    public NativeList<FactAddress> SpiritQueryRegistry;
    public NativeList<FactAddress> CharismaQueryRegistry;

    public NativeList<FactAddress> MaxJumpRangeQueryRegistry;
    public NativeList<FactAddress> MaxThrowRangeQueryRegistry;

    public NativeList<FactAddress> MaxActionPointsQueryRegistry;
    public NativeList<FactAddress> MaxBonusActionPointsQueryRegistry;
    public NativeList<FactAddress> RetaliationsPerRoundQueryRegistry;

    public NativeList<FactAddress> OnRoundPreStartRegistry;
    public NativeList<FactAddress> OnRoundPostStartRegistry;
    public NativeList<FactAddress> OnRoundPreEndRegistry;
    public NativeList<FactAddress> OnRoundPostEndRegistry;
    public NativeList<FactAddress> OnNormalTurnPreStartRegistry;
    public NativeList<FactAddress> OnNormalTurnPostStartRegistry;
    public NativeList<FactAddress> OnNormalTurnPreEndRegistry;
    public NativeList<FactAddress> OnNormalTurnPostEndRegistry;
    public NativeList<FactAddress> OnDelayedTurnPreStartRegistry;
    public NativeList<FactAddress> OnDelayedTurnPostStartRegistry;
    public NativeList<FactAddress> OnDelayedTurnPreEndRegistry;
    public NativeList<FactAddress> OnDelayedTurnPostEndRegistry;
    public NativeList<FactAddress> OnDamageIntentCreatedRegistry;
    public NativeList<FactAddress> OnDamagePreApplyRegistry;
    public NativeList<FactAddress> OnDamagePostApplyRegistry;
    public NativeList<FactAddress> OnUnitAboutToDieRegistry;
    public NativeList<FactAddress> OnUnitDiedRegistry;
    public NativeList<FactAddress> OnUnitAboutToResurrectRegistry;
    public NativeList<FactAddress> OnUnitResurrectedRegistry;
    public NativeList<FactAddress> OnRollIntentCreatedRegistry;
    public NativeList<FactAddress> OnRollResultPreApplyRegistry;
    public NativeList<FactAddress> OnRollResultPostApplyRegistry;
    public NativeList<FactAddress> OnBeforeMoveRegistry;
    public NativeList<FactAddress> OnMoveCompletedRegistry;
    public NativeList<FactAddress> OnUnitFactPreApplyRegistry;

    public NativeList<FactAddress> damageInterceptRegistry;
    public NativeList<FactAddress> rollInterceptRegistry;
    public NativeList<FactAddress> healInterceptRegistry;
    public NativeList<CoolingSpellPointer> coolingSpellsRegistry;

    public int currentRoundIndex;
    public int currentTurnUnitID;

    public ulong unfinishedUnitsThisRoundMask;

    public FixedList512Bytes<int> initiativeSortedIDs;
    public FixedList512Bytes<int> activeQueueIDs;
    public FixedList512Bytes<int> waitStackIDs;
    public FixedList512Bytes<int> currentActiveBlockIDs;
    public FixedList512Bytes<int> unitsFinishedThisBlockIDs;

    public FixedList512Bytes<float> unitTacticalScoresCache;

    public bool IsAllocated =>
                unitStates.IsCreated &&
        slotGenerations.IsCreated &&
        dynamicGridStates.IsCreated &&

                MaxHPQueryRegistry.IsCreated &&
        MaxMovePointsQueryRegistry.IsCreated &&
        ArmorClassQueryRegistry.IsCreated &&
        StrengthQueryRegistry.IsCreated &&
        DexterityQueryRegistry.IsCreated &&
        ConstitutionQueryRegistry.IsCreated &&
        SpiritQueryRegistry.IsCreated &&
        CharismaQueryRegistry.IsCreated &&
        MaxJumpRangeQueryRegistry.IsCreated &&
        MaxThrowRangeQueryRegistry.IsCreated &&
        MaxActionPointsQueryRegistry.IsCreated &&
        MaxBonusActionPointsQueryRegistry.IsCreated &&
        RetaliationsPerRoundQueryRegistry.IsCreated &&

                OnRoundPreStartRegistry.IsCreated &&
        OnRoundPostStartRegistry.IsCreated &&
        OnRoundPreEndRegistry.IsCreated &&
        OnRoundPostEndRegistry.IsCreated &&
        OnNormalTurnPreStartRegistry.IsCreated &&
        OnNormalTurnPostStartRegistry.IsCreated &&
        OnNormalTurnPreEndRegistry.IsCreated &&
        OnNormalTurnPostEndRegistry.IsCreated &&
        OnDelayedTurnPreStartRegistry.IsCreated &&
        OnDelayedTurnPostStartRegistry.IsCreated &&
        OnDelayedTurnPreEndRegistry.IsCreated &&
        OnDelayedTurnPostEndRegistry.IsCreated &&
        OnDamageIntentCreatedRegistry.IsCreated &&
        OnDamagePreApplyRegistry.IsCreated &&
        OnDamagePostApplyRegistry.IsCreated &&
        OnUnitAboutToDieRegistry.IsCreated &&
        OnUnitDiedRegistry.IsCreated &&
        OnUnitAboutToResurrectRegistry.IsCreated &&
        OnUnitResurrectedRegistry.IsCreated &&
        OnRollIntentCreatedRegistry.IsCreated &&
        OnRollResultPreApplyRegistry.IsCreated &&
        OnRollResultPostApplyRegistry.IsCreated &&
        OnBeforeMoveRegistry.IsCreated &&
        OnMoveCompletedRegistry.IsCreated &&
        OnUnitFactPreApplyRegistry.IsCreated &&

                damageInterceptRegistry.IsCreated &&
        rollInterceptRegistry.IsCreated &&
        healInterceptRegistry.IsCreated &&
        coolingSpellsRegistry.IsCreated;

    public byte damagePipelineDepth;
    public byte healPipelineDepth;

    public void Allocate(Allocator allocator = Allocator.Persistent)
    {
        globalStatDirtyMask = ~0;
        globalUnitStateDirtyMask = ~0UL;
        damagePipelineDepth = 0;
        healPipelineDepth = 0;

        if (!unitStates.IsCreated) unitStates = new NativeArray<UnitState>(MaxUnits, allocator);
        if (!slotGenerations.IsCreated) slotGenerations = new NativeArray<int>(MaxUnits, allocator);
        if (!dynamicGridStates.IsCreated) dynamicGridStates = new NativeParallelHashMap<int, Node2DDynamicState>(1024, allocator);

        MaxHPQueryRegistry = new NativeList<FactAddress>(16, allocator);
        MaxMovePointsQueryRegistry = new NativeList<FactAddress>(16, allocator);
        ArmorClassQueryRegistry = new NativeList<FactAddress>(16, allocator);
        StrengthQueryRegistry = new NativeList<FactAddress>(16, allocator);
        DexterityQueryRegistry = new NativeList<FactAddress>(16, allocator);
        ConstitutionQueryRegistry = new NativeList<FactAddress>(16, allocator);
        SpiritQueryRegistry = new NativeList<FactAddress>(16, allocator);
        CharismaQueryRegistry = new NativeList<FactAddress>(16, allocator);
        MaxJumpRangeQueryRegistry = new NativeList<FactAddress>(16, allocator);
        MaxThrowRangeQueryRegistry = new NativeList<FactAddress>(16, allocator);
        MaxActionPointsQueryRegistry = new NativeList<FactAddress>(16, allocator);
        MaxBonusActionPointsQueryRegistry = new NativeList<FactAddress>(16, allocator);
        RetaliationsPerRoundQueryRegistry = new NativeList<FactAddress>(16, allocator);

        OnRoundPreStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnRoundPostStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnRoundPreEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnRoundPostEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnNormalTurnPreStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnNormalTurnPostStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnNormalTurnPreEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnNormalTurnPostEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnDelayedTurnPreStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnDelayedTurnPostStartRegistry = new NativeList<FactAddress>(16, allocator);
        OnDelayedTurnPreEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnDelayedTurnPostEndRegistry = new NativeList<FactAddress>(16, allocator);
        OnDamageIntentCreatedRegistry = new NativeList<FactAddress>(16, allocator);
        OnDamagePreApplyRegistry = new NativeList<FactAddress>(16, allocator);
        OnDamagePostApplyRegistry = new NativeList<FactAddress>(16, allocator);
        OnUnitAboutToDieRegistry = new NativeList<FactAddress>(16, allocator);
        OnUnitDiedRegistry = new NativeList<FactAddress>(16, allocator);
        OnUnitAboutToResurrectRegistry = new NativeList<FactAddress>(16, allocator);
        OnUnitResurrectedRegistry = new NativeList<FactAddress>(16, allocator);
        OnRollIntentCreatedRegistry = new NativeList<FactAddress>(16, allocator);
        OnRollResultPreApplyRegistry = new NativeList<FactAddress>(16, allocator);
        OnRollResultPostApplyRegistry = new NativeList<FactAddress>(16, allocator);
        OnBeforeMoveRegistry = new NativeList<FactAddress>(16, allocator);
        OnMoveCompletedRegistry = new NativeList<FactAddress>(16, allocator);
        OnUnitFactPreApplyRegistry = new NativeList<FactAddress>(16, allocator);

        damageInterceptRegistry = new NativeList<FactAddress>(16, allocator);
        rollInterceptRegistry = new NativeList<FactAddress>(16, allocator);
        healInterceptRegistry = new NativeList<FactAddress>(16, allocator);
        coolingSpellsRegistry = new NativeList<CoolingSpellPointer>(16, allocator);

        unitTacticalScoresCache.Length = MaxUnits;
        for (int i = 0; i < MaxUnits; i++)
        {
            unitTacticalScoresCache[i] = 0f;
        }
    }

    public void Dispose()
    {
        if (unitStates.IsCreated) unitStates.Dispose();
        if (slotGenerations.IsCreated) slotGenerations.Dispose();
        if (dynamicGridStates.IsCreated) dynamicGridStates.Dispose();

        if (MaxHPQueryRegistry.IsCreated) MaxHPQueryRegistry.Dispose();
        if (MaxMovePointsQueryRegistry.IsCreated) MaxMovePointsQueryRegistry.Dispose();
        if (ArmorClassQueryRegistry.IsCreated) ArmorClassQueryRegistry.Dispose();
        if (StrengthQueryRegistry.IsCreated) StrengthQueryRegistry.Dispose();
        if (DexterityQueryRegistry.IsCreated) DexterityQueryRegistry.Dispose();
        if (ConstitutionQueryRegistry.IsCreated) ConstitutionQueryRegistry.Dispose();
        if (SpiritQueryRegistry.IsCreated) SpiritQueryRegistry.Dispose();
        if (CharismaQueryRegistry.IsCreated) CharismaQueryRegistry.Dispose();
        if (MaxJumpRangeQueryRegistry.IsCreated) MaxJumpRangeQueryRegistry.Dispose();
        if (MaxThrowRangeQueryRegistry.IsCreated) MaxThrowRangeQueryRegistry.Dispose();
        if (MaxActionPointsQueryRegistry.IsCreated) MaxActionPointsQueryRegistry.Dispose();
        if (MaxBonusActionPointsQueryRegistry.IsCreated) MaxBonusActionPointsQueryRegistry.Dispose();
        if (RetaliationsPerRoundQueryRegistry.IsCreated) RetaliationsPerRoundQueryRegistry.Dispose();

        if (OnRoundPreStartRegistry.IsCreated) OnRoundPreStartRegistry.Dispose();
        if (OnRoundPostStartRegistry.IsCreated) OnRoundPostStartRegistry.Dispose();
        if (OnRoundPreEndRegistry.IsCreated) OnRoundPreEndRegistry.Dispose();
        if (OnRoundPostEndRegistry.IsCreated) OnRoundPostEndRegistry.Dispose();
        if (OnNormalTurnPreStartRegistry.IsCreated) OnNormalTurnPreStartRegistry.Dispose();
        if (OnNormalTurnPostStartRegistry.IsCreated) OnNormalTurnPostStartRegistry.Dispose();
        if (OnNormalTurnPreEndRegistry.IsCreated) OnNormalTurnPreEndRegistry.Dispose();
        if (OnNormalTurnPostEndRegistry.IsCreated) OnNormalTurnPostEndRegistry.Dispose();
        if (OnDelayedTurnPreStartRegistry.IsCreated) OnDelayedTurnPreStartRegistry.Dispose();
        if (OnDelayedTurnPostStartRegistry.IsCreated) OnDelayedTurnPostStartRegistry.Dispose();
        if (OnDelayedTurnPreEndRegistry.IsCreated) OnDelayedTurnPreEndRegistry.Dispose();
        if (OnDelayedTurnPostEndRegistry.IsCreated) OnDelayedTurnPostEndRegistry.Dispose();
        if (OnDamageIntentCreatedRegistry.IsCreated) OnDamageIntentCreatedRegistry.Dispose();
        if (OnDamagePreApplyRegistry.IsCreated) OnDamagePreApplyRegistry.Dispose();
        if (OnDamagePostApplyRegistry.IsCreated) OnDamagePostApplyRegistry.Dispose();
        if (OnUnitAboutToDieRegistry.IsCreated) OnUnitAboutToDieRegistry.Dispose();
        if (OnUnitDiedRegistry.IsCreated) OnUnitDiedRegistry.Dispose();
        if (OnUnitAboutToResurrectRegistry.IsCreated) OnUnitAboutToResurrectRegistry.Dispose();
        if (OnUnitResurrectedRegistry.IsCreated) OnUnitResurrectedRegistry.Dispose();
        if (OnRollIntentCreatedRegistry.IsCreated) OnRollIntentCreatedRegistry.Dispose();
        if (OnRollResultPreApplyRegistry.IsCreated) OnRollResultPreApplyRegistry.Dispose();
        if (OnRollResultPostApplyRegistry.IsCreated) OnRollResultPostApplyRegistry.Dispose();
        if (OnBeforeMoveRegistry.IsCreated) OnBeforeMoveRegistry.Dispose();
        if (OnMoveCompletedRegistry.IsCreated) OnMoveCompletedRegistry.Dispose();
        if (OnUnitFactPreApplyRegistry.IsCreated) OnUnitFactPreApplyRegistry.Dispose();

        if (damageInterceptRegistry.IsCreated) damageInterceptRegistry.Dispose();
        if (rollInterceptRegistry.IsCreated) rollInterceptRegistry.Dispose();
        if (healInterceptRegistry.IsCreated) healInterceptRegistry.Dispose();
        if (coolingSpellsRegistry.IsCreated) coolingSpellsRegistry.Dispose();
    }

    public static BattleState CreateRealWorldSnapshot()
    {
        BattleState state = new BattleState();
        state.Allocate();

        state.isSimulation = false;
        if (TurnManager.Instance != null && TurnManager.Instance.grid != null)
        {
            Grid2D realGrid = TurnManager.Instance.grid;
            state.gridSizeX = realGrid.gridSizeX;
            state.gridSizeY = realGrid.gridSizeY;
            state.dynamicGridStates.Clear();
        }
        return state;
    }

    public void OnRecycle()
    {
        this.isSimulation = true;
        this.currentTurnUnitID = -1;
        this.globalStatDirtyMask = ~0;
        this.globalUnitStateDirtyMask = ~0UL;
        this.unfinishedUnitsThisRoundMask = ~0UL;
        this.damagePipelineDepth = 0;
        this.healPipelineDepth = 0;

        if (!IsAllocated) return;

        MaxHPQueryRegistry.Clear();
        MaxMovePointsQueryRegistry.Clear();
        ArmorClassQueryRegistry.Clear();
        StrengthQueryRegistry.Clear();
        DexterityQueryRegistry.Clear();
        ConstitutionQueryRegistry.Clear();
        SpiritQueryRegistry.Clear();
        CharismaQueryRegistry.Clear();
        MaxJumpRangeQueryRegistry.Clear();
        MaxThrowRangeQueryRegistry.Clear();
        MaxActionPointsQueryRegistry.Clear();
        MaxBonusActionPointsQueryRegistry.Clear();
        RetaliationsPerRoundQueryRegistry.Clear();

        OnRoundPreStartRegistry.Clear();
        OnRoundPostStartRegistry.Clear();
        OnRoundPreEndRegistry.Clear();
        OnRoundPostEndRegistry.Clear();
        OnNormalTurnPreStartRegistry.Clear();
        OnNormalTurnPostStartRegistry.Clear();
        OnNormalTurnPreEndRegistry.Clear();
        OnNormalTurnPostEndRegistry.Clear();
        OnDelayedTurnPreStartRegistry.Clear();
        OnDelayedTurnPostStartRegistry.Clear();
        OnDelayedTurnPreEndRegistry.Clear();
        OnDelayedTurnPostEndRegistry.Clear();
        OnDamageIntentCreatedRegistry.Clear();
        OnDamagePreApplyRegistry.Clear();
        OnDamagePostApplyRegistry.Clear();
        OnUnitAboutToDieRegistry.Clear();
        OnUnitDiedRegistry.Clear();
        OnUnitAboutToResurrectRegistry.Clear();
        OnUnitResurrectedRegistry.Clear();
        OnRollIntentCreatedRegistry.Clear();
        OnRollResultPreApplyRegistry.Clear();
        OnRollResultPostApplyRegistry.Clear();
        OnBeforeMoveRegistry.Clear();
        OnMoveCompletedRegistry.Clear();
        OnUnitFactPreApplyRegistry.Clear();

        damageInterceptRegistry.Clear();
        rollInterceptRegistry.Clear();
        healInterceptRegistry.Clear();
        coolingSpellsRegistry.Clear();

        dynamicGridStates.Clear();

        for (int i = 0; i < MaxUnits; i++)
        {
            unitStates[i] = default;
            slotGenerations[i] = 0;

            unitTacticalScoresCache[i] = 0f;
        }

        initiativeSortedIDs.Clear();
        activeQueueIDs.Clear();
        waitStackIDs.Clear();
        currentActiveBlockIDs.Clear();
        unitsFinishedThisBlockIDs.Clear();
    }

    public BattleState Clone(bool asSimulation = true, Allocator allocator = Allocator.Temp)
    {
        BattleState clone = new BattleState();
        clone.Allocate(allocator);
        this.CopyTo(ref clone, asSimulation);
        return clone;
    }

    public void CopyTo(ref BattleState targetPoolState, bool asSimulation = true)
    {
        targetPoolState.isSimulation = asSimulation;
        targetPoolState.gridSizeX = this.gridSizeX;
        targetPoolState.gridSizeY = this.gridSizeY;

        targetPoolState.globalStatDirtyMask = this.globalStatDirtyMask;
        targetPoolState.currentRoundIndex = this.currentRoundIndex;
        targetPoolState.currentTurnUnitID = this.currentTurnUnitID;

        targetPoolState.globalUnitStateDirtyMask = this.globalUnitStateDirtyMask;
        targetPoolState.unfinishedUnitsThisRoundMask = this.unfinishedUnitsThisRoundMask;
        targetPoolState.damagePipelineDepth = this.damagePipelineDepth;
        targetPoolState.healPipelineDepth = this.healPipelineDepth;
        targetPoolState.unitTacticalScoresCache = this.unitTacticalScoresCache;

        this.unitStates.CopyTo(targetPoolState.unitStates);
        this.slotGenerations.CopyTo(targetPoolState.slotGenerations);

        targetPoolState.dynamicGridStates.Clear();
        foreach (var kvp in this.dynamicGridStates)
        {
            targetPoolState.dynamicGridStates.Add(kvp.Key, kvp.Value);
        }

        CopyNativeList(this.MaxHPQueryRegistry, targetPoolState.MaxHPQueryRegistry);
        CopyNativeList(this.MaxMovePointsQueryRegistry, targetPoolState.MaxMovePointsQueryRegistry);
        CopyNativeList(this.ArmorClassQueryRegistry, targetPoolState.ArmorClassQueryRegistry);
        CopyNativeList(this.StrengthQueryRegistry, targetPoolState.StrengthQueryRegistry);
        CopyNativeList(this.DexterityQueryRegistry, targetPoolState.DexterityQueryRegistry);
        CopyNativeList(this.ConstitutionQueryRegistry, targetPoolState.ConstitutionQueryRegistry);
        CopyNativeList(this.SpiritQueryRegistry, targetPoolState.SpiritQueryRegistry);
        CopyNativeList(this.CharismaQueryRegistry, targetPoolState.CharismaQueryRegistry);
        CopyNativeList(this.MaxJumpRangeQueryRegistry, targetPoolState.MaxJumpRangeQueryRegistry);
        CopyNativeList(this.MaxThrowRangeQueryRegistry, targetPoolState.MaxThrowRangeQueryRegistry);
        CopyNativeList(this.MaxActionPointsQueryRegistry, targetPoolState.MaxActionPointsQueryRegistry);
        CopyNativeList(this.MaxBonusActionPointsQueryRegistry, targetPoolState.MaxBonusActionPointsQueryRegistry);
        CopyNativeList(this.RetaliationsPerRoundQueryRegistry, targetPoolState.RetaliationsPerRoundQueryRegistry);

        CopyNativeList(this.OnRoundPreStartRegistry, targetPoolState.OnRoundPreStartRegistry);
        CopyNativeList(this.OnRoundPostStartRegistry, targetPoolState.OnRoundPostStartRegistry);
        CopyNativeList(this.OnRoundPreEndRegistry, targetPoolState.OnRoundPreEndRegistry);
        CopyNativeList(this.OnRoundPostEndRegistry, targetPoolState.OnRoundPostEndRegistry);
        CopyNativeList(this.OnNormalTurnPreStartRegistry, targetPoolState.OnNormalTurnPreStartRegistry);
        CopyNativeList(this.OnNormalTurnPostStartRegistry, targetPoolState.OnNormalTurnPostStartRegistry);
        CopyNativeList(this.OnNormalTurnPreEndRegistry, targetPoolState.OnNormalTurnPreEndRegistry);
        CopyNativeList(this.OnNormalTurnPostEndRegistry, targetPoolState.OnNormalTurnPostEndRegistry);
        CopyNativeList(this.OnDelayedTurnPreStartRegistry, targetPoolState.OnDelayedTurnPreStartRegistry);
        CopyNativeList(this.OnDelayedTurnPostStartRegistry, targetPoolState.OnDelayedTurnPostStartRegistry);
        CopyNativeList(this.OnDelayedTurnPreEndRegistry, targetPoolState.OnDelayedTurnPreEndRegistry);
        CopyNativeList(this.OnDelayedTurnPostEndRegistry, targetPoolState.OnDelayedTurnPostEndRegistry);
        CopyNativeList(this.OnDamageIntentCreatedRegistry, targetPoolState.OnDamageIntentCreatedRegistry);
        CopyNativeList(this.OnDamagePreApplyRegistry, targetPoolState.OnDamagePreApplyRegistry);
        CopyNativeList(this.OnDamagePostApplyRegistry, targetPoolState.OnDamagePostApplyRegistry);
        CopyNativeList(this.OnUnitAboutToDieRegistry, targetPoolState.OnUnitAboutToDieRegistry);
        CopyNativeList(this.OnUnitDiedRegistry, targetPoolState.OnUnitDiedRegistry);
        CopyNativeList(this.OnUnitAboutToResurrectRegistry, targetPoolState.OnUnitAboutToResurrectRegistry);
        CopyNativeList(this.OnUnitResurrectedRegistry, targetPoolState.OnUnitResurrectedRegistry);
        CopyNativeList(this.OnRollIntentCreatedRegistry, targetPoolState.OnRollIntentCreatedRegistry);
        CopyNativeList(this.OnRollResultPreApplyRegistry, targetPoolState.OnRollResultPreApplyRegistry);
        CopyNativeList(this.OnRollResultPostApplyRegistry, targetPoolState.OnRollResultPostApplyRegistry);
        CopyNativeList(this.OnBeforeMoveRegistry, targetPoolState.OnBeforeMoveRegistry);
        CopyNativeList(this.OnMoveCompletedRegistry, targetPoolState.OnMoveCompletedRegistry);
        CopyNativeList(this.OnUnitFactPreApplyRegistry, targetPoolState.OnUnitFactPreApplyRegistry);

        CopyNativeList(this.damageInterceptRegistry, targetPoolState.damageInterceptRegistry);
        CopyNativeList(this.rollInterceptRegistry, targetPoolState.rollInterceptRegistry);
        CopyNativeList(this.healInterceptRegistry, targetPoolState.healInterceptRegistry);
        CopyNativeList(this.coolingSpellsRegistry, targetPoolState.coolingSpellsRegistry);

        targetPoolState.initiativeSortedIDs = this.initiativeSortedIDs;
        targetPoolState.activeQueueIDs = this.activeQueueIDs;
        targetPoolState.waitStackIDs = this.waitStackIDs;
        targetPoolState.currentActiveBlockIDs = this.currentActiveBlockIDs;
        targetPoolState.unitsFinishedThisBlockIDs = this.unitsFinishedThisBlockIDs;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CopyNativeList<T>(NativeList<T> source, NativeList<T> target) where T : unmanaged
    {
        target.Clear();
        if (source.Length > 0)
        {
            target.AddRange(source.AsArray());
        }
    }

    public int SpawnUnit(UnitState newState)
    {
        int freeIndex = -1;
        for (int i = 0; i < MaxUnits; i++)
        {
            ref UnitState state = ref GetUnitStateByRawIndex(i);

            if (state.IsEmpty || state.isDead)
            {
                freeIndex = i;
                break;
            }
        }

        if (freeIndex == -1) throw new Exception("战场单位数量已达上限！");

        slotGenerations[freeIndex]++;
        int battleID = (slotGenerations[freeIndex] << 16) | freeIndex;

        ref UnitState targetSlot = ref GetUnitStateByRawIndex(freeIndex);
        targetSlot = newState;
        targetSlot.battleID = battleID;

        MarkUnitDirty(battleID);
        return battleID;
    }

    public unsafe ref UnitState GetUnitState(int battleID)
    {
        if (!unitStates.IsCreated) return ref Unsafe.NullRef<UnitState>();

        int index = battleID & 0xFFFF;
        int generation = battleID >> 16;

        if (index < 0 || index >= MaxUnits) return ref Unsafe.NullRef<UnitState>();

        if (unitStates[index].battleID != 0 && slotGenerations[index] == generation)
        {
            void* arrayPtr = NativeArrayUnsafeUtility.GetUnsafePtr(unitStates);
            return ref UnsafeUtility.ArrayElementAsRef<UnitState>(arrayPtr, index);
        }
        return ref Unsafe.NullRef<UnitState>();
    }

    public bool IsValidBattleID(int battleID)
    {
        int index = battleID & 0xFFFF;
        int generation = battleID >> 16;

        return index >= 0 && index < MaxUnits &&
               !unitStates[index].IsEmpty &&
               slotGenerations[index] == generation;
    }

    public Node2DDynamicState GetDynamicState(int x, int y)
    {
        if (x < 0 || x >= gridSizeX || y < 0 || y >= gridSizeY)
            return new Node2DDynamicState(-1, SurfaceType.None, 0);

        int index = y * gridSizeX + x;
        if (dynamicGridStates.TryGetValue(index, out var state))
            return state;

        return new Node2DDynamicState(-1, SurfaceType.None, 0);
    }

    public Node2DDynamicState GetDynamicState(int index, in SharedGridData gridData)
    {
        if (index < 0 || index >= gridData.SizeY * gridData.SizeX)
            return new Node2DDynamicState(-1, SurfaceType.None, 0);

        if (dynamicGridStates.TryGetValue(index, out var state))
            return state;

        return new Node2DDynamicState(-1, SurfaceType.None, 0);
    }

    public Node2DDynamicState GetDynamicState(int x, int y, in SharedGridData gridData)
    {
        if (x < 0 || x >= gridData.SizeX || y < 0 || y >= gridData.SizeY)
            return new Node2DDynamicState(-1, SurfaceType.None, 0);

        int index = y * gridData.SizeX + x;

        if (index < 0 || index >= gridData.SizeY * gridData.SizeX)
            return new Node2DDynamicState(-1, SurfaceType.None, 0);

        if (dynamicGridStates.TryGetValue(index, out var state))
            return state;

        return new Node2DDynamicState(-1, SurfaceType.None, 0);
    }

    public void SetDynamicState(int x, int y, Node2DDynamicState state)
    {
        if (x < 0 || x >= gridSizeX || y < 0 || y >= gridSizeY) return;
        int index = y * gridSizeX + x;

        if (!IsValidBattleID(state.occupyingUnitID) && state.currentSurface == SurfaceType.None)
        {
            dynamicGridStates.Remove(index);
        }
        else
        {
            dynamicGridStates[index] = state;
        }
    }

    public int FindOccupyingUnit(int x, int y, in SharedGridData gridData, ref FixedList32Bytes<int> occupants, bool shouldIncludeDead = false)
    {
        return FindOccupyingUnit(y * gridData.SizeX + x, gridData, ref occupants, shouldIncludeDead);
    }

    public int FindOccupyingUnit(int index, in SharedGridData gridData, ref FixedList32Bytes<int> occupants, bool shouldIncludeDead = false)
    {
        occupants.Clear();
        int count = 0;

        if (index < 0 || index >= gridData.SizeY * gridData.SizeX)
        {
            return count;
        }

        for (int i = 0; i < MaxUnits; i++)
        {
            ref UnitState unitState = ref GetUnitStateByRawIndexReadOnly(i);
            bool isValid = !unitState.IsEmpty && (!unitState.isDead || shouldIncludeDead && unitState.isDead);
            bool isAtPos = unitState.gridY * gridData.SizeX + unitState.gridX == index;

            if (isValid && isAtPos)
            {
                occupants.Add(unitState.battleID);
                count++;
            }
        }

        return count;
    }

    public int FindOccupyingUnit(int x, int y, ref FixedList32Bytes<int> occupants)
    {
        occupants.Clear();
        int count = 0;

        for (int i = 0; i < MaxUnits; i++)
        {
            ref UnitState unitState = ref GetUnitStateByRawIndexReadOnly(i);
            bool isValid = !unitState.IsEmpty && !unitState.isDead;
            bool isAtPos = (unitState.gridX == x) && (unitState.gridY == y);

            if (isValid && isAtPos)
            {
                occupants.Add(unitState.battleID);
                count++;
            }
        }

        return count;
    }

    public unsafe ref UnitState GetUnitStateByRawIndex(int index)
    {
        if (index < 0 || index >= MaxUnits) return ref Unsafe.NullRef<UnitState>();

        void* arrayPtr = NativeArrayUnsafeUtility.GetUnsafePtr(unitStates);
        return ref UnsafeUtility.ArrayElementAsRef<UnitState>(arrayPtr, index);
    }

    public readonly unsafe ref UnitState GetUnitStateByRawIndexReadOnly(int index)
    {
        if (index < 0 || index >= MaxUnits) return ref Unsafe.NullRef<UnitState>();

        void* arrayPtr = NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(unitStates);
        return ref UnsafeUtility.ArrayElementAsRef<UnitState>(arrayPtr, index);
    }

    public unsafe ref readonly UnitState GetUnitStateReadOnly(int battleID)
    {
        int index = battleID & 0xFFFF;
        int generation = battleID >> 16;

        if (index < 0 || index >= MaxUnits) return ref Unsafe.NullRef<UnitState>();

        if (unitStates[index].battleID != 0 && slotGenerations[index] == generation)
        {
            void* arrayPtr = NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(unitStates);
            return ref UnsafeUtility.ArrayElementAsRef<UnitState>(arrayPtr, index);
        }
        return ref Unsafe.NullRef<UnitState>();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void MarkUnitDirty(int battleID)
    {
        int index = battleID & 0xFFFF;

        if ((uint)index < (uint)MaxUnits && (uint)index < 64)
        {
            globalUnitStateDirtyMask |= (1UL << index);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void MarkUnitClean(int battleID)
    {
        int index = battleID & 0xFFFF;

        if ((uint)index < (uint)MaxUnits && (uint)index < 64)
        {
            globalUnitStateDirtyMask &= ~(1UL << index);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsUnitDirty(int battleID)
    {
        int index = battleID & 0xFFFF;

        if ((uint)index < (uint)MaxUnits && (uint)index < 64)
        {
            return (globalUnitStateDirtyMask & (1UL << index)) != 0;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ToggleUnfinishedStatus(int battleID)
    {
        int index = battleID & 0xFFFF;

        Assert.IsTrue(index < 64, "Index must be less than 64 for 64-bit mask.");
        Assert.IsTrue(index < MaxUnits, "Index out of MaxUnits range.");

        unfinishedUnitsThisRoundMask ^= (1UL << (index & 63));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool HasUnfinishedTurnThisRound(int battleID)
    {
        int index = battleID & 0xFFFF;

        Assert.IsTrue(index < 64, "Index must be less than 64 for 64-bit mask.");

        return (unfinishedUnitsThisRoundMask & (1UL << (index & 63))) != 0;
    }

    public float GetUnitTacticalScore(int battleID)
    {
        int index = battleID & 0xFFFF;
        if (index < 0 || index >= MaxUnits) return 0f;
        return unitTacticalScoresCache[index];
    }

    public void SetUnitTacticalScore(int battleID, float score)
    {
        int index = battleID & 0xFFFF;
        if (index < 0 || index >= MaxUnits) return;
        unitTacticalScoresCache[index] = score;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsInCombat(int battleID)
    {
        return initiativeSortedIDs.IndexOf(battleID) != -1;
    }
}