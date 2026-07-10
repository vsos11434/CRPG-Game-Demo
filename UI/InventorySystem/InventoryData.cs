using System;

[Serializable]
public class InventoryData
{
    public int capacity;
    public InventorySlotState[] slots; public int ownerUnitID = -1;

    public event Action OnDataChanged;

    public InventoryData(int capacity, int battleID = -1)
    {
        this.capacity = capacity;
        slots = new InventorySlotState[capacity];

        for (int i = 0; i < capacity; i++)
        {
            slots[i] = new InventorySlotState();
        }

        ownerUnitID = battleID;
    }

    public bool IsValidIndex(int index)
    {
        return index >= 0 && index < capacity;
    }

    public void MarkAsChanged()
    {
        OnDataChanged?.Invoke();
    }
}