using Unity.Mathematics;
using UnityEngine;

public class ActionSelectedUnitActionState : BaseUnitActionState
{
    public override bool ShowHoverGrid => true;

    private Node2D _lastHoveredNode;

    public ActionSelectedUnitActionState(UnitActionSystem context) : base(context)
    {
    }

    public override void Enter()
    {
        base.Enter();
        _lastHoveredNode = null;
    }

    public override void HandleUpdate()
    {
        Node2D currentHoveredNode = context.GetHoveredNode();

        if (currentHoveredNode != _lastHoveredNode)
        {
            _lastHoveredNode = currentHoveredNode;

            if (currentHoveredNode != null)
            {
                UnitState unitState = TurnManager.Instance.RealBattleState.GetUnitState(context.CurrentPayload.SourceUnitID);

                ActionPayload hoverPayload = new ActionPayload(
    context.CurrentPayload.SourceUnitID,
    new int2(currentHoveredNode.gridX, currentHoveredNode.gridY),
    new int2(unitState.gridX, unitState.gridY),
    context.CurrentPayload.ItemUUID,
    context.SelectedAction.actionID);

                Debug.Log($"<color=#00FFFF>[探针1: 状态机]</color> 鼠标悬停格子变化，坐标: ({currentHoveredNode.gridX}, {currentHoveredNode.gridY})，即将发射事件！");

                EventManager.TriggerActionHoverChanged(context.SelectedAction, hoverPayload);
            }
            else
            {
                EventManager.TriggerActionProbabilityCleared();
            }
        }
    }

    public override void HandleCancel(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || PlayerInputManager.Instance.IsPointerOverUI) return;

        context.SetSelectedAction(null); args.Handled = true;
    }

    public override void HandleConfirm(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || PlayerInputManager.Instance.IsPointerOverUI) return;

        Node2D targetNode = context.GetHoveredNode();
        if (targetNode == null) return;
        UnitState unitState = TurnManager.Instance.RealBattleState.GetUnitState(context.CurrentPayload.SourceUnitID);

        context.CurrentPayload = new ActionPayload(
    context.CurrentPayload.SourceUnitID,
    new int2(targetNode.gridX, targetNode.gridY),
    new int2(unitState.gridX, unitState.gridY),
    context.CurrentPayload.ItemUUID,
    context.SelectedAction.actionID
);

        if (context.SelectedAction.IsValidActionNode(ref context.battleState, targetNode, context.CurrentPayload))
        {
            if (!context.SelectedAction.IsUndoable) context.History.ClearHistory();

            EventManager.TriggerItemSelectionEnded();

            context.TransitionToState(new BusyUnitActionState(context));

            context.SelectedAction.ExecuteAction(ref context.battleState, context.CurrentPayload, () =>
{
    CombatEvent.TriggerUnitStateChanged(context.SelectedUnit);

    context.SetSelectedAction(null);
});
        }
        else
        {
            Debug.Log("无效的目标格子！");
        }

        args.Handled = true;
    }

    public override void Exit()
    {
        base.Exit();
        EventManager.TriggerActionProbabilityCleared();
    }
}