public class WaitingForSelectionUnitActionState : BaseUnitActionState
{
    public WaitingForSelectionUnitActionState(IActionContext context, BaseAction pendingAction = null) : base(context)
    {
        this.PendingItemAction = pendingAction;
    }

    public override void Enter()
    {
        base.Enter();

        if (PendingItemAction != null)
        {
            EventManager.TriggerAllUICloseRequested();
        }
    }

    public BaseAction PendingItemAction { get; private set; }

    public override void HandleCancel(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled) return;

        if (PlayerInputManager.Instance.IsPointerOverUI) return;

        context.SetSelectedAction(null);

        args.Handled = true;
    }

    public override bool IsWaitingForToggleOff(BaseAction action, ActionPayload payload)
    {
        return this.PendingItemAction == action && payload.ItemUUID == 0;
    }

    public override void Exit()
    {
        base.Exit();
    }
}