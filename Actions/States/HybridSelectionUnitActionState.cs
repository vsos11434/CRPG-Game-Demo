using Unity.Mathematics;
using UnityEngine;

public class HybridSelectionUnitActionState : BaseUnitActionState
{
    public override bool ShowHoverGrid => true;
    public BaseAction PendingAction { get; private set; }

    private Node2D _lastHoveredNode;

    public HybridSelectionUnitActionState(IActionContext context, BaseAction pendingAction) : base(context)
    {
        this.PendingAction = pendingAction;
    }

    public override void Enter()
    {
        base.Enter();
        _lastHoveredNode = null;

        if (PendingAction != null)
        {
            EventManager.TriggerItemSelectionStarted(PendingAction, PendingAction.GeneratePossiblePayloads());
        }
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
    context.CurrentPayload.ItemUUID, PendingAction.actionID
);

                EventManager.TriggerActionHoverChanged(PendingAction, hoverPayload);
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

        context.SetSelectedAction(null);
        args.Handled = true;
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
    PendingAction.actionID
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
            Debug.Log("【Hybrid状态拦截】无效的目标格子！");
        }

        args.Handled = true;
    }

    public override bool IsWaitingForToggleOff(BaseAction action, ActionPayload payload)
    {
        return this.PendingAction == action && payload.ItemUUID == 0;
    }

    public override void Exit()
    {
        base.Exit();
        EventManager.TriggerItemSelectionEnded();

        EventManager.TriggerActionProbabilityCleared();
    }
}