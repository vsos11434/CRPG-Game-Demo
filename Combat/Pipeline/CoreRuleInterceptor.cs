public class CoreRuleInterceptor : IDamageInterceptor
{
    public void OnDamageIntercept(DamageContext context)
    {
        if (context.Intent.IsGlance)
        {
            context.AddMathModifier(
                DamagePhase.Multiplier,
                100, OperationType.Multiply,
                DamageType.All, 0.5f
            );
        }
    }
}