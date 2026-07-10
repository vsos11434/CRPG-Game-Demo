using Newtonsoft.Json;
using System;
using System.Runtime.InteropServices;
using UnityEngine;

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct InventorySlotState
{
    [SerializeField] private ushort _itemUUID;
    [SerializeField] private byte _stackSize;

    [JsonProperty]
    public int itemUUID
    {
        get => _itemUUID;
        set => _itemUUID = (ushort)value;
    }

    [JsonProperty]
    public int stackSize
    {
        get => _stackSize;
        set => _stackSize = (byte)value;
    }

    [JsonConstructor]
    public InventorySlotState(int itemUUID, int stackSize)
    {
        _itemUUID = (ushort)itemUUID;
        _stackSize = (byte)stackSize;
    }

    public void AddToStack(int amount)
    {
        int newAmount = stackSize + amount;
        stackSize = newAmount > byte.MaxValue ? byte.MaxValue : newAmount;
    }

    public void RemoveFromStack(int amount)
    {
        int newAmount = stackSize - amount;
        if (newAmount <= 0)
        {
            Clear();
        }
        else
        {
            stackSize = newAmount;
        }
    }

    public void Clear()
    {
        itemUUID = 0;
        stackSize = 0;
    }

    public ItemInstance GetItemInstance()
    {
        return RuntimeItemManager.GetItem(itemUUID);
    }

    public bool IsEmpty => itemUUID == 0 || stackSize <= 0;
}