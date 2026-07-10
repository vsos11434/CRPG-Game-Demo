using System;
using System.Collections.Generic;
using UnityEngine;

public class EquipmentPanel : MonoBehaviour
{
    public static EquipmentPanel Instance;

    [Header("槽位列表")]
    public List<EquipmentSlotUI> uiSlots;

    private EquipmentSystem currentEquipmentSystem;
    private Action<int> onSlotClicked;

    private void Awake()
    {
        Instance = this;

        EventManager.OnAllUICloseRequested += Hide;

        EventManager.OnItemDragStarted += HandleItemDragStarted;
        EventManager.OnItemDragEnded += HandleItemDragEnded;

        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        EventManager.OnAllUICloseRequested -= Hide;

        EventManager.OnItemDragStarted -= HandleItemDragStarted;
        EventManager.OnItemDragEnded -= HandleItemDragEnded;
    }

    private void HandleEquipmentOpen(Unit unit)
    {
        EquipmentSystem eqSys = unit.GetComponent<EquipmentSystem>();
        if (eqSys != null)
        {
            Show(eqSys, (slotIndex) => EventManager.TriggerEquipmentSlotSelected(slotIndex));
        }
    }

    public void Show(EquipmentSystem equipSystem, Action<int> onClickSlot)
    {
        gameObject.SetActive(true);

        if (currentEquipmentSystem != null)
            currentEquipmentSystem.OnEquipmentChanged -= Refresh;

        currentEquipmentSystem = equipSystem;
        currentEquipmentSystem.OnEquipmentChanged += Refresh;
        onSlotClicked = onClickSlot;

        foreach (var ui in uiSlots)
        {
            int realIndex = ui.hardcodedIndex;

            ui.Init(realIndex, equipSystem, HandleSlotClick);

            ui.SetState(EquipmentSlotUI.SlotState.Normal);
        }

        Refresh();

        if (CursorDragManager.Instance != null && CursorDragManager.Instance.IsDragging)
        {
            ApplyDragHighlight(CursorDragManager.Instance.CurrentPayload.itemUUID);
        }
    }

    public void ShowForSelection(EquipmentSystem equipSystem, EquipmentSlot targetTypeMask, Action<int> onClickSlot)
    {
        Show(equipSystem, onClickSlot);

        foreach (var ui in uiSlots)
        {
            bool isMatch = (ui.slotType & targetTypeMask) != 0;
            ui.SetState(isMatch ? EquipmentSlotUI.SlotState.Highlighted : EquipmentSlotUI.SlotState.Disabled);
        }
    }

    public void Hide()
    {
        if (currentEquipmentSystem != null)
        {
            currentEquipmentSystem.OnEquipmentChanged -= Refresh;
            currentEquipmentSystem = null;
        }
        gameObject.SetActive(false);
    }

    private void HandleSlotClick(int slotIndex)
    {
        onSlotClicked?.Invoke(slotIndex);
    }

    public void Refresh()
    {
        if (currentEquipmentSystem == null) return;

        foreach (var ui in uiSlots)
        {
            int index = ui.hardcodedIndex;
            if (index >= 0 && index < currentEquipmentSystem.equipmentUUIDs.Length)
            {
                ItemInstance item = currentEquipmentSystem.GetItemAt(index);
                ui.UpdateVisual(item);
            }
        }
    }

    private void ApplyDragHighlight(int uuid)
    {
        if (uuid == 0) return;

        if (RuntimeItemManager.TryGetEquip(in RuntimeItemManager.ItemDB, uuid, out EquipComponent equipComp))
        {
            foreach (var ui in uiSlots)
            {
                if ((equipComp.EquipmentSlotFlag & ui.slotType) != 0)
                {
                    ui.SetState(EquipmentSlotUI.SlotState.Highlighted);
                }
                else
                {
                    ui.SetState(EquipmentSlotUI.SlotState.Disabled);
                }
            }
        }
        else
        {
            foreach (var ui in uiSlots)
            {
                ui.SetState(EquipmentSlotUI.SlotState.Disabled);
            }
        }
    }

    private void HandleItemDragStarted(int uuid)
    {
        if (!gameObject.activeInHierarchy) return;

        ApplyDragHighlight(uuid);
    }

    private void HandleItemDragEnded()
    {
        foreach (var ui in uiSlots)
        {
            ui.SetState(EquipmentSlotUI.SlotState.Normal);
        }
    }
}