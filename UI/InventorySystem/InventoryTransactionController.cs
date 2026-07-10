using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryTransactionController : MonoBehaviour
{
    private delegate void ContextMenuHandler(ItemInstance item, Unit targetUnit, int itemUUID, InventoryData srcData, int srcIndex, List<ContextMenuUI.Option> options);

    private Dictionary<Type, ContextMenuHandler> menuHandlersRegistry;

    private void Awake()
    {
        menuHandlersRegistry = new Dictionary<Type, ContextMenuHandler>
        {
            { typeof(EquipLogic), HandleEquipMenuOption },
            { typeof(ConsumeLogic), HandleConsumeMenuOption },
                        { typeof(ThrowLogic), HandleThrowMenuOption }
        };
    }

    private void HandleEquipMenuOption(ItemInstance item, Unit targetUnit, int itemUUID, InventoryData srcData, int srcIndex, List<ContextMenuUI.Option> options)
    {
        EquipLogic equipLogic = item.data.GetLogic<EquipLogic>();
        EquipmentSystem targetEqSys = targetUnit?.GetComponent<EquipmentSystem>();

        if (RuntimeItemManager.TryGetEquip(itemUUID, out EquipComponent equipComp))
        {
            if (equipLogic != null && targetEqSys != null)
            {
                options.Add(new ContextMenuUI.Option
                {
                    text = "equip",
                    action = () => ExecuteSmartEquip(srcData, srcIndex, targetEqSys, equipComp),
                    isInteractable = CanAffordEquip(targetUnit)
                });
            }
        }
    }

    private void HandleConsumeMenuOption(ItemInstance item, Unit targetUnit, int itemUUID, InventoryData srcData, int srcIndex, List<ContextMenuUI.Option> options)
    {
        options.Add(new ContextMenuUI.Option
        {
            text = "consume",
            action = () => ExecuteActionFromMenu<ConsumeAction>(targetUnit, itemUUID),
            isInteractable = CanAffordAction<ConsumeAction>(targetUnit, itemUUID)
        });
    }

    private void HandleThrowMenuOption(ItemInstance item, Unit targetUnit, int itemUUID, InventoryData srcData, int srcIndex, List<ContextMenuUI.Option> options)
    {
        options.Add(new ContextMenuUI.Option
        {
            text = "throw",
            action = () => ExecuteActionFromMenu<ThrowAction>(targetUnit, itemUUID),
            isInteractable = CanAffordAction<ThrowAction>(targetUnit, itemUUID)
        });
    }

    private void OnEnable()
    {
        EventManager.OnItemMoveRequested += HandleItemMove;

        EventManager.OnEquipRequest += HandleEquipRequest;

        EventManager.OnItemRightClicked += HandleItemRightClick;

        EventManager.OnEquipmentRightClicked += HandleEquipmentRightClick;

        EventManager.OnUnequipToSlotRequested += HandleUnequipToSlotRequest;

        EventManager.OnEquipmentSwapRequested += HandleEquipmentSwapRequested;
    }

    private void OnDisable()
    {
        EventManager.OnItemMoveRequested -= HandleItemMove;
        EventManager.OnEquipRequest -= HandleEquipRequest;
        EventManager.OnItemRightClicked -= HandleItemRightClick;
        EventManager.OnEquipmentRightClicked -= HandleEquipmentRightClick;
        EventManager.OnUnequipToSlotRequested -= HandleUnequipToSlotRequest;
        EventManager.OnEquipmentSwapRequested -= HandleEquipmentSwapRequested;
    }

    private void ProcessEquipIntent(EquipIntent intent)
    {
        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        var itemDB = RuntimeItemManager.ItemDB;

        if (!UnitCostProcessor.ValidateAndSpendForEquip(ref state, intent, in itemDB))
        {
            Debug.LogWarning($"[网关] 穿戴请求被拦截！可能是 AP 不足或部位不匹配。");
            return;
        }

        int targetSlotIndex = EquipmentSystem.GetIndexFromSlot(intent.TargetSlot);

        InventoryProcessor.EquipFromInventory(
            ref state,
            intent.SourceBattleID,
            intent.SourceInventoryIndex,
            intent.TargetBattleID,
            targetSlotIndex
        );
    }

    private void ProcessUnequipIntent(UnequipIntent intent)
    {
        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        if (!UnitCostProcessor.ValidateAndSpendForUnequip(ref state, intent))
        {
            Debug.LogWarning("[网关] 卸下装备请求被拦截 (AP不足)。");
            return;
        }

        if (!TurnManager.Instance.RealBattleState.IsValidBattleID(intent.DestinationBattleID))
        {
            bool success = InventoryProcessor.UnequipToLootBag(
                ref state,
                intent.TargetBattleID,
                intent.EquipmentSlotIndex,
                intent.DestinationInventoryIndex
            );
        }
        else
        {
            bool success = InventoryProcessor.UnequipToInventory(
    ref state,
    intent.TargetBattleID,
    intent.EquipmentSlotIndex,
    intent.DestinationBattleID,
    intent.DestinationInventoryIndex
);

            if (!success) Debug.LogWarning("[系统] 卸下装备失败！可能是背包已满。");
        }
    }

    private void ProcessEquipSwapIntent(EquipSwapIntent intent)
    {
        ref BattleState state = ref TurnManager.Instance.RealBattleState;
        var itemDB = RuntimeItemManager.ItemDB;

        if (!UnitCostProcessor.ValidateAndSpendForEquipSwap(ref state, intent, in itemDB, out EquipSwapMode mode))
        {
            Debug.LogWarning("[网关] 装备互换请求被拦截 (AP不足或部位不对)。");
            return;
        }

        ref UnitState srcState = ref state.GetUnitState(intent.SourceBattleID);
        int srcEquipUUID = CombatItemProcessor.GetEquipmentID(ref srcState, intent.SourceEquipmentIndex);

        ref UnitState dstState = ref state.GetUnitState(intent.TargetBattleID);
        int dstEquipUUID = CombatItemProcessor.GetEquipmentID(ref dstState, intent.TargetEquipmentIndex);

        switch (mode)
        {
            case EquipSwapMode.DirectMove:
                CombatItemProcessor.UnequipItem(ref state, intent.SourceBattleID, intent.SourceEquipmentIndex);
                CombatItemProcessor.EquipItem(ref state, intent.TargetBattleID, intent.TargetEquipmentIndex, srcEquipUUID);
                break;

            case EquipSwapMode.TrueSwap:
                CombatItemProcessor.UnequipItem(ref state, intent.SourceBattleID, intent.SourceEquipmentIndex);
                CombatItemProcessor.UnequipItem(ref state, intent.TargetBattleID, intent.TargetEquipmentIndex);

                CombatItemProcessor.EquipItem(ref state, intent.SourceBattleID, intent.SourceEquipmentIndex, dstEquipUUID);
                CombatItemProcessor.EquipItem(ref state, intent.TargetBattleID, intent.TargetEquipmentIndex, srcEquipUUID);
                break;

            case EquipSwapMode.PushToBackpack:
                InventoryProcessor.UnequipToInventory(ref state, intent.TargetBattleID, intent.TargetEquipmentIndex, intent.TargetBattleID, -1);
                CombatItemProcessor.EquipItem(ref state, intent.TargetBattleID, intent.TargetEquipmentIndex, srcEquipUUID);
                CombatItemProcessor.UnequipItem(ref state, intent.SourceBattleID, intent.SourceEquipmentIndex);
                break;
        }
    }

    private void HandleEquipmentSwapRequested(EquipmentSystem srcSys, int srcIndex, EquipmentSystem dstSys, int dstIndex, EquipmentSlot expectedSlot)
    {
        if (srcSys == null || dstSys == null) return;

        if (srcSys.battleID == dstSys.battleID && srcIndex == dstIndex) return;

        Unit initiator = GetInitiator(null, srcSys);

        ProcessEquipSwapIntent(new EquipSwapIntent
        {
            InitiatorBattleID = initiator.battleID,
            SourceBattleID = srcSys.battleID,
            SourceEquipmentIndex = srcIndex,
            TargetBattleID = dstSys.battleID,
            TargetEquipmentIndex = dstIndex,
            TargetSlotMask = expectedSlot
        });
    }

    private void HandleItemMove(InventoryData srcData, int srcIndex, InventoryData dstData, int dstIndex)
    {
        if (srcData == null || dstData == null || (srcData == dstData && srcIndex == dstIndex)) return;
        if (srcData == dstData && CharacterPanelUI.Instance != null && CharacterPanelUI.Instance.inventoryPanel.IsFiltered) return;

        bool isSrcWorld = srcData.ownerUnitID <= 0;
        bool isDstWorld = dstData.ownerUnitID <= 0;

        if (!isSrcWorld && !isDstWorld)
        {
            Unit srcUnit = GetInitiator(srcData, null);
            Unit dstUnit = GetInitiator(dstData, null);
            if (srcUnit == null || dstUnit == null) return;

            InventoryProcessor.SwapOrMergeItems(ref TurnManager.Instance.RealBattleState, srcUnit.battleID, srcIndex, dstUnit.battleID, dstIndex);
        }
        else if (isSrcWorld && !isDstWorld)
        {
            Unit dstUnit = GetInitiator(dstData, null);
            if (dstUnit == null) return;

            ProcessLooting(srcData, srcIndex, dstData, dstIndex, dstUnit.battleID);
        }
        else if (!isSrcWorld && isDstWorld)
        {
            Unit srcUnit = GetInitiator(srcData, null);
            if (srcUnit == null) return;

            ProcessDropping(srcData, srcIndex, srcUnit.battleID, dstData, dstIndex);
        }
        else
        {
            ProcessWorldToWorldMove(srcData, srcIndex, dstData, dstIndex);
        }
    }

    private void ProcessDropping(InventoryData srcPlayerData, int srcIndex, int playerBattleID, InventoryData dstWorldData, int dstIndex)
    {
        InventorySlotState srcSlot = srcPlayerData.slots[srcIndex];
        if (srcSlot.IsEmpty) return;

        ItemInstance itemToDrop = srcSlot.GetItemInstance();
        int amountToDrop = srcSlot.stackSize;
        int targetUUID = srcSlot.itemUUID;

        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        bool removed = InventoryProcessor.RemoveItem(ref state, playerBattleID, targetUUID, amountToDrop);

        if (removed)
        {
            InventorySlotState dstSlot = dstWorldData.slots[dstIndex];

            if (dstSlot.IsEmpty)
            {
                dstSlot.itemUUID = targetUUID;
                dstSlot.stackSize = amountToDrop;
            }
            else if (dstSlot.itemUUID == targetUUID && itemToDrop.IsStackable)
            {
                dstSlot.stackSize += amountToDrop;
            }

            dstWorldData.slots[dstIndex] = dstSlot;
            dstWorldData.MarkAsChanged();
        }
    }

    private void ProcessLooting(InventoryData srcWorldData, int srcIndex, InventoryData dstPlayerData, int dstIndex, int playerBattleID)
    {
        InventorySlotState srcSlot = srcWorldData.slots[srcIndex];
        if (srcSlot.IsEmpty) return;

        ItemInstance itemToLoot = srcSlot.GetItemInstance();
        int amountToLoot = srcSlot.stackSize;

        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        int successfullyAddedCount = InventoryProcessor.AddItemToIndex(ref state, playerBattleID, dstIndex, itemToLoot, amountToLoot);

        if (successfullyAddedCount < amountToLoot)
        {
            int remainingToLoot = amountToLoot - successfullyAddedCount;
            successfullyAddedCount += InventoryProcessor.AddItem(ref state, playerBattleID, itemToLoot, remainingToLoot);
        }

        if (successfullyAddedCount > 0)
        {
            srcSlot.stackSize -= successfullyAddedCount;

            if (srcSlot.stackSize <= 0)
            {
                srcSlot.Clear();
            }

            srcWorldData.slots[srcIndex] = srcSlot;
            srcWorldData.MarkAsChanged();
            EventManager.TriggerUnitInventoryChanged(playerBattleID);
        }
        else
        {
            Debug.LogWarning("[系统] 玩家背包已满，无法拾取该物品！");
        }
    }

    private void ProcessWorldToWorldMove(InventoryData srcData, int srcIndex, InventoryData dstData, int dstIndex)
    {
        InventorySlotState srcSlot = srcData.slots[srcIndex];
        InventorySlotState dstSlot = dstData.slots[dstIndex];

        if (srcSlot.IsEmpty) return;

        ItemInstance srcItem = srcSlot.GetItemInstance();
        ItemInstance dstItem = dstSlot.GetItemInstance();

        if (dstItem != null && srcItem.IsSameAs(dstItem) && dstItem.IsStackable)
        {
            int spaceRemaining = dstItem.MaxStack - dstSlot.stackSize;
            if (spaceRemaining > 0)
            {
                int amountToMove = Mathf.Min(srcSlot.stackSize, spaceRemaining);
                dstSlot.stackSize += amountToMove;
                srcSlot.stackSize -= amountToMove;

                if (srcSlot.stackSize <= 0) srcSlot.Clear();

                srcData.slots[srcIndex] = srcSlot;
                dstData.slots[dstIndex] = dstSlot;
            }
        }
        else
        {
            srcData.slots[srcIndex] = dstSlot;
            dstData.slots[dstIndex] = srcSlot;
        }

        srcData.MarkAsChanged();
        if (srcData != dstData) dstData.MarkAsChanged();
    }

    private void HandleEquipRequest(InventoryData srcData, int srcIndex, EquipmentSystem targetEqSys, int targetSlotIndex, EquipmentSlot expectedSlot)
    {
        if (srcData == null || targetEqSys == null) return;

        if (srcData.ownerUnitID <= 0)
        {
            Debug.LogWarning("[系统] 必须先将物品拾取到背包中才能装备！");
            return;
        }

        Unit initiator = GetInitiator(srcData, null);
        if (initiator == null) return;

        EquipIntent intent = new EquipIntent
        {
            InitiatorBattleID = initiator.battleID,
            SourceBattleID = initiator.battleID,
            SourceInventoryIndex = srcIndex,
            TargetBattleID = targetEqSys.battleID,
            TargetSlot = expectedSlot
        };

        ProcessEquipIntent(intent);
    }

    private void HandleItemRightClick(InventoryData srcData, int srcIndex)
    {
        if (srcData == null || !srcData.IsValidIndex(srcIndex)) return;
        InventorySlotState srcSlot = srcData.slots[srcIndex];
        if (srcSlot.IsEmpty) return;

        ItemInstance item = srcSlot.GetItemInstance();
        if (item == null) return;

        if (item.data == null)
        {
            Debug.LogError($"[报错排查] 物品(UUID:{srcSlot.itemUUID})的 data 引用为空！请检查生成逻辑或读档逻辑。");
            return;
        }

        int capturedUUID = srcSlot.itemUUID;

        Unit targetUnit = CharacterPanelUI.Instance?.CurrentUnit;

        if (targetUnit == null && GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID != -1)
        {
            int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
            targetUnit = UnitRegistry.GetAvatar(leaderID);
        }

        List<ContextMenuUI.Option> options = new List<ContextMenuUI.Option>();

        if (srcData.ownerUnitID <= 0)
        {
            options.Add(new ContextMenuUI.Option
            {
                text = "Loot",
                action = () => ExecuteSmartLoot(srcData, srcIndex, targetUnit),
                isInteractable = targetUnit != null
            });
        }
        else
        {
            if (item.data.actionLogics != null)
            {
                foreach (var logic in item.data.actionLogics)
                {
                    if (logic == null)
                    {
                        Debug.LogWarning($"[警告] 物品 {item.ItemName} 的 actionLogics 列表中包含空(null)元素，请检查该物品的 ScriptableObject 面板！");
                        continue;
                    }

                    Type logicType = logic.GetType();

                    if (menuHandlersRegistry.TryGetValue(logicType, out ContextMenuHandler handler))
                    {
                        handler.Invoke(item, targetUnit, capturedUUID, srcData, srcIndex, options);
                    }
                }
            }
        }

        if (options.Count == 1 && options[0].isInteractable)
        {
            options[0].action?.Invoke();
            EventManager.TriggerUnitInventoryChanged(targetUnit?.battleID ?? -1);
        }
        else if (options.Count > 0)
        {
            if (ContextMenuUI.Instance != null)
            {
                if (PlayerInputManager.Instance == null)
                {
                    Debug.LogError("[报错排查] PlayerInputManager.Instance 为 null！场景中是否遗漏了该物体？");
                    return;
                }

                ContextMenuUI.Instance.Show(PlayerInputManager.Instance.GetPointerPosition(), options);
            }
            else
            {
                Debug.LogError("找不到 ContextMenuUI，请检查场景中是否挂载了该脚本！");
            }
        }
    }

    private void ExecuteSmartLoot(InventoryData srcWorldData, int srcIndex, Unit targetUnit)
    {
        if (targetUnit == null) return;

        InventorySlotState srcSlot = srcWorldData.slots[srcIndex];
        if (srcSlot.IsEmpty) return;

        ItemInstance itemToLoot = srcSlot.GetItemInstance();
        int amountToLoot = srcSlot.stackSize;

        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        int successfullyAddedCount = InventoryProcessor.AddItem(ref state, targetUnit.battleID, itemToLoot, amountToLoot);

        if (successfullyAddedCount > 0)
        {
            srcSlot.stackSize -= successfullyAddedCount;

            if (srcSlot.stackSize <= 0)
            {
                srcSlot.Clear();
            }

            srcWorldData.slots[srcIndex] = srcSlot;
            srcWorldData.MarkAsChanged();
        }
        else
        {
            Debug.LogWarning($"[系统] {targetUnit.unitName} 的背包已满，无法拾取！");
        }
    }

    private void HandleEquipmentRightClick(EquipmentSystem eqSys, int slotIndex)
    {
        if (eqSys == null) return;
        Unit initiator = GetInitiator(null, eqSys);

        ProcessUnequipIntent(new UnequipIntent
        {
            InitiatorBattleID = initiator.battleID,
            TargetBattleID = eqSys.battleID,
            EquipmentSlotIndex = slotIndex,
            DestinationBattleID = eqSys.battleID,
            DestinationInventoryIndex = -1
        });
    }

    private void ExecuteSmartEquip(InventoryData srcData, int srcIndex, EquipmentSystem targetEqSys, EquipComponent equipComp)
    {
        Unit initiator = GetInitiator(srcData, null);
        if (initiator == null || targetEqSys == null) return;

        EquipmentSlot bestSlotEnum = FindBestEmptySlot(targetEqSys, equipComp);

        EquipIntent intent = new EquipIntent
        {
            InitiatorBattleID = initiator.battleID,
            SourceBattleID = initiator.battleID,
            SourceInventoryIndex = srcIndex,
            TargetBattleID = targetEqSys.battleID,
            TargetSlot = bestSlotEnum
        };

        ProcessEquipIntent(intent);
    }

    private EquipmentSlot FindBestEmptySlot(EquipmentSystem targetEqSys, EquipComponent equipComp)
    {
        EquipmentSlot firstValidSlot = EquipmentSlot.None;

        foreach (uint maskValue in BitMath.IterateFlags((uint)equipComp.EquipmentSlotFlag))
        {
            EquipmentSlot currentSlot = (EquipmentSlot)maskValue;

            if (firstValidSlot == EquipmentSlot.None)
                firstValidSlot = currentSlot;

            int index = EquipmentSystem.GetIndexFromSlot(currentSlot);
            if (index != -1 && targetEqSys.equipmentUUIDs[index] == 0)
            {
                return currentSlot;
            }
        }

        return firstValidSlot;
    }

    private void ExecuteActionFromMenu<T>(Unit unit, int itemUUID) where T : BaseAction
    {
        if (unit == null) return;

        T action = unit.GetComponent<T>();
        if (action != null)
        {
            ActionPayload payload = new ActionPayload(unit, null, itemUUID);
            EventManager.TriggerAllUICloseRequested();

            EventManager.TriggerActionIntentReceived(action, payload);
        }
        else
        {
            Debug.LogWarning($"[系统] 角色 {unit.unitName} 身上没有找到对应的动作组件 {typeof(T).Name}！");
        }
    }

    private Unit GetInitiator(InventoryData srcInv, EquipmentSystem srcEq)
    {
        if (srcEq != null)
            return srcEq.GetComponent<Unit>();

        if (srcInv != null && srcInv.ownerUnitID != -1)
        {
            Unit owner = UnitRegistry.GetAvatar(srcInv.ownerUnitID);
            if (owner != null) return owner;
        }

        if (TurnManager.Instance != null)
        {
            return TurnManager.Instance.currentUnit;
        }

        return null;
    }

    private void HandleUnequipToSlotRequest(EquipmentSystem eqSys, int eqSlotIndex, InventoryData dstData, int dstIndex)
    {
        if (eqSys == null || dstData == null) return;
        Unit initiator = GetInitiator(null, eqSys);
        Unit dstUnit = GetInitiator(dstData, null);
        ProcessUnequipIntent(new UnequipIntent
        {
            InitiatorBattleID = initiator.battleID,
            TargetBattleID = eqSys.battleID,
            EquipmentSlotIndex = eqSlotIndex,

            DestinationBattleID = dstUnit != null ? dstUnit.battleID : eqSys.battleID,
            DestinationInventoryIndex = dstIndex
        });
    }

    private bool CanAffordEquip(Unit initiator)
    {
        if (TurnManager.Instance != null && TurnManager.Instance.currentState == GameState.Combat)
        {
            if (initiator == null || !(initiator.GetStateRef().controller == UnitController.Player)) return false;
            return initiator.actionPoints >= 1;
        }
        return true;
    }

    private bool CanAffordAction<T>(Unit unit, int itemUUID) where T : BaseAction
    {
        if (unit == null) return false;
        T action = unit.GetComponent<T>();
        if (action == null) return false;

        ActionPayload dummyPayload = new ActionPayload(unit, null, itemUUID); return action.HasEnoughResources(ref TurnManager.Instance.RealBattleState, dummyPayload);
    }
}