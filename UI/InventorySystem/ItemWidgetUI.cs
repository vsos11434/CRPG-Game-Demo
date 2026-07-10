using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ItemWidgetUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerDownHandler
{
    [Header("UI 组件")]
    public Image iconImage;

    public TextMeshProUGUI amountText;
    public Image slotBackground;

    [Header("交互控制")]
    public bool isDraggable = true;

    public Action<int> onLeftClickCallback;
    public int currentItemUUID { get; private set; }
    public InventoryData sourceData { get; private set; }
    public int sourceIndex { get; private set; }

    public bool allowRightClick = true;

    private CanvasGroup canvasGroup;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        EventManager.OnItemDragEnded += ResetColor;
    }

    private void OnDisable()
    {
        EventManager.OnItemDragEnded -= ResetColor;
        ResetColor();
    }

    private void ResetColor()
    {
        if (iconImage != null) iconImage.color = Color.white;
    }

    public void Render(int uuid, int amount, InventoryData data, int index)
    {
        sourceData = data;
        sourceIndex = index;
        currentItemUUID = uuid;

        ItemInstance item = RuntimeItemManager.GetItem(uuid);

        if (item != null && item.Icon != null)
        {
            iconImage.sprite = item.Icon;
            iconImage.enabled = true;
            amountText.text = amount > 1 ? amount.ToString() : "";

            bool isBeingDragged = CursorDragManager.Instance != null &&
                      CursorDragManager.Instance.IsDragging &&
                      CursorDragManager.Instance.CurrentPayload.sourceType == DragSourceType.Inventory &&
                      CursorDragManager.Instance.CurrentPayload.sourceInvData == data &&
                      CursorDragManager.Instance.CurrentPayload.sourceSlotIndex == index;

            iconImage.color = isBeingDragged ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
        else
        {
            Clear();
        }
    }

    public void Clear()
    {
        currentItemUUID = 0; iconImage.enabled = false;
        amountText.text = "";

        if (iconImage != null) iconImage.color = Color.white;

        isDraggable = true;
        onLeftClickCallback = null;
        allowRightClick = true;

        RectTransform rect = GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.localScale = Vector3.one;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (CursorDragManager.Instance != null &&
(CursorDragManager.Instance.IsDragging || CursorDragManager.Instance.IsRecentlyCanceled))
        {
            return;
        }

        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (!allowRightClick) return;
            EventManager.TriggerItemRightClicked(sourceData, sourceIndex);
        }
        else if (eventData.button == PointerEventData.InputButton.Left)
        {
            if (!isDraggable && onLeftClickCallback != null)
            {
                onLeftClickCallback.Invoke(currentItemUUID);
            }
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!IsPrimaryInteraction(eventData)) return;
        if (!isDraggable) return;
        if (currentItemUUID == 0) return;
        iconImage.color = new Color(1f, 1f, 1f, 0.4f);

        DragPayload payload = new DragPayload
        {
            sourceType = DragSourceType.Inventory,
            itemUUID = currentItemUUID,
            sourceInvData = sourceData,
            sourceSlotIndex = sourceIndex
        };

        Vector2 size = GetComponent<RectTransform>().rect.size;
        CursorDragManager.Instance.StartDrag(iconImage.sprite, size, payload);
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!IsPrimaryInteraction(eventData)) return;

        iconImage.color = Color.white;

        if (CursorDragManager.Instance != null && CursorDragManager.Instance.IsDragging)
        {
            CursorDragManager.Instance.EndDrag();
        }
    }

    private bool IsPrimaryInteraction(PointerEventData eventData)
    {
        return eventData.button == PointerEventData.InputButton.Left;
    }

    public void RenderGeneric(int id, Sprite icon, int stackSize = 0)
    {
        this.currentItemUUID = id;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
            iconImage.enabled = true;
        }

        if (amountText != null)
        {
            amountText.text = stackSize > 1 ? stackSize.ToString() : "";
            amountText.gameObject.SetActive(stackSize > 1);
        }
    }
}