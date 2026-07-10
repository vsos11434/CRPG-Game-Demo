using System;
using System.Collections.Generic;
using UnityEngine;

public static class EventManager
{
    public class InputIntentEventArgs
    {
        public bool Handled = false;
    }

    public static event Action<InputIntentEventArgs> OnCancel_HighestPriority;

    public static event Action<InputIntentEventArgs> OnCancel_HighPriority;

    public static event Action<InputIntentEventArgs> OnCancel_MidPriority;

    public static event Action<InputIntentEventArgs> OnCancel_LowPriority;

    public static event Action<InputIntentEventArgs> OnCancel_LowestPriority;

    public static void TriggerCancelIntended()
    {
        var args = new InputIntentEventArgs();
        OnCancel_HighestPriority?.Invoke(args);
        if (args.Handled) return;
        OnCancel_HighPriority?.Invoke(args);
        if (args.Handled) return;
        OnCancel_MidPriority?.Invoke(args);
        if (args.Handled) return;
        OnCancel_LowPriority?.Invoke(args);
        if (args.Handled) return;
        OnCancel_LowestPriority?.Invoke(args);
    }

    public static event Action<InputIntentEventArgs> OnConfirm_UI;

    public static event Action<InputIntentEventArgs> OnConfirm_HighPriority; public static event Action<InputIntentEventArgs> OnConfirm_LowPriority;

    public static void TriggerConfirmIntended()
    {
        var args = new InputIntentEventArgs();

        if (PlayerInputManager.Instance.IsPointerOverUI)
        {
            OnConfirm_UI?.Invoke(args);
            return;
        }

        OnConfirm_HighPriority?.Invoke(args);
        if (args.Handled) return;

        OnConfirm_LowPriority?.Invoke(args);
    }

    public static event Action<InputIntentEventArgs> OnConfirm_Gameplay;

    public static event Action OnAllUICloseRequested;

    public static void TriggerAllUICloseRequested() => OnAllUICloseRequested?.Invoke();

    public static event Action<Unit> OnCharacterPanelToggleRequested;

    public static void TriggerCharacterPanelToggleRequested(Unit unit) => OnCharacterPanelToggleRequested?.Invoke(unit);

    public static event Action OnEditModeToggleRequested;

    public static void TriggerEditModeToggleRequested() => OnEditModeToggleRequested?.Invoke();

    public static event Action<bool> OnEditModeStateChanged;

    public static void TriggerEditModeStateChanged(bool isEditing) => OnEditModeStateChanged?.Invoke(isEditing);

    public static event Action<BaseAction> OnSelectedActionChanged;

    public static void TriggerSelectedActionChanged(BaseAction action) => OnSelectedActionChanged?.Invoke(action);

    public static event Action<BaseAction> OnUIActionClicked;

    public static void TriggerUIActionClicked(BaseAction action) => OnUIActionClicked?.Invoke(action);

    public static event Action<ActionID> OnActionSelectIntended;

    public static void TriggerActionSelectIntended(ActionID actionID) => OnActionSelectIntended?.Invoke(actionID);

    public static event Action<BaseAction, ActionPayload> OnActionIntentReceived;

    public static void TriggerActionIntentReceived(BaseAction action, ActionPayload payload) => OnActionIntentReceived?.Invoke(action, payload);

    public static event Action<Unit, int, int> OnActionLayoutSwapRequested;

    public static void TriggerActionLayoutSwapRequested(Unit unit, int slotAId, int slotBId) => OnActionLayoutSwapRequested?.Invoke(unit, slotAId, slotBId);

    public static event Action<BaseAction, System.Collections.Generic.List<ActionPayload>> OnItemSelectionStarted;

    public static void TriggerItemSelectionStarted(BaseAction action, System.Collections.Generic.List<ActionPayload> payloads) => OnItemSelectionStarted?.Invoke(action, payloads);

    public static event Action OnItemSelectionEnded;

    public static void TriggerItemSelectionEnded() => OnItemSelectionEnded?.Invoke();

    public static event Action<InventorySlotState> OnInventoryItemSelected;

    public static void TriggerInventoryItemSelected(InventorySlotState slot) => OnInventoryItemSelected?.Invoke(slot);

    public static event Action<int> OnEquipmentSlotSelected;

    public static void TriggerEquipmentSlotSelected(int slotIndex) => OnEquipmentSlotSelected?.Invoke(slotIndex);

    public static event Action<InventoryData, int> OnItemRightClicked;

    public static void TriggerItemRightClicked(InventoryData srcData, int slotIndex) => OnItemRightClicked?.Invoke(srcData, slotIndex);

    public static event Action<InventoryData, int, InventoryData, int> OnItemMoveRequested;

    public static void TriggerItemMoveRequested(InventoryData srcData, int srcIndex, InventoryData dstData, int dstIndex) => OnItemMoveRequested?.Invoke(srcData, srcIndex, dstData, dstIndex);

    public static event Action<InventoryData, int, EquipmentSystem, int, EquipmentSlot> OnEquipRequest;

    public static void TriggerEquipRequest(InventoryData srcData, int srcIndex, EquipmentSystem targetEqSys, int targetIndex, EquipmentSlot expectedSlot)
        => OnEquipRequest?.Invoke(srcData, srcIndex, targetEqSys, targetIndex, expectedSlot);

    public static event Action<EquipmentSystem, int> OnEquipmentRightClicked;

    public static void TriggerEquipmentRightClicked(EquipmentSystem eqSys, int slotIndex) => OnEquipmentRightClicked?.Invoke(eqSys, slotIndex);

    public static event Action<int> OnItemDragStarted;

    public static void TriggerItemDragStarted(int uuid) => OnItemDragStarted?.Invoke(uuid);

    public static event Action OnItemDragEnded;

    public static void TriggerItemDragEnded() => OnItemDragEnded?.Invoke();

    public static event Action<EquipmentSystem, int, InventoryData, int> OnUnequipToSlotRequested;

    public static void TriggerUnequipToSlotRequested(EquipmentSystem eqSys, int eqSlotIndex, InventoryData dstData, int dstIndex)
        => OnUnequipToSlotRequested?.Invoke(eqSys, eqSlotIndex, dstData, dstIndex);

    public static event Action<EquipmentSystem, int, EquipmentSystem, int, EquipmentSlot> OnEquipmentSwapRequested;

    public static void TriggerEquipmentSwapRequested(EquipmentSystem srcSys, int srcIndex, EquipmentSystem dstSys, int dstIndex, EquipmentSlot expectedSlot)
        => OnEquipmentSwapRequested?.Invoke(srcSys, srcIndex, dstSys, dstIndex, expectedSlot);

    public static event Action<InventoryData, SortType> OnInventorySortRequested;

    public static void TriggerInventorySortRequested(InventoryData data, SortType sortType) => OnInventorySortRequested?.Invoke(data, sortType);

    public static event Action<int> OnUnitInventoryChanged;

    public static void TriggerUnitInventoryChanged(int battleID) => OnUnitInventoryChanged?.Invoke(battleID);

    public static event Action<int> OnUnitEquipmentChanged;

    public static void TriggerUnitEquipmentChanged(int battleID) => OnUnitEquipmentChanged?.Invoke(battleID);

    public static event Action<bool> OnSystemBusyStateChanged;

    public static void TriggerSystemBusyStateChanged(bool isBusy) => OnSystemBusyStateChanged?.Invoke(isBusy);

    public static event Action<GameObject> OnWidgetReturnToPoolRequested;

    public static void TriggerWidgetReturnToPoolRequested(GameObject widget) => OnWidgetReturnToPoolRequested?.Invoke(widget);

    public static event Action<int> OnCameraFocusRequested;

    public static void TriggerCameraFocusRequested(int targetBattleID) => OnCameraFocusRequested?.Invoke(targetBattleID);

    public static event Action<int> OnPortraitClicked;

    public static void TriggerPortraitClicked(int globalID) => OnPortraitClicked?.Invoke(globalID);

    public static event Action OnExplorationFormationToggleRequested;

    public static void TriggerExplorationFormationToggleRequested() => OnExplorationFormationToggleRequested?.Invoke();

    public static event Action<GameState> OnGameLoadCompleted;

    public static void TriggerGameLoadCompleted(GameState state) => OnGameLoadCompleted?.Invoke(state);

    public static event Action<bool> OnGameLoadingStateChanged;

    public static void TriggerGameLoadingStateChanged(bool isLoading) => OnGameLoadingStateChanged?.Invoke(isLoading);

    public static event Action<BaseAction, ActionPayload> OnActionHoverChanged;

    public static void TriggerActionHoverChanged(BaseAction action, ActionPayload payload)
    {
        OnActionHoverChanged?.Invoke(action, payload);
    }

    public static event Action<Dictionary<int, float>> OnActionProbabilityEvaluated;

    public static void TriggerActionProbabilityEvaluated(Dictionary<int, float> probabilities)
    {
        OnActionProbabilityEvaluated?.Invoke(probabilities);
    }

    public static event Action OnActionProbabilityCleared;

    public static void TriggerActionProbabilityCleared()
    {
        OnActionProbabilityCleared?.Invoke();
    }

    public static event Action<string, Vector2> OnLinkActivated;

    public static void TriggerLinkActivated(string linkID, Vector2 position)
    {
        OnLinkActivated?.Invoke(linkID, position);
    }
}