using UnityEngine;

public struct PartyPortraitUIData
{
    public int globalID;
    public float hpRatio; public bool isLeader; public bool isDead;
    public Sprite portraitSprite => UnitRegistry.GetAvatar(globalID)?.Presentation.turnOrderPortrait;

    public PartyPortraitUIData(int globalID, float hpRatio, bool isLeader, bool isDead)
    {
        this.globalID = globalID;
        this.hpRatio = hpRatio;
        this.isLeader = isLeader;
        this.isDead = isDead;
    }
}