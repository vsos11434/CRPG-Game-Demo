using UnityEngine;
using UnityEngine.EventSystems;

public class InventoryCellUI : MonoBehaviour, IDropHandler
{
    public int slotIndex { get; private set; }
    public InventoryData currentData { get; private set; }
    public ItemWidgetUI currentWidget { get; private set; }

    public int cellVersion { get; private set; } = 0;

    public void Init(int index, InventoryData data)
    {
        slotIndex = index;
        currentData = data;

        cellVersion++;
    }

    public void ClearWidget()
    {
        if (currentWidget != null)
        {
            currentWidget.Clear(); UIPoolManager.Instance.ReturnWidget(currentWidget.gameObject);
            currentWidget = null;
        }
    }

    public void AssignWidget(ItemWidgetUI widget)
    {
        currentWidget = widget;

        widget.transform.SetParent(this.transform, false);

        RectTransform rect = widget.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (CursorDragManager.Instance == null || !CursorDragManager.Instance.IsDragging) return;

        DragPayload payload = CursorDragManager.Instance.CurrentPayload;

        if (payload.sourceType == DragSourceType.Inventory)
        {
            Debug.LogError($"<color=green>[InventoryCellUI] 检测到拖放事件！来源：背包，起始槽位：{payload.sourceSlotIndex}，目标槽位：{this.slotIndex}</color>");
            EventManager.TriggerItemMoveRequested(
                payload.sourceInvData,
                payload.sourceSlotIndex,
                this.currentData,
                this.slotIndex
            );
        }
        else if (payload.sourceType == DragSourceType.Equipment)
        {
            EventManager.TriggerUnequipToSlotRequested(
                payload.sourceEqSys,
                payload.sourceEqSlotIndex,
                this.currentData,
                this.slotIndex
            );
        }

        CursorDragManager.Instance.EndDrag();
    }
}