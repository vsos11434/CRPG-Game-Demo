using System.Collections.Generic;
using Unity.Collections;

public struct UnitFactTree
{
    public NativeHashMap<int, TalentNode> Talents;

    public int TotalSpentPoints;

    public void Initialize(List<TalentNode> nodesData)
    {
        Talents.Clear();
        foreach (var node in nodesData)
        {
            Talents.Add(node.Id, node);
        }
    }

    public bool CanUpgrade(int talentId)
    {
        if (!Talents.TryGetValue(talentId, out TalentNode node)) return false; if (node.IsMaxed) return false;
        foreach (var preReqId in node.Prerequisites)
        {
            if (!Talents.TryGetValue(preReqId, out TalentNode preReqNode)) return false;
            if (!preReqNode.IsUnlocked) return false;
        }

        return true;
    }

    public bool TryUpgradeTalent(int talentId)
    {
        if (CanUpgrade(talentId))
        {
            if (Talents.TryGetValue(talentId, out TalentNode node))
            {
                node.CurrentLevel++;
            }

            TotalSpentPoints++;

            return true;
        }
        return false;
    }
}

public struct TalentNode
{
    public int Id;

    public int CurrentLevel; public int MaxLevel;
    public FixedList32Bytes<int> Prerequisites;

    public bool IsMaxed => CurrentLevel >= MaxLevel;
    public bool IsUnlocked => CurrentLevel > 0;
}