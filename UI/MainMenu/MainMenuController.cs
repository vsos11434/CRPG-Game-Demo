using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("🎮 核心配置")]
    [Tooltip("新游戏开始时跳转的初始世界场景名称")]
    [SerializeField] private string _newGameSceneName;

    [Header("🎯 UI 按钮引用")]
    [SerializeField] private Button _startGameButton;

    [SerializeField] private Button _loadGameButton;
    [SerializeField] private Button _quitGameButton;
    [SerializeField] private Button _settingsButton;

    [Header("🎬 表现层引用")]
    [Tooltip("用于新游戏开场的过场动画画布预制体 (带有渐隐渐现/DOTween 逻辑)")]
    [SerializeField] private TransitionManager _transitionManagerPrefab;

    private List<Button> _allMenuButtons = new List<Button>();

    private void Awake()
    {
        if (_startGameButton != null) _allMenuButtons.Add(_startGameButton);
        if (_loadGameButton != null) _allMenuButtons.Add(_loadGameButton);
        if (_quitGameButton != null) _allMenuButtons.Add(_quitGameButton);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(OnSettingsClicked);
    }

    private void Start()
    {
        if (_startGameButton != null) _startGameButton.onClick.AddListener(OnStartGameClicked);
        else Debug.LogError("【MainMenuController】开始游戏按钮 (Start Game Button) 未赋值！");

        if (_loadGameButton != null) _loadGameButton.onClick.AddListener(OnLoadGameClicked);
        else Debug.LogError("【MainMenuController】读取游戏按钮 (Load Game Button) 未赋值！");

        if (_quitGameButton != null) _quitGameButton.onClick.AddListener(OnQuitGameClicked);

        AudioEvent.TriggerBGMPlayRequested(BGMState.MainMenu);
    }

    private void OnStartGameClicked()
    {
        SetAllButtonsInteractable(false);

        if (string.IsNullOrEmpty(_newGameSceneName))
        {
            Debug.LogError("【MainMenuController】跳转失败：_newGameSceneName 为空，请在 Inspector 中填写初始关卡名！");
            SetAllButtonsInteractable(true); return;
        }

        Debug.Log($"<color=green>[主菜单]</color> 正在开启新纪元，准备前往场景: {_newGameSceneName}");

        if (_transitionManagerPrefab != null)
        {
            TransitionManager manager = Instantiate(_transitionManagerPrefab);
            manager.StartTransition(_newGameSceneName, CleanUpOldGameState);
        }
        else
        {
            Debug.LogWarning("【MainMenuController】未检测到过场预制体，执行普通的同步硬切加载。");
            CleanUpOldGameState();
            SceneManager.LoadScene(_newGameSceneName);
        }
    }

    private void OnLoadGameClicked()
    {
        Debug.Log("<color=yellow>[主菜单]</color> 玩家请求打开档案库...");

        SaveLoadController.Instance.OpenPanel(SaveLoadMode.Load);
    }

    private void OnQuitGameClicked()
    {
        Debug.Log("<color=red>[主菜单]</color> 正在安全退出游戏程序...");

        SetAllButtonsInteractable(false);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; #else
        Application.Quit(); #endif
    }

    private void OnSettingsClicked()
    {
        Debug.Log("<color=cyan>[主菜单]</color> 玩家请求打开设置面板...");

        UIManager.Instance.ShowAsync<UISettingsPanel>().Forget();
    }

    private void SetAllButtonsInteractable(bool interactable)
    {
        foreach (var btn in _allMenuButtons)
        {
            if (btn != null)
            {
                btn.interactable = interactable;
            }
        }
    }

    private void OnDestroy()
    {
        if (_startGameButton != null) _startGameButton.onClick.RemoveListener(OnStartGameClicked);
        if (_loadGameButton != null) _loadGameButton.onClick.RemoveListener(OnLoadGameClicked);
        if (_quitGameButton != null) _quitGameButton.onClick.RemoveListener(OnQuitGameClicked);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsClicked);
    }

    private void CleanUpOldGameState()
    {
        Debug.Log("<color=cyan>[主菜单]</color> 开始清洗上局游戏残留数据...");

        GameManager.InitializeAllRegistries();

        UnitRegistry.ResetForPlayMode();

        GlobalStateRegistry.PartyRoster = new PartyRosterState();
        GlobalStateRegistry.ExplorationTargets.ClearAll();
    }
}