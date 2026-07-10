using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

[RequireComponent(typeof(Unit), typeof(UnitExplorationMovement))]
[RequireComponent(typeof(EnemyVisionProfile))]
public class ExplorationEnemyAI : MonoBehaviour
{
    [Header("漫游设置 (Tether)")]
    [Tooltip("怪物允许离开出生点的最大格数")]
    public int roamingRadius = 4;

    private Unit unit;
    private UnitExplorationMovement movement;
    private EnemyVisionProfile visionProfile;

    private Node2D anchorNode;

    private bool isMoving = false;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        movement = GetComponent<UnitExplorationMovement>();
        visionProfile = GetComponent<EnemyVisionProfile>();
    }

    private void OnEnable()
    {
        ExplorationEvent.OnExplorationHalted += HandleExplorationHalted;
        CombatEvent.OnCombatStarted += HandleCombatStarted;

        ExplorationEvent.OnExplorationTick += OnExplorationTick;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnExplorationHalted -= HandleExplorationHalted;
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
        ExplorationEvent.OnExplorationTick -= OnExplorationTick;
    }

    public void SetAnchor(Node2D node)
    {
        anchorNode = node;
    }

    public void OnExplorationTick(float roamProbability)
    {
        bool isGlobalCombat = TurnManager.Instance.currentState == GameState.Combat;
        bool amIInCombat = TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID);

        if (isGlobalCombat && amIInCombat) return;

        if (unit.GetStateRef().IsEmpty ||
    unit.GetStateRef().isDead ||
    unit.GetStateRef().controller == UnitController.Player ||
    isMoving || movement.IsMovingPhysically)
        {
            return;
        }

        if (anchorNode == null) anchorNode = unit.GetCurrentLogicalNode();

        if (Dice.Roll(1, 100) > (roamProbability * 100))
        {
            return;
        }

        StartCoroutine(RoamRoutine());
    }

    private IEnumerator RoamRoutine()
    {
        isMoving = true;
        Node2D startNode = unit.GetCurrentLogicalNode();

        Node2D targetNode = GetRandomWalkableNodeWithinRadius(startNode);

        if (targetNode != null && targetNode != startNode)
        {
            List<Node2D> path = PathfindingUtility.FindPath(
    ref TurnManager.Instance.RealBattleState,
    startNode,
    targetNode,
    unit.battleID,
    0f,
    1000,
    targetNode
);

            if (path != null && path.Count > 1)
            {
                Node2D nextNode = path[1];

                FixedList32Bytes<int> occupantIDList = new FixedList32Bytes<int>();
                int counts = TurnManager.Instance.RealBattleState.FindOccupyingUnit(GridPositionProcessor.GetFlatIndex(nextNode.gridX, nextNode.gridY), in GridPositionProcessor.CachedSharedData, ref occupantIDList);
                if (counts == 0)
                {
                    GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, nextNode.gridX, nextNode.gridY);

                    yield return movement.MoveTo(startNode, nextNode);

                    if (visionProfile != null)
                    {
                        visionProfile.NotifyVisionChanged();
                    }

                    Node2DStaticState myNode = GridPositionProcessor.GetStaticState(in GridPositionProcessor.CachedSharedData, unit.GetStateRef().gridX, unit.GetStateRef().gridY);

                    foreach (var u in TurnManager.Instance.allUnitsInBattle)
                    {
                        if (u == unit || u.GetStateRef().isDead) continue;

                        if (TurnManager.Instance.RealBattleState.IsInCombat(u.battleID))
                        {
                            UnitState uState = TurnManager.Instance.RealBattleState.GetUnitState(u.battleID);
                            Node2DStaticState targetNodeStatic = GridPositionProcessor.GetStaticState(in GridPositionProcessor.CachedSharedData, uState.gridX, uState.gridY);

                            if (PathfindingUtility.CheckLineOfSight(in GridPositionProcessor.CachedSharedData, myNode, targetNodeStatic))
                            {
                                Debug.Log($"<color=red>[游荡遭遇]</color> 敌人 {unit.unitName} 游荡时察觉到了正在交战的 {u.unitName}！");

                                VisionPayload payload = new VisionPayload(u.battleID, unit.battleID);
                                ExplorationEvent.TriggerHostileIntent(new HostileIntentContext(payload));
                                break;
                            }
                        }
                    }

                    if (visionProfile != null)
                    {
                        visionProfile.NotifyVisionChanged();
                    }
                }
            }
        }

        isMoving = false;
    }

    private Node2D GetRandomWalkableNodeWithinRadius(Node2D current)
    {
        List<Node2D> candidates = new List<Node2D>(16);

        for (int x = -roamingRadius; x <= roamingRadius; x++)
        {
            for (int y = -roamingRadius; y <= roamingRadius; y++)
            {
                Node2D node = TurnManager.Instance.grid.GetNode(anchorNode.gridX + x, anchorNode.gridY + y);

                if (node == null || !node.isWalkable || node == current) continue;

                if (Mathf.Abs(x) + Mathf.Abs(y) <= roamingRadius)
                {
                    if (TurnManager.Instance.GetNodeOccupant(node.gridX, node.gridY) == -1)
                    {
                        candidates.Add(node);
                    }
                }
            }
        }

        if (candidates.Count > 0)
        {
            return candidates[Dice.Roll(1, candidates.Count) - 1];
        }
        return null;
    }

    private void HandleExplorationHalted()
    {
        isMoving = false;
    }

    private void HandleCombatStarted()
    {
        isMoving = false;
    }
}