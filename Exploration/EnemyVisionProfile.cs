using UnityEngine;

public enum VisionShapeType
{
    Arc, Circle, Line
}

[RequireComponent(typeof(Unit))]
public class EnemyVisionProfile : MonoBehaviour
{
    public VisionShapeType shapeType = VisionShapeType.Arc;
    public FaceDirection currentFaceDirection = FaceDirection.Down;
    public int visionRange = 6;

    private Unit unit;

    private void Awake()
    {
        unit = GetComponent<Unit>();
    }

    public void UpdateFaceDirectionFromVector(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.01f) return;

        FaceDirection newDirection;

        if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
        {
            newDirection = dir.x > 0 ? FaceDirection.Right : FaceDirection.Left;
        }
        else
        {
            newDirection = dir.y > 0 ? FaceDirection.Up : FaceDirection.Down;
        }

        if (currentFaceDirection != newDirection)
        {
            currentFaceDirection = newDirection;
            NotifyVisionChanged();
        }
    }

    private void Start()
    {
        NotifyVisionChanged();
    }

    public void NotifyVisionChanged()
    {
        if (TurnManager.Instance.currentState == GameState.Exploration)
        {
            ExplorationEvent.TriggerEnemyVisionDirty(unit.globalID);
        }
    }
}