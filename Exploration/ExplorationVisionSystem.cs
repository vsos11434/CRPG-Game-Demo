using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class ExplorationVisionSystem : MonoBehaviour
{
    [Header("视觉配置")]
    [Tooltip("用于绘制敌方视野的颜色类型")]
    public GridVisualType hostileVisionColor = GridVisualType.Red_Aggressive;

    private List<Node2D> cachedVisionNodes = new List<Node2D>(32);
    private bool isVisionActive = false;

    private void OnEnable()
    {
        ExplorationEvent.OnGlobalVisionMapUpdated += HandleGlobalVisionUpdated;
        ExplorationEvent.OnExplorationHalted += HandleExplorationHalted;
        CombatEvent.OnCombatStarted += HandleCombatStarted;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnGlobalVisionMapUpdated -= HandleGlobalVisionUpdated;
        ExplorationEvent.OnExplorationHalted -= HandleExplorationHalted;
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
    }

    private void HandleGlobalVisionUpdated(IEnumerable<int2> visionTiles)
    {
        cachedVisionNodes.Clear();

        if (TurnManager.Instance == null || TurnManager.Instance.grid == null) return;

        foreach (int2 pos in visionTiles)
        {
            Node2D node = TurnManager.Instance.grid.GetNode(pos.x, pos.y);
            if (node != null)
            {
                cachedVisionNodes.Add(node);
            }
        }

        isVisionActive = cachedVisionNodes.Count > 0;
    }

    private void HandleExplorationHalted()
    {
    }

    private void HandleCombatStarted()
    {
    }

    private void LateUpdate()
    {
        if (!isVisionActive) return;

        int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
        Unit leaderUnit = UnitRegistry.GetAvatar(leaderID);

        if (leaderUnit == null) return;

        if (TurnManager.Instance.RealBattleState.IsInCombat(leaderUnit.battleID))
            return;

        if (GridSystemVisual.Instance != null && cachedVisionNodes.Count > 0)
        {
            GridSystemVisual.Instance.AddVisualRequest(cachedVisionNodes, hostileVisionColor);
        }
    }
}