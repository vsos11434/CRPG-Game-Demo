using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using static EventManager;

public enum HostileIntentType : byte
{
    Spotted, ActionProvoked, DebuffApplied, DialogProvoked
}

public struct VisionPayload
{
    public int SourceBattleID;
    public int SpotterBattleID;

    public VisionPayload(int sourceBattleID, int spotterBattleID)
    {
        SourceBattleID = sourceBattleID;
        SpotterBattleID = spotterBattleID;
    }
}

[StructLayout(LayoutKind.Explicit)]
public struct HostileIntent
{
    [FieldOffset(0)] public ActionPayload ActionPayload;
    [FieldOffset(0)] public VisionPayload VisionPayload;
}

public struct HostileIntentContext
{
    public HostileIntentType IntentType;
    public HostileIntent HostileIntent;

    private void Initialize(VisionPayload vision)
    {
        IntentType = HostileIntentType.Spotted;
        HostileIntent = new HostileIntent { VisionPayload = vision };
    }

    public void Initialize(ActionPayload action)
    {
        IntentType = HostileIntentType.ActionProvoked;
        HostileIntent = new HostileIntent { ActionPayload = action };
    }

    public HostileIntentContext(VisionPayload vision) : this()
    {
        Initialize(vision);
    }

    public HostileIntentContext(ActionPayload action) : this()
    {
        Initialize(action);
    }
}

public static class ExplorationEvent
{
    public static event Action<PartyFormationMode, PartyFormationMode> OnFormationModeChanged;

    public static void TriggerFormationModeChanged(PartyFormationMode oldMode, PartyFormationMode newMode)
        => OnFormationModeChanged?.Invoke(oldMode, newMode);

    public static event Action<int, Node2D> OnExplorationNodeReached;

    public static void TriggerExplorationNodeReached(int globalID, Node2D node)
        => OnExplorationNodeReached?.Invoke(globalID, node);

    public static event Action OnExplorationHalted;

    public static void TriggerExplorationHalted()
        => OnExplorationHalted?.Invoke();

    public static event Action<int> OnEnemyVisionDirty;

    public static void TriggerEnemyVisionDirty(int enemyGlobalID)
        => OnEnemyVisionDirty?.Invoke(enemyGlobalID);

    public static event Action<int, int> OnExplorationLeaderChanged;

    public static void TriggerExplorationLeaderChanged(int oldLeaderID, int newLeaderID)
        => OnExplorationLeaderChanged?.Invoke(oldLeaderID, newLeaderID);

    public static event Action<LootBagState> OnLootBagOpenRequested;

    public static void TriggerLootBagOpenRequested(LootBagState bagState)
        => OnLootBagOpenRequested?.Invoke(bagState);

    public static event Action<int> OnLootBagDestroyed;

    public static void TriggerLootBagDestroyed(int bagID)
        => OnLootBagDestroyed?.Invoke(bagID);

    public static event Action<InputIntentEventArgs> OnInteract_UI; public static event Action<InputIntentEventArgs> OnInteract_HighPriority; public static event Action<InputIntentEventArgs> OnInteract_MidPriority; public static event Action<InputIntentEventArgs> OnInteract_LowPriority;

    public static void TriggerInteractIntended()
    {
        var args = new InputIntentEventArgs();

        if (PlayerInputManager.Instance.IsPointerOverUI)
        {
            OnInteract_UI?.Invoke(args);
            return;
        }

        OnInteract_HighPriority?.Invoke(args);
        if (args.Handled) return;

        OnInteract_MidPriority?.Invoke(args);
        if (args.Handled) return;

        OnInteract_LowPriority?.Invoke(args);
    }

    public static event Action<IEnumerable<int2>> OnGlobalVisionMapUpdated;

    public static void TriggerGlobalVisionMapUpdated(IEnumerable<int2> visionTiles)
        => OnGlobalVisionMapUpdated?.Invoke(visionTiles);

    public static event Action<float> OnExplorationTick;

    public static void TriggerExplorationTick(float probability)
        => OnExplorationTick?.Invoke(probability);

    public static event Action<HostileIntentContext> OnHostileIntentCreated;

    public static void TriggerHostileIntent(HostileIntentContext context)
    {
        OnHostileIntentCreated?.Invoke(context);
    }

    public static event Action OnWorldSystemsWakeUpRequested;

    public static void TriggerWorldSystemsWakeUp() => OnWorldSystemsWakeUpRequested?.Invoke();
}