using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewLootEntrySO", menuName = "Game/Inventory/Loot Entry SO")]
public class LootEntrySO : ScriptableObject
{
    public ItemData itemData;
    public byte weight;
    public List<LootWeightPair> lootWeightPairs = new List<LootWeightPair>();
}