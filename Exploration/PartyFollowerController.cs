using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

[RequireComponent(typeof(Unit), typeof(UnitExplorationMovement))]
[RequireComponent(typeof(Unit))]
public class PartyFollowerController : MonoBehaviour
{
    [Header("移动表现设置")]
    public float moveSpeed = 5f;

    [SerializeField, Tooltip("回归模式下重寻路间隔")]
    private float regroupRetryInterval = 0.2f;

    private Unit unit;
    private Coroutine currentMoveRoutine;

    private UnitExplorationMovement movement;

    private bool isFollowing = false;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        movement = GetComponent<UnitExplorationMovement>();
    }

    private void OnEnable()
    {
        ExplorationEvent.OnFormationModeChanged += HandleFormationChanged;
        ExplorationEvent.OnExplorationNodeReached += HandleExplorationNodeReached;
        ExplorationEvent.OnExplorationHalted += HandleExplorationHalted;
        CombatEvent.OnActiveUnitSwitched += HandleLeaderSwitched;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnFormationModeChanged -= HandleFormationChanged;
        ExplorationEvent.OnExplorationNodeReached -= HandleExplorationNodeReached;
        ExplorationEvent.OnExplorationHalted -= HandleExplorationHalted;
        CombatEvent.OnActiveUnitSwitched -= HandleLeaderSwitched;
    }

    private void HandleExplorationNodeReached(int eventGlobalID, Node2D node)
    {
        if (unit.controller != UnitController.Player || GlobalStateRegistry.PartyRoster.IsLeader(unit.globalID)) return;
        if (TurnManager.Instance == null || TurnManager.Instance.currentState != GameState.Exploration) return;

        PartyFormationMode currentMode = GlobalStateRegistry.PartyRoster.CurrentFormation;
        if (currentMode != PartyFormationMode.Grouped || !GlobalStateRegistry.PartyRoster.IsLeader(eventGlobalID)) return;

        if (!isFollowing)
        {
            currentMoveRoutine = StartCoroutine(FollowHistoryRoutine());
        }
    }

    private IEnumerator FollowHistoryRoutine()
    {
        isFollowing = true;

        while (GlobalStateRegistry.PartyRoster.CurrentFormation == PartyFormationMode.Grouped)
        {
            int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
            Unit leader = UnitRegistry.GetAvatar(leaderID);
            if (leader == null) break;

            var brain = leader.GetComponent<ExplorationPlayerController>();
            if (brain == null || !brain.TryGetHistoryNodeAt(unit.globalID, out Node2D targetNode))
            {
                unit.Presentation.SetWalkingState(false);
                break;
            }

            Node2D startNode = unit.GetCurrentLogicalNode();
            if (startNode == targetNode) break;
            List<Node2D> path = PathfindingUtility.FindPath(
    ref TurnManager.Instance.RealBattleState,
    startNode,
    targetNode,
    unit.battleID,
    0f,
    1000,
    targetNode);

            if (path == null || path.Count < 2)
            {
                unit.Presentation.SetWalkingState(false);
                yield return new WaitForSeconds(regroupRetryInterval);
                continue;
            }

            Node2D nextNode = path[1];

            int occupantID = TurnManager.Instance.GetNodeOccupant(nextNode.gridX, nextNode.gridY);
            if (occupantID != -1 && occupantID != unit.battleID)
            {
                unit.Presentation.SetWalkingState(false);
                yield return new WaitForSeconds(regroupRetryInterval);
                continue;
            }

            GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, nextNode.gridX, nextNode.gridY);
            yield return movement.MoveTo(startNode, nextNode);
        }

        isFollowing = false;
        unit.Presentation.SetWalkingState(false);
    }

    private void ExecuteStep(Node2D targetNode)
    {
        if (movement.IsMovingPhysically) return;
        currentMoveRoutine = StartCoroutine(StepSequenceRoutine(targetNode));
    }

    private IEnumerator StepSequenceRoutine(Node2D targetNode)
    {
        Node2D startNode = unit.GetCurrentLogicalNode();

        GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, targetNode.gridX, targetNode.gridY);

        yield return movement.MoveTo(startNode, targetNode);

        int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
        Unit leader = UnitRegistry.GetAvatar(leaderID);
        if (leader != null)
        {
            var brain = leader.GetComponent<ExplorationPlayerController>();
            if (brain != null && brain.TryGetHistoryNodeAt(unit.globalID, out Node2D nextNode))
            {
                if (nextNode != targetNode)
                {
                    ExecuteStep(nextNode);
                }
            }
        }
    }

    public void ForceVisualMoveTo(Node2D startNode, Node2D targetNode)
    {
        StopCurrentMovement();
        currentMoveRoutine = movement.MoveTo(startNode, targetNode);
    }

    private void HandleFormationChanged(PartyFormationMode oldMode, PartyFormationMode newMode)
    {
        if (unit.controller != UnitController.Player || GlobalStateRegistry.PartyRoster.IsLeader(unit.globalID)) return;

        StopCurrentMovement();
    }

    private IEnumerator RegroupingRoutine()
    {
        while (GlobalStateRegistry.PartyRoster.CurrentFormation == PartyFormationMode.Regrouping)
        {
            int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
            Unit leader = UnitRegistry.GetAvatar(leaderID);
            if (leader == null) break;

            Node2D current = unit.GetCurrentLogicalNode();
            Node2D leaderNode = leader.GetCurrentLogicalNode();

            int N = GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.Length;
            int pivot = GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.IndexOf(leaderID);
            int myIdx = GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.IndexOf(unit.globalID);
            int rank = ((myIdx - pivot + N) % N) - 1;

            if (PathfindingUtility.GetTileDistance(current, leaderNode) <= (rank + 1)) break;

            List<Node2D> path = PathfindingUtility.FindPath(ref TurnManager.Instance.RealBattleState, current, leaderNode, unit.battleID, 0f, 1000, leaderNode);

            if (path == null || path.Count < 2)
            {
                unit.Presentation.SetWalkingState(false); yield return new WaitForSeconds(regroupRetryInterval);
                continue;
            }

            Node2D next = path[1];
            int occID = TurnManager.Instance.GetNodeOccupant(next.gridX, next.gridY);
            if (occID != -1 && occID != unit.battleID && occID != leader.battleID)
            {
                unit.Presentation.SetWalkingState(false); yield return new WaitForSeconds(regroupRetryInterval);
                continue;
            }

            GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, next.gridX, next.gridY);

            yield return movement.MoveTo(current, next);
        }
        unit.Presentation.SetWalkingState(false);
    }

    private void HandleLeaderSwitched(ActiveUnitSwitchContext ctx) => StopCurrentMovement();

    private void HandleExplorationHalted() => StopCurrentMovement();

    private void StopCurrentMovement()
    {
        if (currentMoveRoutine != null) StopCoroutine(currentMoveRoutine);
        movement.StopMovement(currentMoveRoutine);
        isFollowing = false;
    }
}