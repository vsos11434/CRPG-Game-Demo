public abstract class SurfaceBehavior
{
    public abstract SurfaceType Type { get; }

    public virtual int MovementPenalty => 0;

    public virtual void OnUnitEnter(ref BattleState battleState, IReactionPayload payload)
    { }

    public virtual void OnUnitLeave(ref BattleState battleState, IReactionPayload payload)
    { }

    public virtual void OnUnitNormalTurnStart(ref BattleState battleState, IReactionPayload payload)
    { }

    public virtual bool IsDippable => false;

    public virtual int GetDipUnitFact()
    {
        return 0;
    }
}