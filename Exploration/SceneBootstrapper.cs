using Cysharp.Threading.Tasks;
using UnityEngine;

public class SceneBootstrapper : MonoBehaviour
{
    private Unit[] cachedSceneUnits;

    private void Start()
    {
        if (SaveSystem.SaveLoadManager.IsLoadingGame)
        {
            Debug.Log("<color=green>[引导程序]</color> 检测到正在读档，Bootstrapper 主动挂起，交由 SaveLoadManager 接管世界。");
            return;
        }

        cachedSceneUnits = FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        InitSandbox();

        RegisterEntitiesToSandbox();

        BuildPartyRoster();

        WakeUpDependentSystems();
    }

    private void InitSandbox()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.InitializeWorldSandbox();
        }
    }

    private void RegisterEntitiesToSandbox()
    {
        if (TurnManager.Instance == null) return;

        foreach (Unit unit in cachedSceneUnits)
        {
            if (unit.globalID == 0)
            {
                unit.ForceRegisterIfNeeded();
            }

            TurnManager.Instance.RegisterUnitToSandbox(unit);
        }

        BattleStateUtility.RebuildAllStatsAndRefillResources(ref TurnManager.Instance.RealBattleState);
    }

    private void BuildPartyRoster()
    {
        bool needsRosterInit = GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.Length == 0;
        if (!needsRosterInit) return;

        bool leaderSet = false;
        Unit leaderUnit = null;

        foreach (Unit unit in cachedSceneUnits)
        {
            if (unit.controller == UnitController.Player)
            {
                GlobalStateRegistry.PartyRoster.AddMember(unit.globalID);
                if (!leaderSet)
                {
                    GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID = unit.globalID;
                    leaderUnit = unit;
                    leaderSet = true;
                }
            }
        }

        if (leaderUnit != null && TurnManager.Instance != null)
        {
            TurnManager.Instance.RealBattleState.currentTurnUnitID = leaderUnit.battleID;
            leaderUnit.isTurnActive = true;

            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = null,
                CurrentUnit = leaderUnit
            });

            Debug.Log($"<color=cyan>[引导程序]</color> 探索模式初始焦点已分配给领队：{leaderUnit.unitName}");
        }

        DeployPartyRosterUI().Forget();
    }

    private async UniTaskVoid DeployPartyRosterUI()
    {
    }

    private void WakeUpDependentSystems()
    {
        ExplorationEvent.TriggerWorldSystemsWakeUp();

        foreach (Unit unit in cachedSceneUnits)
        {
            if (unit.TryGetComponent<EnemyVisionProfile>(out var visionProfile))
            {
                visionProfile.NotifyVisionChanged();
            }
        }

        AudioEvent.TriggerBGMPlayRequested(BGMState.Exploration);
    }
}

public enum Scene
{
    Random = 1,
    SampleLevel = 2,
}

public struct SceneData
{
    public Scene Scene;
    public bool IsFixedScene => Scene != Scene.Random;

    public SceneData(Scene scene)
    {
        Scene = scene;
    }
}