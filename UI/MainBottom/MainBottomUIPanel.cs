using Sirenix.OdinInspector;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;

[UIRoute(UIContext.Exploration | UIContext.Combat, autoOpen: true)]
public class MainBottomUIPanel : MonoBehaviour, IUIContract
{
    [field: SerializeField, LabelText("UI 层级")]
    public UILayer UILayer { get; set; } = UILayer.SystemMenu;

    [field: SerializeField, LabelText("UI GameObject")]
    public GameObject GameObject { get; set; }

    [field: SerializeField, LabelText("UI Transform")]
    public Transform Transform { get; set; }

    [field: SerializeField, LabelText("UI IsEscapable")]
    public bool IsEscapable { get; set; } = true;

    [Header("子模块引用")]
    [SerializeField] private DynamicPayloadDrawer payloadDrawer;

    [SerializeField] private BottomPanelEditController editController;

    [Header("UI References")]
    [SerializeField] private Transform mainActionRow; [SerializeField] private Transform bonusActionRow;

    [Header("动画控制核心 (DOTween)")]
    [SerializeField] private BaseAction currentSelectionAction;

    [Header("Prefabs")]
    [SerializeField] private GameObject actionSlotPrefab;

    [SerializeField] private List<ActionSlotUI> activeSlots = new List<ActionSlotUI>();
    [SerializeField] private Unit currentDisplayedUnit;

    private bool IsEditMode => editController != null && editController.IsEditMode;

    [SerializeField] private bool isItemSelectionActive = false;
    [SerializeField] private BottomPanelAnimator panelAnimator;

    [SerializeField] private bool _isSubscribed = false;

    private void Start()
    {
        if (payloadDrawer != null)
        {
            payloadDrawer.Init(panelAnimator);
        }
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    #region 契约生命周期

    public void Open()
    {
        if (this == null) return;

        gameObject.SetActive(true);

        SubscribeEvents();

        if (currentDisplayedUnit == null)
        {
            TryFetchInitialUnit();
        }

        if (currentDisplayedUnit != null)
        {
            Refresh();
        }
        else
        {
            Debug.LogError($"【MainBottomUIPanel】被打开了，但没有当前显示的单位！请检查事件订阅和触发逻辑，确保 BuildPanelForUnit 在正确的时机被调用。");
        }
    }

    private void TryFetchInitialUnit()
    {
        if (TurnManager.Instance == null) return;

        Unit unitToDisplay = TurnManager.Instance.currentUnit;

        if (unitToDisplay != null)
        {
            BuildPanelForUnit(unitToDisplay);
        }
        else
        {
            Debug.LogError($"【MainBottomUIPanel】尝试拉取当前单位时，TurnManager 里竟然没有！请检查 TurnManager 的初始化和 currentUnit 的赋值逻辑。");
        }
    }

    public void Close()
    {
        if (payloadDrawer != null) payloadDrawer.Clear();

        UnsubscribeEvents();

        gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (currentDisplayedUnit != null)
        {
            BuildPanelForUnit(currentDisplayedUnit);
        }
    }

    #endregion 契约生命周期

    #region 事件通讯网

    private void SubscribeEvents()
    {
        if (_isSubscribed) return;

        CombatEvent.OnActiveUnitSwitched += HandleActiveUnitSwitched;
        CombatEvent.OnTurnEnded += HandleTurnEnded;
        CombatEvent.OnUnitStateChanged += HandleUnitStateChanged;
        EventManager.OnSelectedActionChanged += HandleSelectedActionChanged;
        EventManager.OnItemSelectionStarted += HandleItemSelectionStarted;
        EventManager.OnItemSelectionEnded += HandleItemSelectionEnded;
        EventManager.OnEditModeToggleRequested += HandleEditModeToggleRequested;
        EventManager.OnCancel_MidPriority += HandleCancel_MidPriority;
        EventManager.OnCharacterPanelToggleRequested += HandleCharacterPanelToggled;
        CombatEvent.OnUnitEquipmentChanged += HandleUnitEquipmentChanged;
        ExplorationEvent.OnExplorationLeaderChanged += OnExplorationLeaderChanged;

        _isSubscribed = true;
    }

    private void UnsubscribeEvents()
    {
        if (!_isSubscribed) return;

        CombatEvent.OnActiveUnitSwitched -= HandleActiveUnitSwitched;
        CombatEvent.OnTurnEnded -= HandleTurnEnded;
        CombatEvent.OnUnitStateChanged -= HandleUnitStateChanged;
        EventManager.OnSelectedActionChanged -= HandleSelectedActionChanged;
        EventManager.OnItemSelectionStarted -= HandleItemSelectionStarted;
        EventManager.OnItemSelectionEnded -= HandleItemSelectionEnded;
        EventManager.OnEditModeToggleRequested -= HandleEditModeToggleRequested;
        EventManager.OnCancel_MidPriority -= HandleCancel_MidPriority;
        EventManager.OnCharacterPanelToggleRequested -= HandleCharacterPanelToggled;
        CombatEvent.OnUnitEquipmentChanged -= HandleUnitEquipmentChanged;
        ExplorationEvent.OnExplorationLeaderChanged -= OnExplorationLeaderChanged;

        _isSubscribed = false;
    }

    #endregion 事件通讯网

    private void HandleUnitEquipmentChanged(EquipmentChangeContext context)
    {
        Unit targetUnit = context.Owner;

        if (currentDisplayedUnit == null || targetUnit != currentDisplayedUnit) return;

        RefreshAllSlotsState(currentDisplayedUnit);
    }

    private void HandleCharacterPanelToggled(Unit unit)
    {
        if (IsEditMode)
        {
            editController.ForceExit();
        }

        if (isItemSelectionActive)
        {
            HandleItemSelectionEnded();
        }
    }

    private void HandleUnitStateChanged(Unit unit)
    {
        RefreshAllSlotsState(unit);
    }

    private void HandleSelectedActionChanged(BaseAction selectedAction)
    {
        if (IsEditMode && selectedAction != null)
        {
            editController.ForceExit();
        }

        if (isItemSelectionActive && selectedAction != currentSelectionAction)
        {
            HandleItemSelectionEnded();
        }

        foreach (ActionSlotUI slot in activeSlots)
        {
            if (slot.GetBoundAction() == null) continue;

            bool isThisActionSelected = (slot.GetBoundAction() == selectedAction);

            if (isThisActionSelected && payloadDrawer != null && payloadDrawer.gameObject.activeSelf && selectedAction.RequiresItemPayload)
            {
                slot.SetPendingConfirm(false);
            }
            else
            {
                slot.SetPendingConfirm(isThisActionSelected);
            }
        }
    }

    private void HandleActiveUnitSwitched(ActiveUnitSwitchContext context) => RefreshPanelForNewUnit(context.CurrentUnit);

    private void OnExplorationLeaderChanged(int prevGlobalID, int newGlobalID) => RefreshPanelForNewUnit(UnitRegistry.GetAvatar(newGlobalID));

    private void RefreshPanelForNewUnit(Unit unit)
    {
        BuildPanelForUnit(unit);

        if (unit != null && (unit.GetStateRef().controller == UnitController.Player))
        {
            if (isItemSelectionActive)
            {
                ExecuteItemSelectionEnded(() =>
                {
                    BuildPanelForUnit(unit);
                });
            }
            else
            {
                BuildPanelForUnit(unit);
            }
        }
    }

    private void HandleTurnEnded(Unit unit)
    {
        if (unit != null && (unit.GetStateRef().controller == UnitController.Player))
        {
            ClearPanel();
        }
    }

    public void BuildPanelForUnit(Unit unit)
    {
        ClearPanel();

        if (unit == null || !(unit.GetStateRef().controller == UnitController.Player))
        {
            return;
        }

        currentDisplayedUnit = unit;
        IEnumerable<BaseAction> allActions = unit.GetAllCachedActions();

        List<BaseAction> validMainActions = new List<BaseAction>();
        List<BaseAction> validBonusActions = new List<BaseAction>();

        foreach (var action in allActions)
        {
            if (!action.showInMainBottomUIPanel) continue;

            ActionResourceType resourceType = action.GetActionResourceType();

            if (resourceType == ActionResourceType.BonusAction || resourceType == ActionResourceType.Flexible)
                validBonusActions.Add(action);
            else
                validMainActions.Add(action);
        }

        for (int i = 0; i < 14; i++)
        {
            ActionResourceType rowType = (i < 7) ? ActionResourceType.Action : ActionResourceType.BonusAction;
            Transform targetRow = (i < 7) ? mainActionRow : bonusActionRow;

            GameObject slotObj = Instantiate(actionSlotPrefab, targetRow);
            ActionSlotUI slotUI = slotObj.GetComponent<ActionSlotUI>();

            slotUI.slotId = i;
            slotUI.rowType = rowType;
            activeSlots.Add(slotUI);

            BaseAction actionToBind = null;

            if (unit.hasCustomLayout)
            {
                if (unit.actionLayoutMemory.TryGetValue(i, out ActionID savedActionID))
                {
                    if (savedActionID != ActionID.None)
                    {
                        actionToBind = unit.GetAction(savedActionID);
                    }
                }
            }
            else
            {
                if (i < 7 && validMainActions.Count > i)
                    actionToBind = validMainActions[i];
                else if (i >= 7 && validBonusActions.Count > (i - 7))
                    actionToBind = validBonusActions[i - 7];

                if (actionToBind != null)
                {
                    unit.actionLayoutMemory[i] = actionToBind.actionID;
                }
                else
                {
                    unit.actionLayoutMemory[i] = ActionID.None;
                }
            }

            if (actionToBind != null)
                slotUI.BindAction(actionToBind);
            else
                slotUI.ClearSlot();
        }

        if (!unit.hasCustomLayout) unit.hasCustomLayout = true;

        RefreshAllSlotsState(unit);
    }

    private void ClearPanel()
    {
        if (this == null)
        {
            Debug.LogWarning("[MainBottomUIPanel] ClearPanel 被调用，但脚本实例已被销毁。");
            return;
        }

        Debug.Log($"[MainBottomUIPanel] 开始清理面板。当前显示单位: {(currentDisplayedUnit != null ? currentDisplayedUnit.name : "None")}");

        if (panelAnimator != null)
        {
            panelAnimator.ForceStopAndReset();
        }

        isItemSelectionActive = false;
        currentSelectionAction = null;

        if (mainActionRow != null)
        {
            foreach (Transform child in mainActionRow)
            {
                if (child != null) Destroy(child.gameObject);
            }
        }
        else
        {
            Debug.LogError("[MainBottomUIPanel] 致命错误：mainActionRow 引用已丢失或被销毁！请检查 UI 层级结构。");
        }

        if (bonusActionRow != null)
        {
            foreach (Transform child in bonusActionRow)
            {
                if (child != null) Destroy(child.gameObject);
            }
        }
        else
        {
            Debug.LogWarning("[MainBottomUIPanel] bonusActionRow 引用为空，跳过清理。");
        }

        if (activeSlots != null)
        {
            activeSlots.Clear();
        }

        currentDisplayedUnit = null;
        Debug.Log("[MainBottomUIPanel] 面板清理完成。");
    }

    public void RefreshAllSlotsState(Unit unit)
    {
        if (unit == null) return;

        bool isUnitIncapacitated = UnitFactProcessor.HasTag(ref unit.GetStateRef(), UnitFactTag.Incapacitated);

        bool isCombatLocked = false;
        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        if (state.IsInCombat(unit.battleID))
        {
            if (state.currentTurnUnitID != unit.battleID)
            {
                isCombatLocked = true;
            }
        }

        foreach (ActionSlotUI slot in activeSlots)
        {
            BaseAction action = slot.GetBoundAction();
            if (action == null) continue;

            bool conditionDisabled = isUnitIncapacitated || isCombatLocked;

            ActionPayload defaultPayload = new ActionPayload(unit);
            defaultPayload.SourceUnitID = unit.battleID;

            bool resourceDisabled = false;
            if (!isCombatLocked)
            {
                resourceDisabled = !action.HasEnoughResources(ref state, defaultPayload);
            }

            slot.UpdateUsabilityState(conditionDisabled, resourceDisabled);
        }
    }

    private void HandleCancel_MidPriority(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled) return;

        if (editController != null && editController.HandleCancelIntent())
        {
            args.Handled = true;
        }
    }

    public void HandleSlotClickedInEditMode(ActionSlotUI clickedSlot)
    {
        if (editController != null)
        {
            editController.HandleSlotClicked(clickedSlot);
        }
    }

    private void HandleItemSelectionStarted(BaseAction action, List<ActionPayload> payloads)
    {
        isItemSelectionActive = true;

        currentSelectionAction = action;

        if (IsEditMode)
        {
            editController.ForceExit();
        }

        ActionSlotUI targetSlot = activeSlots.Find(s => s.GetBoundAction() == action);
        if (targetSlot != null)
        {
            targetSlot.SetPendingConfirm(true);
            panelAnimator?.PlayItemSelectionEnter(targetSlot, activeSlots, null);
        }

        payloadDrawer.Draw(payloads, action, currentDisplayedUnit, (clickedUUID) =>
{
    if (targetSlot != null) targetSlot.SetPendingConfirm(false);

    ActionPayload finalPayload = new ActionPayload(currentDisplayedUnit, null, clickedUUID);
    EventManager.TriggerActionIntentReceived(action, finalPayload);
});
    }

    private void HandleItemSelectionEnded()
    {
        ExecuteItemSelectionEnded(null);
    }

    private void ExecuteItemSelectionEnded(System.Action onComplete)
    {
        if (!isItemSelectionActive)
        {
            onComplete?.Invoke();
            return;
        }

        isItemSelectionActive = false;
        if (currentSelectionAction != null)
        {
            ActionSlotUI mainSlot = activeSlots.Find(s => s.GetBoundAction() == currentSelectionAction);
            if (mainSlot != null) mainSlot.SetPendingConfirm(false);
            currentSelectionAction = null;
        }

        payloadDrawer.Clear();

        if (panelAnimator != null)
            panelAnimator.PlayItemSelectionExit(activeSlots, onComplete);
        else
            onComplete?.Invoke();
    }

    private void HandleEditModeToggleRequested()
    {
        if (payloadDrawer != null && payloadDrawer.gameObject.activeSelf)
        {
            HandleItemSelectionEnded();
        }

        if (editController != null)
        {
            editController.Toggle(currentDisplayedUnit, activeSlots, RefreshAllSlotsState);
        }
    }

    #region 快捷按钮 (等待 / 结束回合)

    public void OnWaitButtonClicked()
    {
        if (currentDisplayedUnit == null || currentDisplayedUnit.GetStateRef().controller != UnitController.Player) return;
        if (IsEditMode || isItemSelectionActive) return;

        BaseAction waitAction = currentDisplayedUnit.GetAction(ActionID.Wait);
        if (waitAction == null) return;

        ActionPayload payload = new ActionPayload(currentDisplayedUnit);
        payload.SourceUnitID = currentDisplayedUnit.battleID;
        if (!waitAction.HasEnoughResources(ref TurnManager.Instance.RealBattleState, payload)) return;

        waitAction.TakeAction(ref TurnManager.Instance.RealBattleState, payload, () =>
{
    TurnManager.Instance.EndTurn(currentDisplayedUnit, isWait: true);
});
    }

    public void OnEndTurnButtonClicked()
    {
        if (currentDisplayedUnit == null || currentDisplayedUnit.GetStateRef().controller != UnitController.Player) return;
        if (IsEditMode || isItemSelectionActive) return;

        BaseAction endTurnAction = currentDisplayedUnit.GetAction(ActionID.EndTurn);
        if (endTurnAction == null) return;

        ActionPayload payload = new ActionPayload(currentDisplayedUnit);
        payload.SourceUnitID = currentDisplayedUnit.battleID;

        endTurnAction.TakeAction(ref TurnManager.Instance.RealBattleState, payload, () =>
{
    TurnManager.Instance.EndTurn(currentDisplayedUnit, isWait: false);
});
    }

    #endregion 快捷按钮 (等待 / 结束回合)
}