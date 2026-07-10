using System;
using System.Collections.Generic;
using UnityEngine;

public class BottomPanelEditController : MonoBehaviour
{
    public bool IsEditMode { get; private set; }
    private ActionSlotUI firstSelectedSlot = null;

    private List<ActionSlotUI> _activeSlots;
    private Unit _currentUnit;
    private Action<Unit> _onExitCallback;

    public void Toggle(Unit unit, List<ActionSlotUI> slots, Action<Unit> onExit)
    {
        if (unit == null || unit.GetStateRef().controller != UnitController.Player) return;

        IsEditMode = !IsEditMode;
        _currentUnit = unit;
        _activeSlots = slots;
        _onExitCallback = onExit;

        EventManager.TriggerEditModeStateChanged(IsEditMode);
        firstSelectedSlot = null;

        if (IsEditMode)
        {
            RefreshVisuals();
        }
        else
        {
            CleanUpAndExit();
        }
    }

    public void ForceExit()
    {
        if (IsEditMode)
        {
            Toggle(_currentUnit, _activeSlots, _onExitCallback);
        }
    }

    public bool HandleCancelIntent()
    {
        if (!IsEditMode) return false;

        if (firstSelectedSlot != null)
        {
            firstSelectedSlot = null;
            RefreshVisuals();
        }
        else
        {
            ForceExit();
        }
        return true;
    }

    public void HandleSlotClicked(ActionSlotUI clickedSlot)
    {
        if (!IsEditMode) return;

        if (firstSelectedSlot == null)
        {
            firstSelectedSlot = clickedSlot;
            RefreshVisuals();
        }
        else
        {
            if (firstSelectedSlot == clickedSlot)
            {
                firstSelectedSlot = null;
                RefreshVisuals();
            }
            else if (firstSelectedSlot.rowType == clickedSlot.rowType)
            {
                SwapSlots(firstSelectedSlot, clickedSlot);
                firstSelectedSlot = null;
                RefreshVisuals();
            }
            else
            {
                Debug.LogWarning("无法跨行交换动作槽位！");
            }
        }
    }

    private void SwapSlots(ActionSlotUI slotA, ActionSlotUI slotB)
    {
        BaseAction actionA = slotA.GetBoundAction();
        BaseAction actionB = slotB.GetBoundAction();

        if (actionB != null) slotA.BindAction(actionB); else slotA.ClearSlot();
        if (actionA != null) slotB.BindAction(actionA); else slotB.ClearSlot();

        if (_currentUnit != null)
        {
            EventManager.TriggerActionLayoutSwapRequested(_currentUnit, slotA.slotId, slotB.slotId);
        }
    }

    private void RefreshVisuals()
    {
        foreach (var slot in _activeSlots)
        {
            if (firstSelectedSlot == null)
            {
                slot.SetEditModeVisual(true, isGreyedOut: false, ShinyRotationController.RotationMode.ConstantLinear);
            }
            else
            {
                if (slot == firstSelectedSlot)
                {
                    slot.SetEditModeVisual(true, isGreyedOut: false, ShinyRotationController.RotationMode.ConstantAngular);
                }
                else if (slot.rowType != firstSelectedSlot.rowType)
                {
                    slot.SetEditModeVisual(true, isGreyedOut: true, null);
                }
                else
                {
                    slot.SetEditModeVisual(true, isGreyedOut: false, ShinyRotationController.RotationMode.ConstantLinear);
                }
            }
        }
    }

    private void CleanUpAndExit()
    {
        foreach (var slot in _activeSlots)
        {
            slot.SetPendingConfirm(false);
            if (slot.GetBoundAction() == null) slot.ClearSlot();
            slot.SetEditModeVisual(false, false, null);
        }
        _onExitCallback?.Invoke(_currentUnit);
    }
}