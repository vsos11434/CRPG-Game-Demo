public struct EquipIntent
{
    public int InitiatorBattleID; public int SourceBattleID; public int SourceInventoryIndex;
    public int TargetBattleID; public EquipmentSlot TargetSlot;
}

public struct UnequipIntent
{
    public int InitiatorBattleID; public int TargetBattleID; public int EquipmentSlotIndex; public int DestinationBattleID; public int DestinationInventoryIndex;
}

public struct EquipSwapIntent
{
    public int InitiatorBattleID;
    public int SourceBattleID;
    public int SourceEquipmentIndex;
    public int TargetBattleID;
    public int TargetEquipmentIndex;
    public EquipmentSlot TargetSlotMask;
}

public enum EquipSwapMode
{
    DirectMove, TrueSwap, PushToBackpack
}