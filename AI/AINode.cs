using System;
using Unity.Collections;

public struct AINode : IComparable<AINode>
{
    public BattleState state;
    public float score;

    public FixedList512Bytes<ActionPayload> actionHistory;
    public bool isTerminal;

    public int CompareTo(AINode other)
    {
        return other.score.CompareTo(this.score);
    }
}