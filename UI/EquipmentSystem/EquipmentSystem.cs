using System;
using UnityEngine;

public class EquipmentSystem : MonoBehaviour
{
    public const int SLOT_HEAD = 0;
    public const int SLOT_BODY = 1;
    public const int SLOT_FEET = 2;
    public const int SLOT_MAIN_HAND = 3; public const int SLOT_OFF_HAND = 4; public const int SLOT_RING_1 = 5;
    public const int SLOT_RING_2 = 6;

    private const int TOTAL_SLOTS = 7;

    private ref UnitState GetStateRef() => ref unit.GetStateRef();

    private void EnsureSlotsInitialized(ref UnitState state)
    {
        while (state.equipmentUUIDs.Length < TOTAL_SLOTS)
        {
            state.equipmentUUIDs.Add(0);
        }
    }

    public int[] equipmentUUIDs
    {
        get
        {
            if (TurnManager.Instance == null || battleID == -1)
                return new int[EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT];

            ref UnitState state = ref TurnManager.Instance.RealBattleState.GetUnitState(battleID);
            if (state.IsEmpty) return new int[EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT];

            CombatItemProcessor.InitializeEquipmentSlots(ref state);

            int[] uuids = new int[EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT];
            for (int i = 0; i < EquipmentSlotIndex.EQUIPMENT_SLOT_COUNT; i++)
            {
                uuids[i] = state.equipmentUUIDs[i];
            }
            return uuids;
        }
    }

    private CharacterStats stats;
    private Unit unit;

    public int battleID => unit != null ? unit.battleID : -1;

    public event Action OnEquipmentChanged;

    private void Awake()
    {
        stats = GetComponent<CharacterStats>();
        unit = GetComponent<Unit>();
    }

    public void SetEquipment(int slotIndex, int uuid)
    {
        if (battleID == -1 || TurnManager.Instance == null) return;
        CombatItemProcessor.EquipItem(ref TurnManager.Instance.RealBattleState, battleID, slotIndex, uuid);
    }

    public void ClearSlot(int slotIndex)
    {
        if (battleID == -1 || TurnManager.Instance == null) return;
        CombatItemProcessor.UnequipItem(ref TurnManager.Instance.RealBattleState, battleID, slotIndex);
    }

    private void OnEnable()
    {
        EventManager.OnUnitEquipmentChanged += HandleUnitEquipmentChanged;
        CombatEvent.OnCombatStarted += HandleCombatStarted;
    }

    private void OnDisable()
    {
        EventManager.OnUnitEquipmentChanged -= HandleUnitEquipmentChanged;
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
    }

    private void HandleUnitEquipmentChanged(int changedBattleID)
    {
        if (this.battleID != -1 && this.battleID == changedBattleID)
        {
            OnEquipmentChanged?.Invoke();
        }
    }

    private void HandleCombatStarted()
    {
        if (battleID != -1 && TurnManager.Instance != null)
        {
            ref UnitState state = ref TurnManager.Instance.RealBattleState.GetUnitState(battleID);

            CombatItemProcessor.InitializeEquipmentSlots(ref state);

            OnEquipmentChanged?.Invoke();
        }
    }

    public ItemInstance GetItemAt(int slotIndex)
    {
        if (TurnManager.Instance == null || battleID == -1) return null;

        ref UnitState state = ref TurnManager.Instance.RealBattleState.GetUnitState(battleID);
        if (state.IsEmpty || state.equipmentUUIDs.Length <= slotIndex) return null;

        return RuntimeItemManager.GetItem(state.equipmentUUIDs[slotIndex]);
    }

    public static int GetIndexFromSlot(EquipmentSlot slot)
    {
        switch (slot)
        {
            case EquipmentSlot.Head: return EquipmentSlotIndex.HEAD;
            case EquipmentSlot.Body: return EquipmentSlotIndex.BODY;
            case EquipmentSlot.Feet: return EquipmentSlotIndex.FEET;
            case EquipmentSlot.MainHand: return EquipmentSlotIndex.MAIN_HAND;
            case EquipmentSlot.OffHand: return EquipmentSlotIndex.OFF_HAND;
            case EquipmentSlot.Ring1: return EquipmentSlotIndex.RING_1;
            case EquipmentSlot.Ring2: return EquipmentSlotIndex.RING_2;
            default: return -1;
        }
    }

    public static EquipmentSlot GetSlotEnumFromIndex(int index)
    {
        return index switch
        {
            EquipmentSlotIndex.HEAD => EquipmentSlot.Head,
            EquipmentSlotIndex.BODY => EquipmentSlot.Body,
            EquipmentSlotIndex.FEET => EquipmentSlot.Feet,
            EquipmentSlotIndex.MAIN_HAND => EquipmentSlot.MainHand,
            EquipmentSlotIndex.OFF_HAND => EquipmentSlot.OffHand,
            EquipmentSlotIndex.RING_1 => EquipmentSlot.Ring1,
            EquipmentSlotIndex.RING_2 => EquipmentSlot.Ring2,
            _ => EquipmentSlot.None
        };
    }
}