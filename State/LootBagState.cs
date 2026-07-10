public class LootBagState
{
    public int BagID { get; private set; }

    public int GridPosition { get; set; }

    public InventoryData ContainerData { get; private set; }

    public LootBagState(int id, int flatIndex, int capacity = 9)
    {
        BagID = id;
        GridPosition = flatIndex;

        ContainerData = new InventoryData(capacity, -1);
    }

    public bool IsEmpty()
    {
        for (int i = 0; i < ContainerData.capacity; i++)
        {
            if (!ContainerData.slots[i].IsEmpty) return false;
        }
        return true;
    }
}