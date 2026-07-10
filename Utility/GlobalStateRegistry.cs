using SaveSystem;
using UnityEngine;

public static class GlobalStateRegistry
{
    public static PartyRosterState PartyRoster;

    public static ExplorationTargetRegistryState ExplorationTargets;

    public static void AddExperience(int amount)
    {
        PartyRoster.PartyState.totalExperience += amount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStateOnPlay()
    {
        PartyRoster = new PartyRosterState();

        PartyRoster.CurrentLeaderGlobalID = -1;

        PartyRoster.CurrentFormation = PartyFormationMode.Grouped;

        ExplorationTargets = new ExplorationTargetRegistryState();
    }

    public static PartyRosterState RestoreRoster(SavedPartyRosterState saved)
    {
        if (saved == null) return default;

        PartyRosterState roster = new PartyRosterState();

        roster.CurrentLeaderGlobalID = saved.CurrentLeaderGlobalID;
        roster.CurrentFormation = saved.CurrentFormation;
        roster.PartyState = saved.PartyState;

        if (saved.ActivePartyGlobalIDs != null)
        {
            foreach (int id in saved.ActivePartyGlobalIDs)
            {
                roster.AddMember(id);
            }
        }

        return roster;
    }
}