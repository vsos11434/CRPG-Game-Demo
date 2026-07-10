using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;

[UIRoute(UIContext.Global, autoOpen: false)]
public class SystemMenuController : MonoBehaviour, IUIContract
{
    [Header("References")]
    [SerializeField] private SystemMenuPanelUI _panelUI;

    [Header("Scene Settings")]
    [Tooltip("主菜单场景的名称，用于返回主菜单功能")]
    [SerializeField] private string _mainMenuSceneName = "MainMenu";

    [Tooltip("切换场景用的过场黑幕")]
    [SerializeField] private TransitionManager _transitionPrefab;

    [field: SerializeField, LabelText("UI 层级")]
    public UILayer UILayer { get; set; } = UILayer.SystemMenu;

    [field: SerializeField, LabelText("UI GameObject")]
    public GameObject GameObject { get; set; }

    [field: SerializeField, LabelText("UI Transform")]
    public Transform Transform { get; set; }

    [field: SerializeField, LabelText("UI IsEscapable")]
    public bool IsEscapable { get; set; } = true;

    private bool _isMenuOpen = false;

    public void Open()
    {
        gameObject.SetActive(true); _isMenuOpen = true;

        List<SystemMenuItemData> menuData = new List<SystemMenuItemData>
        {
            new SystemMenuItemData(MenuActionType.SaveGame,  TextKeys.SystemMenuSaveGame, true),
            new SystemMenuItemData(MenuActionType.LoadGame,  TextKeys.SystemMenuLoadGame, true),
            new SystemMenuItemData(MenuActionType.Settings,  TextKeys.SystemMenuSettings, true),
            new SystemMenuItemData(MenuActionType.ReturnToTitle, TextKeys.SystemMenuReturnToTitle, true),
            new SystemMenuItemData(MenuActionType.ExitGame,  TextKeys.SystemMenuExitGame, true),
            new SystemMenuItemData(MenuActionType.CloseMenu, TextKeys.SystemMenuResume,   true)
        };

        _panelUI.ShowMenu(menuData, HandleMenuItemSelected);

        EventManager.TriggerSystemBusyStateChanged(true);
    }

    public void Close()
    {
        if (!_isMenuOpen) return;

        _isMenuOpen = false;
        _panelUI.HideMenu();

        EventManager.TriggerSystemBusyStateChanged(false);
        gameObject.SetActive(false);
    }

    public void Refresh()
    {
    }

    private void HandleMenuItemSelected(MenuActionType actionType)
    {
        Debug.Log($"[SystemMenu] 执行操作: {actionType}");

        switch (actionType)
        {
            case MenuActionType.SaveGame:
                UIManager.Instance.Hide<SystemMenuController>();
                SaveLoadController.Instance.OpenPanel(SaveLoadMode.Save);
                break;

            case MenuActionType.LoadGame:
                UIManager.Instance.Hide<SystemMenuController>();
                SaveLoadController.Instance.OpenPanel(SaveLoadMode.Load);
                break;

            case MenuActionType.Settings:
                UIManager.Instance.Hide<SystemMenuController>();
                UIManager.Instance.ShowAsync<UISettingsPanel>().Forget();
                break;

            case MenuActionType.CloseMenu:
                UIManager.Instance.Hide<SystemMenuController>();
                break;

            case MenuActionType.ReturnToTitle:
                UIManager.Instance.Hide<SystemMenuController>();

                GameManager.SafeReturnToMainMenu(_mainMenuSceneName, _transitionPrefab);
                break;

            case MenuActionType.ExitGame:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }
}