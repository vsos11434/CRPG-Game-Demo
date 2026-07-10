using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class InventoryPanelUI : MonoBehaviour
{
    [Header("底层渲染积木")]
    [SerializeField] private InventoryGridWidget gridWidget;

    [Header("引用")]
    public Transform itemsParent;

    [Header("排序按钮")]
    public Button btnSortTime;

    public Button btnSortQuality;
    public Button btnSortValue;
    public Button btnSortWeight;

    [Header("筛选按钮")]
    public Button btnFilterAll;

    public Button btnFilterConsume;
    public Button btnFilterEquip;
    public Button btnFilterThrow;

    [Header("网格排版设置 (数学防变形绝对领域)")]
    public int columns = 7; public Vector2 slotSize = new Vector2(80, 80);

    public Vector2 spacing = new Vector2(10, 10);

    private InventoryData currentData;
    private List<InventoryCellUI> activeCells = new List<InventoryCellUI>();

    public Predicate<ItemInstance> currentFilter { get; private set; }
    public bool IsFiltered => currentFilter != null;

    private void Start()
    {
        if (btnSortTime != null) btnSortTime.onClick.AddListener(() => RequestSort(SortType.Time));
        if (btnSortQuality != null) btnSortQuality.onClick.AddListener(() => RequestSort(SortType.Quality));
        if (btnSortValue != null) btnSortValue.onClick.AddListener(() => RequestSort(SortType.Value));
        if (btnSortWeight != null) btnSortWeight.onClick.AddListener(() => RequestSort(SortType.Weight));

        if (btnFilterAll != null) btnFilterAll.onClick.AddListener(() => SetFilter(null));

        if (btnFilterConsume != null) btnFilterConsume.onClick.AddListener(() => RequestFilter<ConsumeLogic>());
        if (btnFilterEquip != null) btnFilterEquip.onClick.AddListener(() => RequestFilter<EquipLogic>());
        if (btnFilterThrow != null) btnFilterThrow.onClick.AddListener(() => RequestFilter<ThrowLogic>());
    }

    public void Show(InventoryData data)
    {
        currentData = data;
        gameObject.SetActive(true);

        if (gridWidget != null)
        {
            gridWidget.Bind(data);
        }
    }

    public void Hide()
    {
        if (gridWidget != null)
        {
            gridWidget.Unbind();
        }

        currentData = null;
        gameObject.SetActive(false);
    }

    public void SetFilter(Predicate<ItemInstance> filter)
    {
        if (gridWidget != null)
        {
            gridWidget.SetFilter(filter);
        }
    }

    private void RequestSort(SortType sortType)
    {
        if (currentData == null) return;
        EventManager.TriggerInventorySortRequested(currentData, sortType);
    }

    private void RequestFilter<T>() where T : ItemActionLogic
    {
        SetFilter(item => item != null && item.data != null && item.data.GetLogic<T>() != null);
    }
}