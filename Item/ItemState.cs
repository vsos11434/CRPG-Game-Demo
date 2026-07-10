using Unity.Burst;
using Unity.Collections;

public struct EquipComponent
{
    public WeaponType WeaponType;
    public DamageSourceFlags SupportedAttackSources;
    public int AttackMinRange;
    public int AttackMaxRange;
    public FixedList32Bytes<DiceRecipe> EquipDice;
    public EquipmentSlot EquipmentSlotFlag;

    public int BaseArmorClass;

    public EquipComponent(WeaponType weaponType, DamageSourceFlags supportedAttackSources, int attackMinRange, int attackMaxRange, FixedList32Bytes<DiceRecipe> equipDice, EquipmentSlot equipmentSlotFlag, int baseArmorClass)
    {
        WeaponType = weaponType;
        SupportedAttackSources = supportedAttackSources;
        AttackMinRange = attackMinRange;
        AttackMaxRange = attackMaxRange;
        EquipDice = equipDice;
        EquipmentSlotFlag = equipmentSlotFlag;
        BaseArmorClass = baseArmorClass;
    }

    public bool IsRanged => (SupportedAttackSources & DamageSourceFlags.RangedWeapon) != 0;
    public bool IsMelee => (SupportedAttackSources & DamageSourceFlags.Melee) != 0;
}

public struct ThrowComponent
{
    public int ThrowMinRange;
    public int ThrowAoeRadius;
    public RangePattern ThrowAoePattern;
    public FixedList32Bytes<DiceRecipe> ThrowDice;
}

public struct ConsumeComponent
{
    public EffectType ConsumeEffectType;
    public FixedList32Bytes<DiceRecipe> ConsumeDice;
}

public struct CoatComponent
{
    public int DurationTurns;
    public UnitFactID UnitFactID;
}

public struct CoreComponent
{
    public float weight;
    public int value;
    public int maxStack;

    public int WeightClass
    {
        get
        {
            if (weight < 3f) return 1; if (weight < 8f) return 2; if (weight < 20f) return 3; return 4;
        }
    }

    public CoreComponent(float weight, int value, int maxStack)
    {
        this.weight = weight;
        this.value = value;
        this.maxStack = maxStack;
    }
}

public struct ArrowComponent
{
    public SpecialArrowType ArrowType;

    public FunctionPointer<ArrowHitEffectDelegate> OnHitEffect;

    public ArrowComponent(SpecialArrowType arrowType, FunctionPointer<ArrowHitEffectDelegate> onHitEffect)
    {
        ArrowType = arrowType;
        OnHitEffect = onHitEffect;
    }
}

public delegate void ArrowHitEffectDelegate(
    ref BattleState battleState,
    in ActionPayload actionPayload,
    in GlobalData globalData,
    ref DamageIntent damageIntent,
    ref FixedList32Bytes<float> chances);