using Unity.Mathematics;
using UnityEngine;

public abstract class BaseUnitActionState : IActionSystemState
{
    protected IActionContext context;

    public virtual bool ShowHoverGrid => false;

    public BaseUnitActionState(IActionContext context)
    {
        this.context = context;
    }

    public virtual void Enter()
    {
    }

    public virtual void Exit()
    {
    }

    public virtual void HandleUpdate()
    {
    }

    public virtual void HandleConfirm(EventManager.InputIntentEventArgs args)
    {
    }

    public virtual void HandleCancel(EventManager.InputIntentEventArgs args)
    {
    }

    public virtual void HandleActionIntent(BaseAction action, ActionPayload payload)
    {
        Debug.LogWarning($"[{this.GetType().Name}] 当前状态不允许接收新的 Action Intent。");
    }

    public virtual bool CanAcceptActionIntent()
    {
        return true;
    }

    public virtual bool IsWaitingForToggleOff(BaseAction action, ActionPayload payload)
    {
        return false;
    }

    protected bool TryExecuteImplicitMove(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || PlayerInputManager.Instance.IsPointerOverUI) return false;

        Unit unit = context.SelectedUnit;
        if (unit == null) return false;

        if (TurnManager.Instance.currentState != GameState.Combat) return false;
        if (!TurnManager.Instance.RealBattleState.IsInCombat(unit.battleID)) return false;

        BaseAction moveAction = unit.GetAction(ActionID.Move);
        if (moveAction == null) return false;

        Node2D targetNode = context.GetHoveredNode();
        if (targetNode == null) return false;

        UnitState unitState = TurnManager.Instance.RealBattleState.GetUnitState(unit.battleID);
        ActionPayload implicitPayload = new ActionPayload(
            unit.battleID,
            new int2(targetNode.gridX, targetNode.gridY),
            new int2(unitState.gridX, unitState.gridY),
            0,
            ActionID.Move
        );

        if (moveAction.IsValidActionNode(ref context.battleState, targetNode, implicitPayload))
        {
            if (!moveAction.IsUndoable) context.History.ClearHistory();

            EventManager.TriggerItemSelectionEnded();
            context.TransitionToState(new BusyUnitActionState(context));

            moveAction.ExecuteAction(ref context.battleState, implicitPayload, () =>
            {
                CombatEvent.TriggerUnitStateChanged(context.SelectedUnit);
                context.SetSelectedAction(null);
            });

            args.Handled = true; return true;
        }

        return false;
    }
}