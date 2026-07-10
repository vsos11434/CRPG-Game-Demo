public enum UnitController
{
    Player,
    AllyAI,
    NeutralAI,
    EnemyAI
}

public enum UnitFaction
{
    PlayerParty, Ally, Neutral, Enemy
}

public static class UnitFactionUtility
{
    public static bool AreHostile(in UnitState unitA, in UnitState unitB)
    {
        if (unitA.IsEmpty || unitB.IsEmpty)
            return false;

        if (unitA.faction == UnitFaction.Neutral || unitB.faction == UnitFaction.Neutral)
            return false;

        bool isA_FriendlyTeam = unitA.faction == UnitFaction.PlayerParty || unitA.faction == UnitFaction.Ally;
        bool isB_FriendlyTeam = unitB.faction == UnitFaction.PlayerParty || unitB.faction == UnitFaction.Ally;

        return isA_FriendlyTeam != isB_FriendlyTeam;
    }

    public static bool AreAllies(in UnitState unitA, in UnitState unitB)
    {
        if (unitA.IsEmpty || unitB.IsEmpty)
            return false;

        if (unitA.faction == UnitFaction.Neutral || unitB.faction == UnitFaction.Neutral)
            return false;

        bool isA_FriendlyTeam = unitA.faction == UnitFaction.PlayerParty || unitA.faction == UnitFaction.Ally;
        bool isB_FriendlyTeam = unitB.faction == UnitFaction.PlayerParty || unitB.faction == UnitFaction.Ally;

        return isA_FriendlyTeam == isB_FriendlyTeam;
    }
}