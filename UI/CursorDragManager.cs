using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum DragSourceType
{
    Inventory,
    Equipment
}

public class DragPayload
{
    public DragSourceType sourceType;
    public int itemUUID;

    public InventoryData sourceInvData;
    public int sourceSlotIndex;

    public EquipmentSystem sourceEqSys;
    public int sourceEqSlotIndex;
}

public class CursorDragManager : MonoBehaviour
{
    public static CursorDragManager Instance { get; private set; }

    [Header("视觉组件")]
    public Image dragIcon; private RectTransform iconRect;

    public DragPayload CurrentPayload { get; private set; }
    public bool IsDragging => CurrentPayload != null;

    private float lastCancelTime = -1f;

    public bool IsRecentlyCanceled => (Time.unscaledTime - lastCancelTime) < 0.3f;

    private void Awake()
    {
        Instance = this;

        if (dragIcon != null)
        {
            iconRect = dragIcon.GetComponent<RectTransform>();
            dragIcon.raycastTarget = false;
            dragIcon.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (IsDragging)
        {
            if (dragIcon != null && dragIcon.gameObject.activeSelf && Pointer.current != null)
            {
                dragIcon.transform.position = Pointer.current.position.ReadValue();
            }

            if (Input.GetMouseButtonUp(0))
            {
                EndDrag();
            }
        }
    }

    public void StartDrag(Sprite icon, Vector2 size, DragPayload payload)
    {
        if (IsDragging) CancelDrag();
        CurrentPayload = payload;

        if (dragIcon != null)
        {
            transform.SetAsLastSibling();

            dragIcon.sprite = icon;
            iconRect.sizeDelta = size;
            dragIcon.gameObject.SetActive(true);
            if (Pointer.current != null)
            {
                dragIcon.transform.position = Pointer.current.position.ReadValue();
            }
        }

        EventManager.TriggerItemDragStarted(payload.itemUUID);

        EventManager.OnCancel_HighPriority += HandleDragCancel;
    }

    public void EndDrag()
    {
        if (!IsDragging) return;

        ClearState();
        EventManager.TriggerItemDragEnded();
    }

    public void CancelDrag()
    {
        if (!IsDragging) return;

        lastCancelTime = Time.unscaledTime;

        ClearState();
        EventManager.TriggerItemDragEnded();
    }

    private void HandleDragCancel(EventManager.InputIntentEventArgs args)
    {
        if (!IsDragging) return;

        args.Handled = true; CancelDrag();
    }

    private void ClearState()
    {
        CurrentPayload = null;
        if (dragIcon != null) dragIcon.gameObject.SetActive(false);
        EventManager.OnCancel_HighPriority -= HandleDragCancel;
    }
}