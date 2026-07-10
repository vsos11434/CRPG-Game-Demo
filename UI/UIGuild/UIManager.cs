using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;
using UnityEngine.AddressableAssets;

public class UIManager : SerializedMonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Required] public UIManifestSO Manifest;

    [Title("层级容器配置")]
    [InfoBox("请在此绑定各个 UILayer 对应的 RectTransform 节点")]
    [DictionaryDrawerSettings(KeyLabel = "UI 层级", ValueLabel = "挂载节点")]
    [SerializeField]
    private Dictionary<UILayer, RectTransform> _layerContainers = new Dictionary<UILayer, RectTransform>();

    [Title("运行时数据 (仅供调试)")]
    [ShowInInspector, ReadOnly, DictionaryDrawerSettings(KeyLabel = "UI Type", ValueLabel = "实例")]
    private Dictionary<Type, IUIContract> _activeUIs = new Dictionary<Type, IUIContract>();

    [ShowInInspector, ReadOnly]
    private List<IUIContract> _navigationList = new List<IUIContract>();

    [ShowInInspector, ReadOnly]
    private UIContext _currentContext = UIContext.None;

    private void OnEnable()
    {
        EventManager.OnCancel_HighestPriority += HandleCancelIntent;
    }

    private void OnDisable()
    {
        EventManager.OnCancel_HighestPriority -= HandleCancelIntent;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void Hide<T>() where T : IUIContract
    {
        Type uiType = typeof(T);
        if (_activeUIs.TryGetValue(uiType, out var ui))
        {
            ui.Close();
            _navigationList.Remove(ui);
        }
    }

    private void HandleCancelIntent(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled) return;

        bool didCloseAnyUI = GoBack();

        if (didCloseAnyUI)
        {
            args.Handled = true;
        }
    }

    public bool GoBack()
    {
        if (_navigationList.Count == 0) return false;

        for (int i = _navigationList.Count - 1; i >= 0; i--)
        {
            var ui = _navigationList[i];

            if (ui.TryInterceptCancel())
            {
                return true;
            }
        }

        int lastIndex = _navigationList.Count - 1;
        var topUI = _navigationList[lastIndex];

        _navigationList.RemoveAt(lastIndex);
        topUI.Close();
        return true;
    }

    public void ApplyContext(UIContext newContext)
    {
        if (_currentContext == newContext) return;
        _currentContext = newContext;

        if (Manifest == null) return;

        foreach (var kvp in Manifest.RouteTable)
        {
            Type uiType = kvp.Key;
            var info = kvp.Value;

            bool isMatch = (info.Context & _currentContext) != 0;
            bool isGlobal = (info.Context & UIContext.Global) != 0;

            if (isMatch || isGlobal)
            {
                if (info.AutoOpen)
                {
                    ShowAsyncInternal(uiType).Forget();
                }
                else
                {
                    Debug.Log($"[UIManager] UI {uiType} 匹配当前环境 {newContext}，但因 AutoOpen=false 未自动开启。");
                }
            }
            else
            {
                if (_activeUIs.TryGetValue(uiType, out var ui))
                {
                    ui.Close();
                }
            }
        }
    }

    private async UniTask<IUIContract> ShowAsyncInternal(Type uiType)
    {
        if (!_activeUIs.TryGetValue(uiType, out var ui))
        {
            if (!Manifest.RouteTable.TryGetValue(uiType, out var info)) return null;

            GameObject go = await info.Prefab.InstantiateAsync().ToUniTask();

            ui = go.GetComponent(uiType) as IUIContract;

            if (_layerContainers.TryGetValue(ui.UILayer, out var parent))
                go.transform.SetParent(parent, false);

            _activeUIs.Add(uiType, ui);
        }

        ui.Open();
        return ui;
    }

    public async UniTask<T> ShowAsync<T>(UILayer overrideLayer = UILayer.None) where T : MonoBehaviour, IUIContract
    {
        Type uiType = typeof(T);

        if (!_activeUIs.TryGetValue(uiType, out var ui))
        {
            if (Manifest == null || !Manifest.RouteTable.TryGetValue(uiType, out var info))
            {
                Debug.LogError($"[UIManager] 路由表中找不到 {uiType} 的配置！请检查 UIManifestSO 是否同步。");
                return null;
            }

            await UniTask.Yield();

            GameObject go = await info.Prefab.InstantiateAsync().ToUniTask();

            ui = go.GetComponent<T>();

            if (ui == null)
            {
                Debug.LogError($"[UIManager] 预制体 {go.name} 上缺少 {uiType} 组件！");
                Destroy(go);
                return null;
            }

            UILayer finalLayer = overrideLayer != UILayer.None ? overrideLayer : ui.UILayer;
            if (!_layerContainers.TryGetValue(finalLayer, out RectTransform parent))
            {
                parent = this.transform as RectTransform;
            }

            go.transform.SetParent(parent, false);
            ui.UILayer = finalLayer;

            _activeUIs.Add(uiType, ui);
        }

        if (ui.IsEscapable)
        {
            _navigationList.Remove(ui);
            _navigationList.Add(ui);
        }

        ui.Open();
        ((MonoBehaviour)ui).transform.SetAsLastSibling();

        return ui as T;
    }

    public void KillUI<T>() where T : IUIContract
    {
        Type uiType = typeof(T);
        if (_activeUIs.TryGetValue(uiType, out var ui))
        {
            ui.Close();

            _activeUIs.Remove(uiType);
            _navigationList.Remove(ui);

            Addressables.ReleaseInstance(ui.GameObject);
        }
    }

    public void KillAllUI()
    {
        foreach (var kvp in _activeUIs)
        {
            kvp.Value.Close();
            Addressables.ReleaseInstance(kvp.Value.GameObject);
        }
        _activeUIs.Clear();
        _navigationList.Clear();
    }
}