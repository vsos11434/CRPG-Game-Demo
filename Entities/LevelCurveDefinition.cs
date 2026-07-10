using UnityEngine;

[CreateAssetMenu(fileName = "NewLevelCurve", menuName = "Progression/Level Curve")]
public class LevelCurveDefinition : ScriptableObject
{
    public int[] ExpRequirements;

    public int[] TalentPointsPerLevel;
    public int[] AttributePointsPerLevel;

    public bool CanLevelUp(int currentLevel, int currentExp)
    {
        int nextLevel = currentLevel + 1;
        if (nextLevel >= ExpRequirements.Length) return false; return currentExp >= ExpRequirements[nextLevel];
    }
}