public class PostMoveUnitActionState : BaseUnitActionState
{
    public override bool ShowHoverGrid => true;

    public PostMoveUnitActionState(IActionContext context) : base(context)
    {
    }

    public override void HandleUpdate()
    {
    }

    public override void HandleCancel(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || PlayerInputManager.Instance.IsPointerOverUI) return;

        context.History.TryUndoLastMove(context.SelectedUnit);

        if (!context.History.HasHistory)
        {
            context.TransitionToState(new IdleUnitActionState(context));
        }

        args.Handled = true;
    }

    public override void HandleConfirm(EventManager.InputIntentEventArgs args)
    {
        TryExecuteImplicitMove(args);
    }
}