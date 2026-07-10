public enum AttackResultType
{
    Hit, Glance, Dodge
}

public struct DamageResult
{
    public AttackResultType resultType;
    public int finalDamage;
    public bool isCounterAttack;
}