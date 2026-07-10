public static class UnitProgressionUtility
{
    public static int ProcessLevelUp(ref CharacterRuntimeData charData, int partyExp, LevelCurveDefinition curve)
    {
        if (curve == null) return 0;

        int levelsGained = 0;

        int maxSupportedLevel = curve.TalentPointsPerLevel.Length;

        while (charData.Level < maxSupportedLevel && curve.CanLevelUp(charData.Level, partyExp))
        {
            int nextLevel = charData.Level + 1;

            charData.UnspentTalentPoints += curve.TalentPointsPerLevel[nextLevel];
            charData.UnspentAttributePoints += curve.AttributePointsPerLevel[nextLevel];
            charData.Level = nextLevel;

            levelsGained++;
        }

        return levelsGained;
    }
}