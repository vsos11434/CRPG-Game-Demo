using System;
using Unity.Collections;

[Serializable]
public struct PartyState
{
    public int totalExperience;
    public int sharedGold;
}

public enum PartyFormationMode : byte
{
    Grouped, Split, Regrouping
}

[Serializable]
public struct PartyRosterState
{
    public FixedList32Bytes<int> ActivePartyGlobalIDs;

    public int CurrentLeaderGlobalID;

    public PartyFormationMode CurrentFormation;

    public PartyState PartyState;

    public void AddMember(int globalID)
    {
        if (!ActivePartyGlobalIDs.Contains(globalID) && ActivePartyGlobalIDs.Length < ActivePartyGlobalIDs.Capacity)
        {
            ActivePartyGlobalIDs.Add(globalID);
        }
    }

    public void RemoveMember(int globalID)
    {
        int index = ActivePartyGlobalIDs.IndexOf(globalID);
        if (index != -1)
        {
            ActivePartyGlobalIDs.RemoveAt(index);
        }
    }

    public bool IsLeader(int globalID)
    {
        return CurrentLeaderGlobalID == globalID;
    }

    public int GetFollowerRank(int followerGlobalID)
    {
        int N = ActivePartyGlobalIDs.Length;
        if (N <= 1) return -1;

        int pivot = ActivePartyGlobalIDs.IndexOf(CurrentLeaderGlobalID);
        int i = ActivePartyGlobalIDs.IndexOf(followerGlobalID);

        if (pivot == -1 || i == -1) return -1;

        return ((i - pivot + N) % N) - 1;
    }
}

[Serializable]
public struct ExplorationTargetRegistryState
{
    public FixedList32Bytes<int> TargetGlobalIDs;

    public void AddTarget(int globalID)
    {
        if (!TargetGlobalIDs.Contains(globalID) && TargetGlobalIDs.Length < TargetGlobalIDs.Capacity)
        {
            TargetGlobalIDs.Add(globalID);
        }
    }

    public void RemoveTarget(int globalID)
    {
        int index = TargetGlobalIDs.IndexOf(globalID);
        if (index != -1)
        {
            TargetGlobalIDs.RemoveAt(index);
        }
    }

    public void ClearAll()
    {
        TargetGlobalIDs.Clear();
    }

    public bool IsTarget(int globalID)
    {
        return TargetGlobalIDs.Contains(globalID);
    }
}