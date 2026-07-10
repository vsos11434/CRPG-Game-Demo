public enum ReactionPhase : uint
{
    None = 0,

    OnRoundPreStart = 1,
    OnRoundPostStart = 2,
    OnRoundPreEnd = 3,
    OnRoundPostEnd = 4,
    OnNormalTurnPreStart = 5,
    OnNormalTurnPostStart = 6,
    OnNormalTurnPreEnd = 7,
    OnNormalTurnPostEnd = 8,
    OnDelayedTurnPreStart = 9,
    OnDelayedTurnPostStart = 10,
    OnDelayedTurnPreEnd = 11,
    OnDelayedTurnPostEnd = 12,

    OnDamageIntentCreated = 13,
    OnDamagePreApply = 14,
    OnDamagePostApply = 15,

    OnUnitAboutToDie = 16,
    OnUnitDied = 17,
    OnUnitAboutToResurrect = 18,
    OnUnitResurrected = 19,

    OnRollIntentCreated = 20,
    OnRollResultPreApply = 21,
    OnRollResultPostApply = 22,

    OnBeforeMove = 23,
    OnMoveCompleted = 24,

    OnUnitFactPreApply = 25,
}

public enum ReactionPayloadType : byte
{
    None = 0,
    DamageIntent = 1,
    RollIntent = 2,
    AttackRollPayload = 3,
    SavingThrowPayload = 4,
    MoveIntent = 5,
    TurnIntent = 6,
    HealIntent = 7,
    UnitFactApplyIntent = 8,
    ContestedRollPayload = 9,
    PushIntent,
}