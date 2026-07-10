using UnityEngine;

public class CharacterStats : MonoBehaviour
{
    private Unit unit;
    private UnitState State => UnitRegistry.GetState(unit.globalID);

    [Header("基本信息")]
    public string characterName = "Hero";

    public int level = 1;

    [Header("核心属性")]
    public int baseStrength = 10;

    public int baseDexterity = 16;
    public int baseConstitution = 10;
    public int baseSpirit = 10;
    public int baseCharisma = 10;
    public int baseArmorClass = 10;
    public int StrMod => Mathf.FloorToInt((Strength - 10) / 2f);
    public int DexMod => Mathf.FloorToInt((Dexterity - 10) / 2f);
    public int ConMod => Mathf.FloorToInt((Constitution - 10) / 2f);
    public int SpiMod => Mathf.FloorToInt((Spirit - 10) / 2f);
    public int ChaMod => Mathf.FloorToInt((Charisma - 10) / 2f);

    [Header("战斗状态")]
    public int MaxHP
    {
        get
        {
            int baseHP = 8; int conBonus = ConMod; int finalHP = baseHP + conBonus + ((level - 1) * (5 + conBonus)); return Mathf.Max(1, finalHP);
        }
    }

    public int currentHP
    {
        get => State.currentHP;
    }

    public int baseMovePoints = 6;

    private void Awake()
    {
        unit = GetComponent<Unit>();
    }

    private void Start()
    {
    }

    public int GetMovePoints()
    {
        int finalMove = baseMovePoints;

        return Mathf.Max(0, finalMove);
    }

    public int CalculateThrowRange(int weightClass)
    {
        int baseRange = 3;

        int attrBonus = StrMod;

        int weightCorrection = 0;
        switch (weightClass)
        {
            case 1: weightCorrection = 2; break;
            case 2: weightCorrection = 0; break;
            case 3: weightCorrection = -2; break;
            case 4: weightCorrection = -4; break;
            default: weightCorrection = 0; break;
        }

        int finalRange = baseRange + attrBonus + weightCorrection;

        return Mathf.Max(1, finalRange);
    }

    public int CalculateMaxJumpRange()
    {
        int maxRange = 3 + StrMod;

        return Mathf.Max(1, maxRange);
    }

    public int Strength => CombatCalculator.CalculateTotalStat(unit, StatType.Strength, baseStrength);
    public int Dexterity => CombatCalculator.CalculateTotalStat(unit, StatType.Dexterity, baseDexterity);
    public int Constitution => CombatCalculator.CalculateTotalStat(unit, StatType.Constitution, baseConstitution);
    public int Spirit => CombatCalculator.CalculateTotalStat(unit, StatType.Spirit, baseSpirit);
    public int Charisma => CombatCalculator.CalculateTotalStat(unit, StatType.Charisma, baseCharisma);

    public int ArmorClass => CombatCalculator.CalculateArmorClass(unit);
}