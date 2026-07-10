using UnityEngine;

public class UIRouter : MonoBehaviour
{
    public static UIRouter Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        CombatEvent.OnCombatStarted += HandleCombatStateChanged;
        CombatEvent.OnCombatEnded += HandleCombatStateChanged;

        CombatEvent.OnActiveUnitSwitched += HandleFocusSwitched;

        ExplorationEvent.OnLootBagOpenRequested += HandleLootBagOpenRequested;

        EventManager.OnAllUICloseRequested += HandleAllUIClose;

        EventManager.OnCharacterPanelToggleRequested += HandleCharacterPanelToggleRequested;
    }

    private void OnDisable()
    {
        CombatEvent.OnCombatStarted -= HandleCombatStateChanged;
        CombatEvent.OnCombatEnded -= HandleCombatStateChanged;
        CombatEvent.OnActiveUnitSwitched -= HandleFocusSwitched;
        ExplorationEvent.OnLootBagOpenRequested -= HandleLootBagOpenRequested;
        EventManager.OnAllUICloseRequested -= HandleAllUIClose;
        EventManager.OnCharacterPanelToggleRequested -= HandleCharacterPanelToggleRequested;
    }

    private void Start()
    {
        EvaluateCurrentContext();
    }

    private async void HandleCharacterPanelToggleRequested(Unit unit)
    {
        if (CharacterPanelUI.Instance != null && CharacterPanelUI.Instance.gameObject.activeInHierarchy)
        {
            UIManager.Instance.Hide<CharacterPanelUI>();
        }
        else
        {
            CharacterPanelUI panel = await UIManager.Instance.ShowAsync<CharacterPanelUI>();
            if (panel != null)
            {
                panel.Setup(unit);
            }
        }
    }

    private void HandleCombatStateChanged()
    {
        EvaluateCurrentContext();
    }

    private void HandleFocusSwitched(ActiveUnitSwitchContext ctx)
    {
        if (ctx.CurrentUnit == null) return;

        EvaluateCurrentContext();
    }

    [ContextMenu("Force Evaluate UI Context")]
    private void EvaluateCurrentContext()
    {
        if (TurnManager.Instance == null || UIManager.Instance == null) return;

        UIContext targetContext = UIContext.Exploration;

        if (TurnManager.Instance.currentState == GameState.Combat)
        {
            Unit currentFocus = TurnManager.Instance.currentUnit;

            if (currentFocus != null)
            {
                bool isTargetInCombat = TurnManager.Instance.RealBattleState.IsInCombat(currentFocus.battleID);

                if (isTargetInCombat)
                {
                    targetContext = UIContext.Combat;
                }
                else
                {
                    targetContext = UIContext.Exploration;
                }
            }
            else
            {
                targetContext = UIContext.Combat;
            }
        }

        UIManager.Instance.ApplyContext(targetContext);
    }

    public void RequestContext(UIContext context)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ApplyContext(context);
        }
    }

    private async void HandleLootBagOpenRequested(LootBagState bagState)
    {
        Debug.Log($"<color=orange>[UIRouter]</color> 听到了开袋请求！袋子ID: {bagState.BagID}, 里面的数据容量: {bagState.ContainerData?.capacity}");

        LootBagUI lootUI = await UIManager.Instance.ShowAsync<LootBagUI>();

        if (lootUI != null)
        {
            Debug.Log("<color=orange>[UIRouter]</color> 成功拿到了 LootBagUI 实例，准备注入数据！");
            lootUI.SetupData(bagState);
        }
        else
        {
            Debug.LogError("[UIRouter] 战利品界面唤出失败！UI 实例为 null！");
        }
    }

    private void HandleAllUIClose()
    {
        UIManager.Instance.Hide<LootBagUI>();
    }
}