using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryGridWidget : MonoBehaviour
{
    [Header("挂载节点")]
    public Transform itemsParent;

    [Header("网格排版设置 (数学防变形绝对领域)")]
    public int columns = 7; public Vector2 slotSize = new Vector2(75, 75);

    public Vector2 spacing = new Vector2(1, 1);

    private InventoryData currentData;
    private List<InventoryCellUI> activeCells = new List<InventoryCellUI>();

    public Predicate<ItemInstance> currentFilter { get; private set; }
    public bool IsFiltered => currentFilter != null;

    public void Bind(InventoryData data)
    {
        if (currentData != null)
        {
            currentData.OnDataChanged -= Refresh;
        }

        currentData = data;

        if (currentData != null)
        {
            currentData.OnDataChanged += Refresh;
            Refresh();
        }
    }

    public void Unbind()
    {
        if (currentData != null)
        {
            currentData.OnDataChanged -= Refresh;
        }
        ClearAll();
        currentData = null;
    }

    public void SetFilter(Predicate<ItemInstance> filter)
    {
        currentFilter = filter;
        Refresh();
    }

    private void Refresh()
    {
        if (currentData == null) return;

        int requiredCells = 0;
        if (!IsFiltered)
        {
            requiredCells = currentData.capacity;
        }
        else
        {
            for (int i = 0; i < currentData.capacity; i++)
            {
                var slot = currentData.slots[i];
                if (!slot.IsEmpty && slot.GetItemInstance() != null && currentFilter(slot.GetItemInstance()))
                {
                    requiredCells++;
                }
            }
        }

        while (activeCells.Count > requiredCells)
        {
            var cell = activeCells[activeCells.Count - 1];
            cell.ClearWidget();
            UIPoolManager.Instance.ReturnCell(cell.gameObject);
            activeCells.RemoveAt(activeCells.Count - 1);
        }
        while (activeCells.Count < requiredCells)
        {
            GameObject cellObj = UIPoolManager.Instance.GetCell(itemsParent);
            InventoryCellUI cellUI = cellObj.GetComponent<InventoryCellUI>();
            activeCells.Add(cellUI);
        }

        int compactUiIndex = 0;

        for (int i = 0; i < currentData.capacity; i++)
        {
            InventorySlotState slot = currentData.slots[i];

            if (!IsFiltered)
            {
                UpdateCellAndWidget(activeCells[i], uiIndex: i, realIndex: i, slotData: slot);
            }
            else
            {
                if (slot.IsEmpty) continue;
                ItemInstance item = slot.GetItemInstance();

                if (item != null && currentFilter(item))
                {
                    UpdateCellAndWidget(activeCells[compactUiIndex], uiIndex: compactUiIndex, realIndex: i, slotData: slot);
                    compactUiIndex++;
                }
            }
        }
    }

    private void UpdateCellAndWidget(InventoryCellUI cellUI, int uiIndex, int realIndex, InventorySlotState slotData)
    {
        RectTransform rect = cellUI.GetComponent<RectTransform>();
        rect.localScale = Vector3.one;

        int row = uiIndex / columns;
        int col = uiIndex % columns;
        float posX = col * (slotSize.x + spacing.x);
        float posY = -row * (slotSize.y + spacing.y);

        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = slotSize;
        rect.anchoredPosition = new Vector2(posX, posY);

        cellUI.Init(realIndex, currentData);

        if (!slotData.IsEmpty)
        {
            ItemWidgetUI widgetUI = cellUI.currentWidget;
            if (widgetUI == null)
            {
                GameObject widgetObj = UIPoolManager.Instance.GetWidget(cellUI.transform);
                widgetUI = widgetObj.GetComponent<ItemWidgetUI>();
                cellUI.AssignWidget(widgetUI);
            }

            widgetUI.Render(slotData.itemUUID, slotData.stackSize, currentData, realIndex);
        }
        else
        {
            cellUI.ClearWidget();
        }
    }

    private void ClearAll()
    {
        foreach (var cell in activeCells)
        {
            cell.ClearWidget();

            UIPoolManager.Instance.ReturnCell(cell.gameObject);
        }
        activeCells.Clear();
    }
}