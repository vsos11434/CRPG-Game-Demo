using Sirenix.OdinInspector;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;
using UnityEngine.Pool;

[UIRoute(UIContext.Combat | UIContext.Exploration, autoOpen: true)]
public class PartyRosterPresenter : MonoBehaviour, IUIContract
{
    [field: SerializeField, LabelText("UI 层级")]
    public UILayer UILayer { get; set; }

    [field: SerializeField, LabelText("UI GameObject")]
    public GameObject GameObject { get; set; }

    [field: SerializeField, LabelText("UI Transform")]
    public Transform Transform { get; set; }

    [field: SerializeField, LabelText("UI IsEscapable")]
    public bool IsEscapable { get; set; } = false;

    [SerializeField] private PartyPortraitUI _portraitPrefab;
    [SerializeField] private RectTransform _content;
    [SerializeField] private CanvasGroup _canvasGroup;

    [Header("策划调节参数 暴露字段")]
    [SerializeField, Tooltip("头像基础高度")] private float _baseHeight = 100f;

    [SerializeField, Tooltip("头像垂直间距")] private float _gap = 15f;
    [SerializeField, Tooltip("整体排版的起始偏移")] private Vector2 _startOffset = new Vector2(20f, -20f);

    private Dictionary<int, PartyPortraitUI> _activePortraits = new Dictionary<int, PartyPortraitUI>();
    private IObjectPool<PartyPortraitUI> _portraitPool;
    private List<int> _keysToRemoveCache = new List<int>(8);

    private bool _isSaveLoadSystemBusy = false;
    private bool _shouldStopRender => _isSaveLoadSystemBusy;
    private bool _isDirty = false;

    private void Awake()
    {
        if (_canvasGroup == null)
        {
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        _portraitPool = new ObjectPool<PartyPortraitUI>(
    createFunc: () => Instantiate(_portraitPrefab, _content),
    actionOnGet: (ui) =>
    {
        ui.gameObject.SetActive(true);
        ui.transform.SetAsLastSibling();
    },
    actionOnRelease: (ui) => ui.gameObject.SetActive(false),
    actionOnDestroy: (ui) => Destroy(ui.gameObject),
                collectionCheck: true,
    defaultCapacity: 5,
    maxSize: 10
);
    }

    private void Start() => Refresh();

    private void OnEnable()
    {
        EventManager.OnPortraitClicked += HandlePortraitClicked;
        CombatEvent.OnUnitTookDamage += HandleUnitDamage;
        CombatEvent.OnUnitHealed += HandleUnitHeal;
        EventManager.OnGameLoadingStateChanged += HandleGameLoadingStateChanged;
        EventManager.OnGameLoadCompleted += HandleGameLoadCompleted;
    }

    private void OnDisable()
    {
        EventManager.OnPortraitClicked -= HandlePortraitClicked;
        CombatEvent.OnUnitTookDamage -= HandleUnitDamage;
        CombatEvent.OnUnitHealed -= HandleUnitHeal;
        EventManager.OnGameLoadingStateChanged -= HandleGameLoadingStateChanged;
        EventManager.OnGameLoadCompleted -= HandleGameLoadCompleted;
    }

    private void LateUpdate()
    {
        if (_isDirty && !_shouldStopRender)
        {
            Refresh();
            _isDirty = false;
        }
    }

    public void Open()
    {
        if (this == null || _canvasGroup == null) return;

        _canvasGroup.alpha = 1f;
        _canvasGroup.blocksRaycasts = true;
        _canvasGroup.interactable = true;
        Refresh();
    }

    public void Close()
    {
        _canvasGroup.alpha = 0f;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
    }

    [ContextMenu("Force Refresh Party UI")]
    public void Refresh()
    {
        ref PartyRosterState roster = ref GlobalStateRegistry.PartyRoster;

        _keysToRemoveCache.Clear();
        foreach (var kvp in _activePortraits)
        {
            bool exists = false;
            for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
            {
                if (roster.ActivePartyGlobalIDs[i] == kvp.Key) { exists = true; break; }
            }
            if (!exists) _keysToRemoveCache.Add(kvp.Key);
        }

        foreach (int key in _keysToRemoveCache)
        {
            ReturnToPool(_activePortraits[key]);
            _activePortraits.Remove(key);
        }

        float currentY = _startOffset.y;
        float fixedX = _startOffset.x;

        for (int i = 0; i < roster.ActivePartyGlobalIDs.Length; i++)
        {
            int globalID = roster.ActivePartyGlobalIDs[i];

            Unit avatar = UnitRegistry.GetAvatar(globalID);
            if (avatar == null) { continue; }

            ref UnitState state = ref avatar.GetStateRef();
            if (avatar == null || state.IsEmpty) continue;

            int maxHP = StatQueryPipeline.GetStat(
                ref TurnManager.Instance.RealBattleState,
                in UnitFactRegistry.GlobalFactDataMap,
                state.battleID,
                StatQueryPhase.MaxHP,
                in RuntimeItemManager.ItemDB);

            PartyPortraitUIData data = new PartyPortraitUIData(
    globalID: globalID,
    hpRatio: maxHP > 0 ? (float)state.currentHP / maxHP : 0f,
    isLeader: roster.IsLeader(globalID),
    isDead: state.isDead
);

            Vector2 targetPos = new Vector2(fixedX, currentY);
            PartyPortraitUI ui;

            if (!_activePortraits.TryGetValue(globalID, out ui))
            {
                ui = GetFromPool();
                _activePortraits[globalID] = ui;
                ui.SyncVisuals(data);

                ui.SetTargetPosition(targetPos, snapInstantly: true);
            }
            else
            {
                ui.SyncVisuals(data);
                ui.SetTargetPosition(targetPos, snapInstantly: false);
            }

            currentY -= (_baseHeight + _gap);
        }
    }

    private void OnDestroy()
    {
        if (_portraitPool != null)
        {
            _portraitPool.Clear();
        }

        _keysToRemoveCache.Clear();
        _activePortraits.Clear();
    }

    private void HandlePortraitClicked(int id) => MarkDirty();

    private void HandleUnitDamage(DamageEventContext ctx) => MarkDirty();

    private void HandleUnitHeal(HealEventContext ctx) => MarkDirty();

    private void MarkDirty()
    {
        _isDirty = true;
    }

    private void HandleGameLoadingStateChanged(bool isLoading)
    {
        _isSaveLoadSystemBusy = isLoading;

        if (!isLoading)
        {
            MarkDirty();
        }
    }

    private PartyPortraitUI GetFromPool() => _portraitPool.Get();

    private void ReturnToPool(PartyPortraitUI ui) => _portraitPool.Release(ui);

    private void HandleGameLoadCompleted(GameState loadedState)
    {
        Refresh();
    }
}