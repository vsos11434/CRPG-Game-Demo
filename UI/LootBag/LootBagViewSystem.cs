using System.Collections.Generic;
using UnityEngine;

public class LootBagViewSystem : MonoBehaviour
{
    public GameObject lootBagPrefab;
    private Dictionary<int, GameObject> activeVisuals = new Dictionary<int, GameObject>();

    private void OnEnable()
    {
        CombatEvent.OnLootBagSpawned += SpawnBagVisual;
        ExplorationEvent.OnLootBagDestroyed += DestroyBagVisual;
    }

    private void OnDisable()
    {
        CombatEvent.OnLootBagSpawned -= SpawnBagVisual;
        ExplorationEvent.OnLootBagDestroyed -= DestroyBagVisual;
    }

    private void SpawnBagVisual(LootBagState state)
    {
        int x = state.GridPosition % GridPositionProcessor.GridSizeX;
        int y = state.GridPosition / GridPositionProcessor.GridSizeX;

        Vector3 worldPos = TurnManager.Instance.grid.GetWorldPositionFromGrid(x, y);

        GameObject bagObj = Instantiate(lootBagPrefab, worldPos, Quaternion.identity, this.transform);

        LootBagController controller = bagObj.GetComponent<LootBagController>();
        if (controller != null)
        {
            controller.BindData(state);
        }
        else
        {
            Debug.LogError("[视觉系统] 战利品预制体上缺少 LootBagController 脚本！");
        }

        activeVisuals.Add(state.BagID, bagObj);
    }

    private void DestroyBagVisual(int bagID)
    {
        if (activeVisuals.TryGetValue(bagID, out GameObject bagObj))
        {
            Destroy(bagObj);
            activeVisuals.Remove(bagID);
        }
    }
}