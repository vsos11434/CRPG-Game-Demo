using System.Collections.Generic;
using UnityEngine;

public class ActionVisualSystem : MonoBehaviour
{
    private bool _isGameLoading = false;
    private bool _isCombatDirectorBusy = false;
    private bool _shouldStopRender => _isGameLoading || _isCombatDirectorBusy;
    private Node2D currentHoveredNode;

    private void OnEnable()
    {
        EventManager.OnSystemBusyStateChanged += HandleSystemBusyStateChanged;
        EventManager.OnGameLoadingStateChanged += HandleGameLoadingStateChanged;
    }

    private void OnDisable()
    {
        EventManager.OnSystemBusyStateChanged -= HandleSystemBusyStateChanged;
        EventManager.OnGameLoadingStateChanged -= HandleGameLoadingStateChanged;
    }

    public void HandleSystemBusyStateChanged(bool isBusy)
    {
        Debug.Log($"<color=cyan>[ActionVisualSystem]</color> 导演忙碌状态变更：{isBusy}");
        _isCombatDirectorBusy = isBusy;
    }

    public void HandleGameLoadingStateChanged(bool isLoading)
    {
        Debug.Log($"<color=cyan>[ActionVisualSystem]</color> 游戏加载状态变更：{isLoading}");
        _isGameLoading = isLoading;
    }

    private void Update()
    {
        if (_shouldStopRender) return;

        if (TurnManager.Instance.currentUnit == null || !(TurnManager.Instance.currentUnit.GetStateRef().controller == UnitController.Player)) return;

        GridSystemVisual.Instance.HideAll();

        UpdateHoverVisual();
        UpdateActionVisuals();
    }

    private void UpdateHoverVisual()
    {
        var currentState = UnitActionSystem.Instance.CurrentState;
        currentHoveredNode = null;
        if (currentState != null && currentState.ShowHoverGrid)
        {
            Vector2 mouseScreenPos = PlayerInputManager.Instance.GetPointerPosition();
            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);
            mouseWorldPos.z = 0;

            if (TurnManager.Instance.grid == null)
            {
                Debug.LogError("ActionVisualSystem: Grid reference is null. Cannot compute hover visuals.");
                return;
            }
            Node2D targetNode = TurnManager.Instance.grid.NodeFromWorldPoint(mouseWorldPos);
            if (targetNode != null)
            {
                currentHoveredNode = targetNode; GridSystemVisual.Instance.AddVisualRequest(new List<Node2D> { targetNode }, GridVisualType.Hover);
            }
        }
    }

#if UNITY_EDITOR

    private void OnDrawGizmos()
    {
        if (currentHoveredNode != null)
        {
            GUIStyle style = new GUIStyle();
            style.normal.textColor = Color.white;
            style.fontSize = 15;
            style.fontStyle = FontStyle.Bold;

            string label = $"({currentHoveredNode.gridX}, {currentHoveredNode.gridY})";

            UnityEditor.Handles.Label(currentHoveredNode.worldPosition + new Vector3(0, 0.5f, 0), label, style);
        }
    }

    private void OnGUI()
    {
        if (currentHoveredNode != null)
        {
            GUIStyle style = new GUIStyle();
            style.fontSize = 50;
            style.normal.textColor = Color.red;
            GUI.Label(new Rect(50, 50, 400, 100), $"当前格子: {currentHoveredNode.gridX}, {currentHoveredNode.gridY}", style);
        }
    }

#endif

    private void UpdateActionVisuals()
    {
        BaseAction selectedAction = UnitActionSystem.Instance.selectedAction;
        if (selectedAction == null) return;

        ActionPayload currentPayload = UnitActionSystem.Instance.currentPayload;

        var validNodes = selectedAction.GetValidActionNodes(ref TurnManager.Instance.RealBattleState, currentPayload);
        GridVisualType colorType = ActionPresentationRegistry.Instance.GetData(selectedAction.actionID).gridColor;

        GridSystemVisual.Instance.AddVisualRequest(validNodes, colorType);
    }
}