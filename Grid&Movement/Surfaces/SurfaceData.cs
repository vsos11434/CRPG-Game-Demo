using Unity.Burst;

public struct SurfaceData
{
    public int movementPenalty;
    public bool isDippable;
    public UnitFactID dipUnitFactID;

    public FunctionPointer<SurfaceReactionDelegate> onUnitEnterFunc;
    public FunctionPointer<SurfaceReactionDelegate> onUnitLeaveFunc;
    public FunctionPointer<SurfaceReactionDelegate> onTurnStartFunc;

    public SurfaceData(int movePenalty, bool dippable, UnitFactID dipFactID,
        FunctionPointer<SurfaceReactionDelegate> onEnter = default,
        FunctionPointer<SurfaceReactionDelegate> onLeave = default,
        FunctionPointer<SurfaceReactionDelegate> onTurnStart = default)
    {
        this.movementPenalty = movePenalty;
        this.isDippable = dippable;
        this.dipUnitFactID = dipFactID;
        this.onUnitEnterFunc = onEnter;
        this.onUnitLeaveFunc = onLeave;
        this.onTurnStartFunc = onTurnStart;
    }
}

public unsafe delegate void SurfaceReactionDelegate(
    ref BattleState battleState,
    ReactionPayloadType payloadType,
    void* payloadPtr,
    in GlobalData globalData
);

public struct SurfaceInstance
{
    public SurfaceType type;
    public byte remainingDuration;

    public int sourceUnitID;

    public bool isNatural => sourceUnitID <= 0;

    public SurfaceInstance(SurfaceType type, int duration, int sourceUnitID = 0)
    {
        this.type = type;
        this.remainingDuration = (byte)duration;
        this.sourceUnitID = sourceUnitID;
    }
}