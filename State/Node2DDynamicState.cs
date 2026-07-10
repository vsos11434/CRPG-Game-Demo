public struct Node2DDynamicState
{
    public int occupyingUnitID; public SurfaceInstance surfaceInstance; public SurfaceType currentSurface => surfaceInstance.type; public int surfaceDuration => surfaceInstance.remainingDuration;

    public Node2DDynamicState(int occupyingUnitID, SurfaceInstance surfaceInstance)
    {
        this.occupyingUnitID = occupyingUnitID;
        this.surfaceInstance = surfaceInstance;
    }

    public Node2DDynamicState(int occupyingUnitID, SurfaceType surfaceType, int surfaceDuration, int sourceUnitID = 0)
    {
        this.occupyingUnitID = occupyingUnitID;
        this.surfaceInstance = new SurfaceInstance(surfaceType, surfaceDuration, sourceUnitID);
    }
}