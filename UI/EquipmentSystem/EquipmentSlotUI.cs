using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EquipmentSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("配置")]
    public EquipmentSlot slotType;

    public int hardcodedIndex;

    [Header("UI 组件")]
    public Image iconImage; public Button slotButton; public Image highlightBorder; public Image slotImage;

    public EquipmentSystem currentEqSys { get; private set; }

    private void Awake()
    {
        if (slotButton == null) slotButton = GetComponent<Button>();
        if (slotImage == null) slotImage = GetComponent<Image>();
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

    private bool IsBeingDragged()
    {
        return CursorDragManager.Instance != null &&
               CursorDragManager.Instance.IsDragging &&
               CursorDragManager.Instance.CurrentPayload.sourceType == DragSourceType.Equipment &&
               CursorDragManager.Instance.CurrentPayload.sourceEqSys == currentEqSys &&
               CursorDragManager.Instance.CurrentPayload.sourceEqSlotIndex == hardcodedIndex;
    }

    public void Init(int index, EquipmentSystem eqSys, Action<int> onClickCallback)
    {
        hardcodedIndex = index;
        currentEqSys = eqSys;
        if (slotButton != null) slotButton.onClick.RemoveAllListeners();
    }

    public void UpdateVisual(ItemInstance item)
    {
        if (item != null && item.Icon != null)
        {
            iconImage.gameObject.SetActive(true);

            iconImage.sprite = item.Icon;
            iconImage.enabled = true;
            iconImage.color = Color.white;

            iconImage.color = IsBeingDragged() ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
        else
        {
            iconImage.gameObject.SetActive(false);

            iconImage.sprite = null;
            iconImage.enabled = false;
        }
    }

    public enum SlotState
    { Normal, Highlighted, Disabled }

    public void SetState(SlotState state)
    {
        if (slotButton != null)
            slotButton.interactable = (state != SlotState.Disabled);

        Color baseColor = Color.white;
        switch (state)
        {
            case SlotState.Normal:
                if (iconImage != null) iconImage.color = Color.white;
                if (slotImage != null) slotImage.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                break;

            case SlotState.Highlighted:
                if (iconImage != null) iconImage.color = Color.white;
                if (slotImage != null) slotImage.color = Color.white;
                break;

            case SlotState.Disabled:
                if (iconImage != null) iconImage.color = new Color(0.5f, 0.5f, 0.5f, 0.5f);
                if (slotImage != null) slotImage.color = new Color(0.3f, 0.3f, 0.3f, 0.8f);
                break;
        }

        if (iconImage != null)
        {
            iconImage.color = IsBeingDragged() ? new Color(1f, 1f, 1f, 0.4f) : baseColor;
        }
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (CursorDragManager.Instance == null || !CursorDragManager.Instance.IsDragging) return;

        DragPayload payload = CursorDragManager.Instance.CurrentPayload;

        if (payload.sourceType == DragSourceType.Inventory)
        {
            EventManager.TriggerEquipRequest(payload.sourceInvData, payload.sourceSlotIndex, currentEqSys, this.hardcodedIndex, this.slotType);
        }
        else if (payload.sourceType == DragSourceType.Equipment)
        {
            if (payload.sourceEqSys == currentEqSys && payload.sourceEqSlotIndex == hardcodedIndex)
            {
                CursorDragManager.Instance.EndDrag();
                return;
            }

            EventManager.TriggerEquipmentSwapRequested(
    payload.sourceEqSys, payload.sourceEqSlotIndex,
    currentEqSys, this.hardcodedIndex, this.slotType
);
        }

        CursorDragManager.Instance.EndDrag();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (currentEqSys != null)
            {
                EventManager.TriggerEquipmentRightClicked(currentEqSys, hardcodedIndex);
            }
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (currentEqSys == null || currentEqSys.equipmentUUIDs[hardcodedIndex] == 0) return;
        if (iconImage != null) iconImage.color = new Color(1f, 1f, 1f, 0.4f);

        DragPayload payload = new DragPayload
        {
            sourceType = DragSourceType.Equipment,
            itemUUID = currentEqSys.equipmentUUIDs[hardcodedIndex],
            sourceEqSys = currentEqSys,
            sourceEqSlotIndex = hardcodedIndex
        };

        Vector2 size = iconImage.rectTransform.rect.size;
        CursorDragManager.Instance.StartDrag(iconImage.sprite, size, payload);
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (iconImage != null) iconImage.color = Color.white;

        if (CursorDragManager.Instance != null && CursorDragManager.Instance.IsDragging)
        {
            CursorDragManager.Instance.EndDrag();
        }
    }
}