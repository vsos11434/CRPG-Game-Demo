using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

[RequireComponent(typeof(Unit))]
[RequireComponent(typeof(Unit), typeof(UnitExplorationMovement))]
public class ExplorationPlayerController : MonoBehaviour
{
    [Header("移动表现设置")]
    public float moveSpeed = 5f;

    private Unit unit;
    private Camera mainCamera;

    private bool isAutoPathing = false;

    private UnitExplorationMovement movement;

    private Queue<Node2D> autoPathQueue = new Queue<Node2D>();
    private Coroutine currentMovementRoutine;

    private List<Node2D> leaderPathHistory = new List<Node2D>(8);

    private bool _isCombatDirectorBusy = false;
    private bool _isGameLoading = false;

    private bool _shouldIgnoreInput => _isCombatDirectorBusy || _isGameLoading;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        mainCamera = Camera.main;
        movement = GetComponent<UnitExplorationMovement>();
    }

    private void OnEnable()
    {
        EventManager.OnConfirm_LowPriority += HandleGameplayClick;
        CombatEvent.OnActiveUnitSwitched += HandleActiveUnitSwitched;
        ExplorationEvent.OnFormationModeChanged += HandleFormationChanged;
        ExplorationEvent.OnExplorationHalted += HandleExplorationHalted;

        EventManager.OnSystemBusyStateChanged += HandleSystemBusyStateChanged;
        EventManager.OnGameLoadingStateChanged += HandleGameLoadingStateChanged;
    }

    private void OnDisable()
    {
        EventManager.OnConfirm_LowPriority -= HandleGameplayClick;
        CombatEvent.OnActiveUnitSwitched -= HandleActiveUnitSwitched;
        ExplorationEvent.OnFormationModeChanged -= HandleFormationChanged;
        ExplorationEvent.OnExplorationHalted -= HandleExplorationHalted;

        EventManager.OnSystemBusyStateChanged -= HandleSystemBusyStateChanged;
        EventManager.OnGameLoadingStateChanged -= HandleGameLoadingStateChanged;
    }

    public void HandleGameLoadingStateChanged(bool isLoading)
    {
        _isGameLoading = isLoading;
    }

    public void HandleSystemBusyStateChanged(bool isBusy)
    {
        _isCombatDirectorBusy = isBusy;
    }

    public void ClearPathHistory() => leaderPathHistory.Clear();

    public bool TryGetHistoryNodeAt(int followerGlobalID, out Node2D targetNode)
    {
        targetNode = null;
        ref PartyRosterState roster = ref GlobalStateRegistry.PartyRoster;
        int N = roster.ActivePartyGlobalIDs.Length;

        if (N <= 1) return false;

        int pivot = roster.ActivePartyGlobalIDs.IndexOf(roster.CurrentLeaderGlobalID);
        int i = roster.ActivePartyGlobalIDs.IndexOf(followerGlobalID);

        if (pivot == -1 || i == -1) return false;

        int rank = ((i - pivot + N) % N) - 1;

        if (rank >= 0 && rank < leaderPathHistory.Count)
        {
            targetNode = leaderPathHistory[rank];
            return true;
        }
        return false;
    }

    private void RecordHistoryNode(Node2D node)
    {
        leaderPathHistory.Insert(0, node);
        int maxLen = GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.Length;
        if (leaderPathHistory.Count > maxLen)
        {
            leaderPathHistory.RemoveAt(leaderPathHistory.Count - 1);
        }
    }

    private void Update()
    {
        if (TurnManager.Instance == null) return;
        bool isGlobalCombat = TurnManager.Instance.currentState == GameState.Combat;
        bool amIInCombat = TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID);
        if (isGlobalCombat && amIInCombat) return;

        if (PlayerInputManager.Instance.IsShiftHeld()) return;
        if (unit.controller != UnitController.Player) return;
        if (!GlobalStateRegistry.PartyRoster.IsLeader(unit.globalID)) return;

        Vector2 input = PlayerInputManager.Instance.GetDirectionalInput();
        bool hasInput = input.sqrMagnitude > 0.01f;

        if (hasInput && isAutoPathing)
        {
            isAutoPathing = false;
            autoPathQueue.Clear();
        }

        if (hasInput && !movement.IsMovingPhysically)
        {
            if (currentMovementRoutine != null) StopCoroutine(currentMovementRoutine);
            currentMovementRoutine = StartCoroutine(ContinuousWASDRoutine());
        }
    }

    private void HandleActiveUnitSwitched(ActiveUnitSwitchContext context)
    {
        if (context.CurrentUnit != this.unit)
        {
            ClearPathHistory();
            if (isAutoPathing || movement.IsMovingPhysically)
            {
                isAutoPathing = false;
                autoPathQueue.Clear();
                if (currentMovementRoutine != null) StopCoroutine(currentMovementRoutine);
                unit.Presentation.SetWalkingState(false);
                movement.StopMovement(currentMovementRoutine);
            }
        }
    }

    private void HandleExplorationHalted()
    {
        isAutoPathing = false;
        autoPathQueue.Clear();

        if (currentMovementRoutine != null)
        {
            StopCoroutine(currentMovementRoutine);
        }

        unit.Presentation.SetWalkingState(false);
        movement.StopMovement(currentMovementRoutine);

        Debug.Log($"<color=orange>[队长大脑]</color> 收到紧急制动指令！放弃所有寻路与移动意图！");
    }

    private void HandleFormationChanged(PartyFormationMode oldMode, PartyFormationMode newMode) => ClearPathHistory();

    private void HandleGameplayClick(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled) return;
        if (_shouldIgnoreInput) return;

        if (TurnManager.Instance == null) return;
        bool isGlobalCombat = TurnManager.Instance.currentState == GameState.Combat;
        bool amIInCombat = TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID);
        if (isGlobalCombat && amIInCombat) return;

        if (unit.controller != UnitController.Player || !GlobalStateRegistry.PartyRoster.IsLeader(unit.globalID)) return;

        Vector2 screenPos = PlayerInputManager.Instance.GetPointerPosition();
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(mainCamera.transform.position.z)));
        worldPos.z = 0f;

        Node2D targetNode = TurnManager.Instance.grid.NodeFromWorldPoint(worldPos);
        Node2D startNode = unit.GetCurrentLogicalNode();

        if (targetNode == null || !targetNode.isWalkable || targetNode == startNode) return;

        int occupantID = TurnManager.Instance.GetNodeOccupant(targetNode.gridX, targetNode.gridY);
        if (occupantID != -1 && occupantID != unit.battleID)
        {
            Unit occ = TurnManager.Instance.GetAvatarByBattleID(occupantID);
            if (occ == null || !GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.Contains(occ.globalID)) return;
        }

        args.Handled = true;
        List<Node2D> path = PathfindingUtility.FindPath(ref TurnManager.Instance.RealBattleState, startNode, targetNode, unit.battleID, 0f, 1000);

        if (path != null && path.Count > 1)
        {
            autoPathQueue.Clear();
            for (int i = 1; i < path.Count; i++) autoPathQueue.Enqueue(path[i]);
            isAutoPathing = true;
            if (!movement.IsMovingPhysically)
            {
                if (currentMovementRoutine != null) StopCoroutine(currentMovementRoutine);
                currentMovementRoutine = StartCoroutine(AutoPathingRoutine());
            }
        }
    }

    private IEnumerator ContinuousWASDRoutine()
    {
        if (_shouldIgnoreInput) yield break;
        unit.Presentation.SetWalkingState(true);
        while (true)
        {
            bool isGlobalCombat = TurnManager.Instance.currentState == GameState.Combat;
            bool amIInCombat = TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID);
            if (isGlobalCombat && amIInCombat) break;

            Vector2 input = PlayerInputManager.Instance.GetDirectionalInput();
            if (input.sqrMagnitude < 0.01f) break;

            int xDir = 0, yDir = 0;
            if (Mathf.Abs(input.x) > Mathf.Abs(input.y)) xDir = input.x > 0 ? 1 : -1;
            else yDir = input.y > 0 ? 1 : -1;

            Node2D currentNode = unit.GetCurrentLogicalNode();

            if (TurnManager.Instance.grid == null)
            {
                Debug.LogError($"<color=red>[队长大脑]</color> 无法获取网格数据！请确保在探索状态下操作，并且网格已正确初始化！");
                yield break;
            }

            Node2D targetNode = TurnManager.Instance.grid.GetNode(currentNode.gridX + xDir, currentNode.gridY + yDir);

            if (targetNode == null || !targetNode.isWalkable) break;

            int flatIndex = GridPositionProcessor.GetFlatIndex(in GridPositionProcessor.CachedSharedData, targetNode.gridX, targetNode.gridY);
            FixedList32Bytes<int> occupants = new FixedList32Bytes<int>();
            int count = TurnManager.Instance.RealBattleState.FindOccupyingUnit(flatIndex, in GridPositionProcessor.CachedSharedData, ref occupants);

            if (count == 1 && occupants.Length >= 1 && occupants[0] != unit.battleID)
            {
                if (TryHandleAllySwap(targetNode, occupants[0])) break;
                else break;
            }

            RecordHistoryNode(currentNode);

            GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, targetNode.gridX, targetNode.gridY);

            yield return movement.MoveTo(currentNode, targetNode);

            ExplorationEvent.TriggerExplorationNodeReached(unit.globalID, targetNode);
        }
        unit.Presentation.SetWalkingState(false);
    }

    private IEnumerator AutoPathingRoutine()
    {
        if (_shouldIgnoreInput) yield break;
        unit.Presentation.SetWalkingState(true);
        while (isAutoPathing && autoPathQueue.Count > 0)
        {
            bool isGlobalCombat = TurnManager.Instance.currentState == GameState.Combat;
            bool amIInCombat = TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID);
            if (isGlobalCombat && amIInCombat) break;

            Node2D currentNode = unit.GetCurrentLogicalNode();
            Node2D nextNode = autoPathQueue.Dequeue();

            int occupantID = TurnManager.Instance.GetNodeOccupant(nextNode.gridX, nextNode.gridY);
            if (occupantID != -1 && occupantID != unit.battleID)
            {
                isAutoPathing = false; autoPathQueue.Clear();
                TryHandleAllySwap(nextNode, occupantID);
                break;
            }

            RecordHistoryNode(currentNode);
            GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, nextNode.gridX, nextNode.gridY);

            yield return movement.MoveTo(currentNode, nextNode);

            ExplorationEvent.TriggerExplorationNodeReached(unit.globalID, nextNode);
        }
        isAutoPathing = false;
        unit.Presentation.SetWalkingState(false);
    }

    private bool TryHandleAllySwap(Node2D allyNode, int occupantBattleID)
    {
        if (_shouldIgnoreInput) return false;
        Unit allyUnit = TurnManager.Instance.GetAvatarByBattleID(occupantBattleID);
        if (allyUnit == null || !GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs.Contains(allyUnit.globalID)) return false;

        Node2D myNode = unit.GetCurrentLogicalNode();
        GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, unit.battleID, allyNode.gridX, allyNode.gridY);
        GridPositionProcessor.UpdateLogicalPosition(ref TurnManager.Instance.RealBattleState, allyUnit.battleID, myNode.gridX, myNode.gridY);

        ClearPathHistory();

        ExplorationEvent.TriggerExplorationNodeReached(unit.globalID, allyNode);
        ExplorationEvent.TriggerExplorationNodeReached(allyUnit.globalID, myNode);

        movement.MoveTo(myNode, allyNode);
        var follower = allyUnit.GetComponent<PartyFollowerController>();
        if (follower != null) follower.ForceVisualMoveTo(allyNode, myNode);

        return true;
    }
}