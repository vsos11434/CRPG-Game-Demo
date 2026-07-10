using Sirenix.OdinInspector;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[UIRoute(UIContext.Exploration | UIContext.Combat, autoOpen: false)]
public class CharacterPanelUI : MonoBehaviour, IUIContract
{
    [field: SerializeField, LabelText("UI 层级")]
    public UILayer UILayer { get; set; } = UILayer.WindowCharacterAndInventory;

    [field: SerializeField, LabelText("UI GameObject")]
    public GameObject GameObject { get; set; }

    [field: SerializeField, LabelText("UI Transform")]
    public Transform Transform { get; set; }

    [field: SerializeField, LabelText("UI IsEscapable")]
    public bool IsEscapable { get; set; } = true;

    public static CharacterPanelUI Instance;

    [Header("子面板引用")]
    public InventoryPanelUI inventoryPanel;

    public EquipmentPanel equipmentPanel;
    public UnitStatsPanel statsPanel;

    [Header("美术表现")]
    [SerializeField, LabelText("角色全身立绘")]
    private Image fullBodyPortraitImage;

    private Vector2 _basePortraitAnchoredPosition;

    public Unit CurrentUnit { get; private set; }

    private void Awake()
    {
        Instance = this;

        if (fullBodyPortraitImage != null)
        {
            _basePortraitAnchoredPosition = fullBodyPortraitImage.rectTransform.anchoredPosition;
        }
    }

    private void OnEnable()
    {
        EventManager.OnSelectedActionChanged += HandleSelectedActionChanged;
        CombatEvent.OnActiveUnitSwitched += HandleActiveUnitSwitched;
        ExplorationEvent.OnExplorationLeaderChanged += HandleExplorationLeaderChanged;
    }

    private void OnDisable()
    {
        EventManager.OnSelectedActionChanged -= HandleSelectedActionChanged;
        CombatEvent.OnActiveUnitSwitched -= HandleActiveUnitSwitched;
        ExplorationEvent.OnExplorationLeaderChanged -= HandleExplorationLeaderChanged;
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        if (inventoryPanel != null) inventoryPanel.Hide();
        if (equipmentPanel != null) equipmentPanel.Hide();
        if (statsPanel != null) statsPanel.Hide();

        CurrentUnit = null;
        gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (CurrentUnit != null) Setup(CurrentUnit);
    }

    public bool TryInterceptCancel()
    {
        if (ContextMenuUI.Instance != null && ContextMenuUI.Instance.gameObject.activeInHierarchy)
        {
            ContextMenuUI.Instance.Hide(); return true;
        }

        if (CursorDragManager.Instance != null && CursorDragManager.Instance.IsDragging)
        {
            return true;
        }

        if (UIUtility.IsPointerOverComponent<ItemWidgetUI>() || UIUtility.IsPointerOverComponent<EquipmentSlotUI>())
        {
            return true;
        }

        return false;
    }

    public void Setup(Unit unit)
    {
        CurrentUnit = unit;

        if (fullBodyPortraitImage != null)
        {
            if (unit.templateSO != null && unit.templateSO.fullBodyPortrait != null)
            {
                fullBodyPortraitImage.sprite = unit.templateSO.fullBodyPortrait;

                fullBodyPortraitImage.rectTransform.anchoredPosition =
    _basePortraitAnchoredPosition + unit.templateSO.portraitUIOffset;

                fullBodyPortraitImage.gameObject.SetActive(true);
            }
            else
            {
                fullBodyPortraitImage.gameObject.SetActive(false);
            }
        }

        InventorySystem invSys = unit.GetComponent<InventorySystem>();
        if (invSys != null && invSys.inventoryData != null)
        {
            inventoryPanel.Show(invSys.inventoryData);
        }

        EquipmentSystem eqSys = unit.GetComponent<EquipmentSystem>();
        if (eqSys != null)
        {
            equipmentPanel.Show(eqSys, (slotIndex) => EventManager.TriggerEquipmentSlotSelected(slotIndex));
        }

        if (statsPanel != null)
        {
            statsPanel.Show(unit);
        }
    }

    private void HandleExplorationLeaderChanged(int oldGlobalID, int NewGlobalID)
    {
        Unit oldLeader = UnitRegistry.GetAvatar(oldGlobalID);
        Unit newLeader = UnitRegistry.GetAvatar(NewGlobalID);
        ActiveUnitSwitchContext context = new ActiveUnitSwitchContext(oldLeader, newLeader);
        HandleActiveUnitSwitched(context);
    }

    private void HandleActiveUnitSwitched(ActiveUnitSwitchContext context)
    {
        Unit newUnit = context.CurrentUnit;

        if (gameObject.activeInHierarchy &&
            newUnit != null &&
            newUnit.GetStateRef().controller == UnitController.Player &&
            CurrentUnit != newUnit)
        {
            Setup(newUnit);
        }
    }

    private void HandleSelectedActionChanged(BaseAction action)
    {
        if (action != null && gameObject.activeInHierarchy)
        {
            UIManager.Instance.Hide<CharacterPanelUI>();
        }
    }

    private void OpenInventoryPanel(Unit unit)
    {
        InventorySystem invSys = unit.GetComponent<InventorySystem>();
        if (invSys != null && invSys.inventoryData != null)
        {
            inventoryPanel.Show(invSys.inventoryData);
        }
    }

    private void CloseInventoryPanel()
    {
        inventoryPanel.Hide();
    }

    private void OpenEquipmentPanel(Unit unit)
    {
        EquipmentSystem eqSys = unit.GetComponent<EquipmentSystem>();
        if (eqSys != null)
        {
            equipmentPanel.Show(eqSys, (slotIndex) => EventManager.TriggerEquipmentSlotSelected(slotIndex));
        }
    }

    private void CloseEquipmentPanel()
    {
        equipmentPanel.Hide();
    }

    private bool IsPointerOverInteractableItem()
    {
        if (EventSystem.current == null || PlayerInputManager.Instance == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = PlayerInputManager.Instance.GetPointerPosition()
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        foreach (RaycastResult result in results)
        {
            if (result.gameObject.GetComponentInParent<ItemWidgetUI>() != null) return true;
            if (result.gameObject.GetComponentInParent<EquipmentSlotUI>() != null) return true;
        }
        return false;
    }
}