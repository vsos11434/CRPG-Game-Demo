using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameOverController : MonoBehaviour
{
    [Header("转场与场景配置")]
    [Tooltip("主菜单的场景名称")]
    [SerializeField] private string _mainMenuSceneName = "MainMenu";

    [Tooltip("切换场景时使用的黑幕/过场预制体 (可选)")]
    [SerializeField] private TransitionManager _transitionPrefab;

    [Header("表现层配置")]
    [Tooltip("全队阵亡后，在屏幕上停留多久才开始切场景？(秒)")]
    [SerializeField] private float _delayBeforeTransition = 2.5f;

    [Tooltip("Game Over的纯UI面板 (比如一个写着'全军覆没'的Canvas Group)，触发时会自动激活")]
    [SerializeField] private GameObject _gameOverUIPanel;

    private bool _isGameOverTriggered = false;

    private void OnEnable()
    {
        CombatEvent.OnGameOverRequested += HandleGameOverRequested;
    }

    private void OnDisable()
    {
        CombatEvent.OnGameOverRequested -= HandleGameOverRequested;
    }

    private void HandleGameOverRequested()
    {
        if (_isGameOverTriggered) return;
        _isGameOverTriggered = true;

        Debug.Log("<color=red>[GameOverController]</color> 接收到 Game Over 信号，准备播放全军覆没序列...");

        StartCoroutine(GameOverSequenceRoutine());
    }

    private IEnumerator GameOverSequenceRoutine()
    {
        if (_gameOverUIPanel != null) _gameOverUIPanel.SetActive(true);

        yield return new WaitForSeconds(_delayBeforeTransition);

        if (_gameOverUIPanel != null) _gameOverUIPanel.SetActive(false);

        _isGameOverTriggered = false;

        GameManager.SafeReturnToMainMenu(_mainMenuSceneName, _transitionPrefab);
    }

    private void ExecuteReturnToMainMenu()
    {
        if (_transitionPrefab != null)
        {
            TransitionManager manager = Instantiate(_transitionPrefab);

            manager.StartTransition(_mainMenuSceneName, PerformGlobalCleanup);
        }
        else
        {
            PerformGlobalCleanup();
            SceneManager.LoadScene(_mainMenuSceneName);
        }
    }

    private void PerformGlobalCleanup()
    {
        Debug.Log("<color=cyan>[GameOverController]</color> 正在退回主菜单，执行全局数据大扫除...");

        GameManager.InitializeAllRegistries();
        UnitRegistry.ResetForPlayMode();
        GlobalStateRegistry.PartyRoster = new PartyRosterState();
        GlobalStateRegistry.ExplorationTargets.ClearAll();

        if (_gameOverUIPanel != null)
        {
            _gameOverUIPanel.SetActive(false);
        }

        _isGameOverTriggered = false;
    }
}