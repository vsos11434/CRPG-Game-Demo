public class IdleUnitActionState : BaseUnitActionState
{
    public override bool ShowHoverGrid => true;

    public IdleUnitActionState(IActionContext context) : base(context)
    {
    }

    public override void HandleUpdate()
    {
    }

    public override void HandleConfirm(EventManager.InputIntentEventArgs args)
    {
        TryExecuteImplicitMove(args);
    }
}