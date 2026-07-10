using System;
using Unity.Collections;

public struct DamageEventContext
{
    public BattleState Context; public int TargetID;
    public int SourceID;

    public Unit Target { get => UnitRegistry.GetAvatar(TargetID); set => TargetID = UnitRegistry.GetIdByAvatar(value); }
    public Unit Source { get => UnitRegistry.GetAvatar(SourceID); set => SourceID = UnitRegistry.GetIdByAvatar(value); }

    public DamageBundle FinalDamage;
    public bool IsCritical;
    public DamageOutcome Outcome;
}

public struct HealEventContext
{
    public BattleState Context;
    public int TargetID;
    public int SourceID;
    public int HealAmount;

    public Unit Target { get => UnitRegistry.GetAvatar(TargetID); set => TargetID = UnitRegistry.GetIdByAvatar(value); }
}

public struct DeathEventContext
{
    public BattleState Context; public int DeadUnitID;
    public int KillerID;

    public DeathEventContext(BattleState context, int deadUnitID, int killerID)
    {
        this.Context = context;
        this.DeadUnitID = deadUnitID;
        this.KillerID = killerID;
    }

    public Unit DeadUnit { get => UnitRegistry.GetAvatar(DeadUnitID); set => DeadUnitID = UnitRegistry.GetIdByAvatar(value); }
    public Unit Killer { get => UnitRegistry.GetAvatar(KillerID); set => KillerID = UnitRegistry.GetIdByAvatar(value); }
}

public struct SurfaceChangeContext
{
    public Node2D Node;
    public SurfaceType OldSurface;
    public SurfaceType NewSurface;
}

public struct ActiveUnitSwitchContext
{
    public Unit PrevUnit; public Unit CurrentUnit;

    public ActiveUnitSwitchContext(Unit prevUnit, Unit currentUnit)
    {
        this.PrevUnit = prevUnit;
        this.CurrentUnit = currentUnit;
    }
}

public struct EquipmentChangeContext
{
    public Unit Owner;
    public int SlotIndex; public int OldEqUUID; public int NewEqUUID;
}

public static class CombatEvent
{
    public static event Action OnCombatPreStart;

    public static void TriggerCombatPreStart() => OnCombatPreStart?.Invoke();

    public static event Action OnCombatStarted;

    public static void TriggerCombatStarted() => OnCombatStarted?.Invoke();

    public static event Action OnCombatPreEnd;

    public static void TriggerCombatPreEnd() => OnCombatPreEnd?.Invoke();

    public static event Action OnCombatEnded;

    public static void TriggerCombatEnded() => OnCombatEnded?.Invoke();

    public static event Action<int> OnAddUnitToOngoingCombat;

    public static void TriggerAddUnitToOngoingCombat(int battleID) => OnAddUnitToOngoingCombat?.Invoke(battleID);

    public static event Action OnGameOverRequested;

    public static void TriggerGameOver() => OnGameOverRequested?.Invoke();

    public static event Action<int> OnRoundPreStart;

    public static void TriggerRoundPreStart(int roundIndex) => OnRoundPreStart?.Invoke(roundIndex);

    public static event Action<int> OnRoundStarted;

    public static void TriggerRoundStarted(int roundIndex) => OnRoundStarted?.Invoke(roundIndex);

    public static event Action<int> OnRoundPreEnd;

    public static void TriggerRoundPreEnd(int roundIndex) => OnRoundPreEnd?.Invoke(roundIndex);

    public static event Action<int> OnRoundEnded;

    public static void TriggerRoundEnded(int roundIndex) => OnRoundEnded?.Invoke(roundIndex);

    public static event Action<Unit> OnTurnPreStart;

    public static void TriggerTurnPreStart(Unit unit) => OnTurnPreStart?.Invoke(unit);

    public static event Action<Unit> OnTurnStarted;

    public static void TriggerTurnStarted(Unit unit) => OnTurnStarted?.Invoke(unit);

    public static event Action<Unit> OnTurnPreEnd;

    public static void TriggerTurnPreEnd(Unit unit) => OnTurnPreEnd?.Invoke(unit);

    public static event Action<Unit> OnTurnEnded;

    public static void TriggerTurnEnded(Unit unit) => OnTurnEnded?.Invoke(unit);

    public static event Action<Unit> OnDelayedTurnPreStart;

    public static void TriggerDelayedTurnPreStart(Unit unit) => OnDelayedTurnPreStart?.Invoke(unit);

    public static event Action<Unit> OnDelayedTurnStarted;

    public static void TriggerDelayedTurnStarted(Unit unit) => OnDelayedTurnStarted?.Invoke(unit);

    public static event Action<Unit> OnDelayedTurnPreEnd;

    public static void TriggerDelayedTurnPreEnd(Unit unit) => OnDelayedTurnPreEnd?.Invoke(unit);

    public static event Action<Unit> OnDelayedTurnEnded;

    public static void TriggerDelayedTurnEnded(Unit unit) => OnDelayedTurnEnded?.Invoke(unit);

    public static event Action<SurfaceChangeContext> OnNodeSurfaceChanged;

    public static void TriggerNodeSurfaceChanged(SurfaceChangeContext context) => OnNodeSurfaceChanged?.Invoke(context);

    public static event Action<ActiveUnitSwitchContext> OnActiveUnitSwitched;

    public static void TriggerActiveUnitSwitched(ActiveUnitSwitchContext context) => OnActiveUnitSwitched?.Invoke(context);

    public static event Action<EquipmentChangeContext> OnUnitEquipmentChanged;

    public static void TriggerUnitEquipmentChanged(EquipmentChangeContext context) => OnUnitEquipmentChanged?.Invoke(context);

    public static event Action<Unit> OnUnitStateChanged;

    public static void TriggerUnitStateChanged(Unit unit) => OnUnitStateChanged?.Invoke(unit);

    public static event Action<RollContext> OnRollIntentBroadcast;

    public static void TriggerRollIntentBroadcast(RollContext context) => OnRollIntentBroadcast?.Invoke(context);

    public static event Action<DamageContext> OnDamageIntentBroadcast;

    public static void TriggerDamageIntentBroadcast(DamageContext context) => OnDamageIntentBroadcast?.Invoke(context);

    public static event Action<DamageEventContext> OnUnitTookDamage;

    public static void TriggerUnitTookDamage(DamageEventContext context)
    {
        OnUnitTookDamage?.Invoke(context);
    }

    public static event Action<Unit, Unit, EventManager.InputIntentEventArgs> OnUnitAboutToDie;

    public static void TriggerUnitAboutToDie(Unit killer, Unit dyingUnit, EventManager.InputIntentEventArgs args) => OnUnitAboutToDie?.Invoke(killer, dyingUnit, args);

    public static event Action<DeathEventContext> OnUnitDied;

    public static void TriggerUnitDied(DeathEventContext context)
    {
        OnUnitDied?.Invoke(context);
    }

    public static event Action<HealEventContext> OnUnitHealed;

    public static void TriggerUnitHealed(HealEventContext context)
    {
        OnUnitHealed?.Invoke(context);
    }

    public struct ReviveEventContext
    {
        public BattleState Context;
        public int RevivedUnitID;
        public Unit RevivedUnit { get => UnitRegistry.GetAvatar(RevivedUnitID); set => RevivedUnitID = UnitRegistry.GetIdByAvatar(value); }
    }

    public static event Action<ReviveEventContext> OnUnitRevived;

    public static void TriggerUnitRevived(ReviveEventContext context)
    {
        OnUnitRevived?.Invoke(context);
    }

    public static event Action<int> OnTurnOrderPortraitClicked;

    public static void TriggerTurnOrderPortraitClicked(int battleID) => OnTurnOrderPortraitClicked?.Invoke(battleID);

    public static event Action<int, FixedList32Bytes<int>> OnCorpseCleanupRequested;

    public static void TriggerCorpseCleanupRequested(int pos, FixedList32Bytes<int> itemUUIDs)
        => OnCorpseCleanupRequested?.Invoke(pos, itemUUIDs);

    public static event Action<LootBagState> OnLootBagSpawned;

    public static void TriggerLootBagSpawned(LootBagState bag) => OnLootBagSpawned?.Invoke(bag);

    public static event Action<int> OnCombatLogPrintRequested;

    public static void TriggerCombatLogPrintRequested(int historyID)
    {
        OnCombatLogPrintRequested?.Invoke(historyID);
    }
}