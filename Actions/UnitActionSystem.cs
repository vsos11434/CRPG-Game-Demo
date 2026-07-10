using UnityEngine;

public class UnitActionSystem : MonoBehaviour, IActionContext
{
    public static UnitActionSystem Instance;

    [Header("状态监控 (State Pattern)")]
    public IActionSystemState currentState { get; private set; }

    public ref BattleState battleState => ref TurnManager.Instance.RealBattleState;
    public BaseAction selectedAction; public Unit selectedUnit;
    public ActionPayload currentPayload;
    public BaseAction SelectedAction => selectedAction;
    public Unit SelectedUnit => selectedUnit;
    public ActionPayload CurrentPayload { get => currentPayload; set => currentPayload = value; }

    public IActionSystemState CurrentState => currentState;

    private bool isSystemBusy = false;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        TransitionToState(new IdleUnitActionState(this));
    }

    private void OnEnable()
    {
        EventManager.OnCancel_LowPriority += HandleGameplayCancel;
        EventManager.OnConfirm_HighPriority += HandleGameplayConfirm;

        EventManager.OnEditModeStateChanged += HandleEditModeStateChanged;

        CombatEvent.OnTurnStarted += HandleTurnStarted;
        EventManager.OnCharacterPanelToggleRequested += HandleCharacterPanelToggled;

        EventManager.OnUIActionClicked += HandleUIActionClicked_Wrapper;
        EventManager.OnActionSelectIntended += HandleActionSelectIntended_Wrapper;
        EventManager.OnActionIntentReceived += HandleActionIntentReceived_Wrapper;

        EventManager.OnSystemBusyStateChanged += HandleSystemBusyStateChanged;

        CombatEvent.OnActiveUnitSwitched += HandleActiveUnitSwitched;
        ExplorationEvent.OnExplorationLeaderChanged += HandleExplorationLeaderChanged;
    }

    private void OnDisable()
    {
        EventManager.OnCancel_LowPriority -= HandleGameplayCancel;
        EventManager.OnConfirm_HighPriority -= HandleGameplayConfirm;

        EventManager.OnEditModeStateChanged -= HandleEditModeStateChanged;

        CombatEvent.OnTurnStarted -= HandleTurnStarted;

        EventManager.OnCharacterPanelToggleRequested -= HandleCharacterPanelToggled;

        EventManager.OnUIActionClicked -= HandleUIActionClicked_Wrapper;
        EventManager.OnActionSelectIntended -= HandleActionSelectIntended_Wrapper;
        EventManager.OnActionIntentReceived -= HandleActionIntentReceived_Wrapper;

        EventManager.OnSystemBusyStateChanged -= HandleSystemBusyStateChanged;

        CombatEvent.OnActiveUnitSwitched -= HandleActiveUnitSwitched;
        ExplorationEvent.OnExplorationLeaderChanged -= HandleExplorationLeaderChanged;
    }

    private void Update()
    {
        if (isSystemBusy)
        {
            return;
        }

        currentState?.HandleUpdate();
    }

    private void HandleExplorationLeaderChanged(int oldLeaderID, int newLeaderID)
    {
        Unit newLeader = UnitRegistry.GetAvatar(newLeaderID);
        if (newLeader == null || newLeader.controller != UnitController.Player) return;

        Debug.Log($"[状态机] 探索模式队长切换，同步移交动作权限: {newLeader.unitName}");

        selectedUnit = newLeader;
        selectedAction = null;
        currentPayload = default(ActionPayload);

        TransitionToState(new IdleUnitActionState(this));
    }

    private void HandleSystemBusyStateChanged(bool isBusy)
    {
        isSystemBusy = isBusy;
    }

    private void HandleActionSelectIntended_Wrapper(ActionID targetID)
    {
        ActionGatewayService.TrySelectActionByID(this, targetID);
    }

    private void HandleActionIntentReceived_Wrapper(BaseAction action, ActionPayload payload)
    {
        ActionGatewayService.ProcessActionIntent(this, action, payload);
    }

    private void HandleUIActionClicked_Wrapper(BaseAction action)
    {
        if (selectedUnit != null)
        {
            ActionPayload payload = new ActionPayload(selectedUnit);
            ActionGatewayService.ProcessActionIntent(this, action, payload);
        }
    }

    private void HandleCharacterPanelToggled(Unit unit)
    {
        if (selectedAction != null || currentState is WaitingForSelectionUnitActionState)
        {
            SetSelectedAction(null);
        }
    }

    private void HandleTurnStarted(Unit currentTurnUnit)
    {
    }

    private void HandleActiveUnitSwitched(ActiveUnitSwitchContext context)
    {
        Unit newUnit = context.CurrentUnit;

        if (newUnit == null || !(newUnit.GetStateRef().controller == UnitController.Player)) return;

        Debug.Log($"[状态机] 焦点热切换: {selectedUnit?.unitName} -> {newUnit.unitName}。保留历史栈！");

        selectedUnit = newUnit;

        selectedAction = null;
        currentPayload = default(ActionPayload);

        TransitionToState(new IdleUnitActionState(this));
    }

    private void HandleGameplayCancel(EventManager.InputIntentEventArgs args)
    {
        if (isSystemBusy) return;
        if (args.Handled) return;
        currentState?.HandleCancel(args);
    }

    private void HandleGameplayConfirm(EventManager.InputIntentEventArgs args)
    {
        if (isSystemBusy) return;
        currentState?.HandleConfirm(args);
    }

    public void TransitionToState(IActionSystemState newState)
    {
        currentState?.Exit();
        currentState = newState;
        currentState?.Enter();
    }

    private void ResetSystemState(Unit newUnit)
    {
        Debug.Log($"[System] 检测到回合切换: {selectedUnit?.unitName} -> {newUnit.unitName}。重置 UnitActionSystem 状态。");

        selectedUnit = newUnit;

        selectedAction = null;

        History.ClearHistory();

        CloseInventoryOrEquipmentPanel();

        TransitionToState(new IdleUnitActionState(this));
    }

    public ActionHistorySystem History => ActionHistorySystem.Instance;

    public Node2D GetHoveredNode()
    {
        if (PlayerInputManager.Instance == null || Camera.main == null || TurnManager.Instance?.grid == null)
            return null;

        Vector2 mouseScreenPos = PlayerInputManager.Instance.GetPointerPosition();
        Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        mouseWorldPos.z = 0;

        return TurnManager.Instance.grid.NodeFromWorldPoint(mouseWorldPos);
    }

    public void CloseInventoryOrEquipmentPanel()
    {
        EventManager.TriggerAllUICloseRequested();
    }

    public void AttemptSetAction(BaseAction action)
    {
        if (action == null) return;

        SetSelectedAction(action);
    }

    public void SetSelectedAction(BaseAction action)
    {
        if (action != null && currentState is HybridSelectionUnitActionState hybridState && hybridState.PendingAction == action)
        {
            Debug.Log($"[状态机] 混合动作 {action.actionID} 更新了载荷，保持 Hybrid 瞄准状态。");
            return;
        }

        selectedAction = action;

        if (action != null)
        {
            if (action.HasOptionalItemPayload)
            {
                TransitionToState(new HybridSelectionUnitActionState(this, action));
            }
            else
            {
                TransitionToState(new ActionSelectedUnitActionState(this));
            }
        }
        else
        {
            currentPayload = default(ActionPayload);

            if (ActionHistorySystem.Instance.HasHistory)
                TransitionToState(new PostMoveUnitActionState(this));
            else
                TransitionToState(new IdleUnitActionState(this));
        }

        EventManager.TriggerSelectedActionChanged(action);
    }

    private void HandleEditModeStateChanged(bool isEditing)
    {
        if (isEditing)
        {
            if (selectedAction != null || currentState is WaitingForSelectionUnitActionState)
            {
                SetSelectedAction(null);
            }

            CloseInventoryOrEquipmentPanel();
        }
    }
}