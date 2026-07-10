using System;
using Unity.Collections;

[Serializable]
public struct UnitState
{
    public int battleID; public UnitFaction faction;
    public UnitController controller;

    public bool isDead;

    public int currentHP;
    public int currentMovePoints;
    public int actionPoints;
    public int bonusActionPoints;
    public int remainingRetaliations;

    public int initiative;
    public bool isTurnActive;
    public bool hasWaitedThisRound;

    public StatCache statsCache;
    public StatCache baseStats;

    public int gridX;
    public int gridY;

    public ActionID availableActionFlags;

    public FixedList32Bytes<int> equipmentUUIDs;

    public FixedList128Bytes<InventorySlotState> backpackSlots;

    public FixedList128Bytes<UnitFactInstance> activeConditions;

    public FixedList32Bytes<SpellState> knownSpells;

    public bool IsEmpty => battleID == 0;

    public UnitState Clone()
    {
        return this;
    }
}