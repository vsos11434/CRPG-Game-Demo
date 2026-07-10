using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    private void Awake()
    {
        Instance = this;
        UnitTemplateDatabase.Dispose();
        InitializeAllRegistries();
    }

    private void OnDestroy()
    {
        RuntimeItemManager.Dispose();
        AffixRegistry.Dispose();
        AIEvaluationConfigRegistry.Dispose();
        SpellRegistry.Dispose();
        UnitFactRegistry.Dispose();
        UnitTemplateDatabase.Dispose();
    }

    public static void InitializeAllRegistries()
    {
        Debug.Log("<color=magenta>开始全局注册表洗胃...</color>");
        UnitTemplateDatabase.Dispose();
        UnitTemplateDatabase.Initialize();

        RuntimeItemManager.Initialize();
        AffixRegistry.Initialize();
        AIEvaluationConfigRegistry.Initialize();
        SpellRegistry.Initialize();
        UnitFactRegistry.Initialize();
    }

    public static void SafeReturnToMainMenu(string mainMenuSceneName, TransitionManager transitionPrefab = null)
    {
        if (transitionPrefab != null)
        {
            TransitionManager manager = Instantiate(transitionPrefab);
            manager.StartTransition(mainMenuSceneName, () =>
            {
                ExecuteGlobalCleanup();
            });
        }
        else
        {
            ExecuteGlobalCleanup();
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }

    private static void ExecuteGlobalCleanup()
    {
        Debug.Log("<color=cyan>[GameManager]</color> 执行全局数据大扫除...");

        InitializeAllRegistries();
        UnitRegistry.ResetForPlayMode();
        GlobalStateRegistry.PartyRoster = new PartyRosterState();
        GlobalStateRegistry.ExplorationTargets.ClearAll();
    }
}