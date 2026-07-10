public class BusyUnitActionState : BaseUnitActionState
{
    public BusyUnitActionState(IActionContext context) : base(context)
    {
    }

    public override bool CanAcceptActionIntent()
    {
        return false;
    }
}