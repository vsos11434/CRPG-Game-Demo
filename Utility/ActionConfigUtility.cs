using Unity.Burst;

public static class ActionConfigUtility
{
    [BurstCompile]
    public static void ActionItemConfig(ActionID actionID, out bool RequiresItem, out bool HasOptionalItem)
    {
        RequiresItem = false;
        HasOptionalItem = false;

        if (!BitMath.IsSingleBit((uint)actionID)) { return; }

        switch (actionID)
        {
            case ActionID.Consume:
                RequiresItem = true; break;
            case ActionID.Throw:
                RequiresItem = true; break;
            case ActionID.SpellCast:
                RequiresItem = true; break;
            case ActionID.Help:
                HasOptionalItem = true; break;
            case ActionID.Dip:
                HasOptionalItem = true; break;
            case ActionID.MainHandAttack:
                HasOptionalItem = true;
                break;
        }
    }
}