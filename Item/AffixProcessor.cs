using Unity.Collections;
using static Constants.EquipmentConfig;

public static class AffixProcessor
{
    public static void RebuildEquipmentState(ref BattleState state, int battleID, in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        if (!state.IsValidBattleID(battleID)) return;

        PurgeEquipmentFacts(ref state, battleID, in unitFactMap);

        PurgeVirtualAddresses(ref state, battleID);

        InjectEquipmentAffixes(ref state, battleID, in itemDB);
    }

    private static void PurgeEquipmentFacts(ref BattleState state, int battleID, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        ref UnitState unit = ref state.GetUnitState(battleID);

        for (int i = unit.activeConditions.Length - 1; i >= 0; i--)
        {
            UnitFactInstance cond = unit.activeConditions[i];
            if (!cond.IsEmpty)
            {
                if (unitFactMap.TryGetValue(cond.unitFactID, out UnitFactData unitFactData))
                {
                    if ((unitFactData.defaultTickTiming & UnitFactTickTiming.EquipmentProvided) != 0)
                    {
                        UnitFactProcessor.RemoveCondition(ref state, battleID, cond.unitFactID);
                    }
                }
            }
        }
    }

    private static void PurgeVirtualAddresses(ref BattleState state, int battleID)
    {
        ClearVirtualFromList(ref state.damageInterceptRegistry, battleID);
        ClearVirtualFromList(ref state.rollInterceptRegistry, battleID);
        ClearVirtualFromList(ref state.healInterceptRegistry, battleID);

        ClearVirtualFromList(ref state.MaxHPQueryRegistry, battleID);
        ClearVirtualFromList(ref state.MaxMovePointsQueryRegistry, battleID);
        ClearVirtualFromList(ref state.ArmorClassQueryRegistry, battleID);
        ClearVirtualFromList(ref state.StrengthQueryRegistry, battleID);
        ClearVirtualFromList(ref state.DexterityQueryRegistry, battleID);
        ClearVirtualFromList(ref state.ConstitutionQueryRegistry, battleID);
        ClearVirtualFromList(ref state.SpiritQueryRegistry, battleID);
        ClearVirtualFromList(ref state.CharismaQueryRegistry, battleID);

        ClearVirtualFromList(ref state.MaxJumpRangeQueryRegistry, battleID);
        ClearVirtualFromList(ref state.MaxThrowRangeQueryRegistry, battleID);

        ClearVirtualFromList(ref state.MaxActionPointsQueryRegistry, battleID);
        ClearVirtualFromList(ref state.MaxBonusActionPointsQueryRegistry, battleID);
        ClearVirtualFromList(ref state.RetaliationsPerRoundQueryRegistry, battleID);

        ClearVirtualFromList(ref state.OnRoundPreStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnRoundPostStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnRoundPreEndRegistry, battleID);
        ClearVirtualFromList(ref state.OnRoundPostEndRegistry, battleID);

        ClearVirtualFromList(ref state.OnNormalTurnPreStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnNormalTurnPostStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnNormalTurnPreEndRegistry, battleID);
        ClearVirtualFromList(ref state.OnNormalTurnPostEndRegistry, battleID);

        ClearVirtualFromList(ref state.OnDelayedTurnPreStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnDelayedTurnPostStartRegistry, battleID);
        ClearVirtualFromList(ref state.OnDelayedTurnPreEndRegistry, battleID);
        ClearVirtualFromList(ref state.OnDelayedTurnPostEndRegistry, battleID);

        ClearVirtualFromList(ref state.OnDamageIntentCreatedRegistry, battleID);
        ClearVirtualFromList(ref state.OnDamagePreApplyRegistry, battleID);
        ClearVirtualFromList(ref state.OnDamagePostApplyRegistry, battleID);

        ClearVirtualFromList(ref state.OnUnitAboutToDieRegistry, battleID);
        ClearVirtualFromList(ref state.OnUnitDiedRegistry, battleID);
        ClearVirtualFromList(ref state.OnUnitAboutToResurrectRegistry, battleID);
        ClearVirtualFromList(ref state.OnUnitResurrectedRegistry, battleID);

        ClearVirtualFromList(ref state.OnRollIntentCreatedRegistry, battleID);
        ClearVirtualFromList(ref state.OnRollResultPreApplyRegistry, battleID);
        ClearVirtualFromList(ref state.OnRollResultPostApplyRegistry, battleID);

        ClearVirtualFromList(ref state.OnBeforeMoveRegistry, battleID);
        ClearVirtualFromList(ref state.OnMoveCompletedRegistry, battleID);
        ClearVirtualFromList(ref state.OnUnitFactPreApplyRegistry, battleID);
    }

    private static void ClearVirtualFromList(ref NativeList<FactAddress> list, int targetUnitID)
    {
        if (!list.IsCreated) return;
        for (int i = list.Length - 1; i >= 0; i--)
        {
            var address = list[i];
            if (address.unitID == targetUnitID && address.factIndex >= EquipmentVirtualOffset)
            {
                list.RemoveAtSwapBack(i);
            }
        }
    }

    private static void InjectEquipmentAffixes(ref BattleState state, int battleID, in SharedItemDB itemDB)
    {
        ref UnitState unit = ref state.GetUnitState(battleID);

        for (int slotIndex = 0; slotIndex < unit.equipmentUUIDs.Length; slotIndex++)
        {
            int equipUUID = unit.equipmentUUIDs[slotIndex];
            if (equipUUID == 0) continue;

            if (itemDB.AffixDB.TryGetValue(equipUUID, out var modifiers))
            {
                for (int m = 0; m < modifiers.Length; m++)
                {
                    var mod = modifiers[m];

                    int virtualIndex = EquipmentVirtualOffset + (slotIndex * MaxModifiersPerItem) + m;
                    FactAddress virtualAddress = new FactAddress(battleID, virtualIndex);

                    switch (mod.Type)
                    {
                        case AffixModType.GrantFact:
                            if (mod.grantUnitFactID != 0)
                            {
                                UnitFactProcessor.AddCondition(ref state, battleID, mod.grantUnitFactID, -1);
                            }
                            break;

                        case AffixModType.StatQuery:
                            StatQueryPipeline.GetStatRegistry(ref state, mod.statSub.Phase).Add(virtualAddress);
                            state.globalStatDirtyMask |= (int)mod.statSub.Phase;
                            break;

                        case AffixModType.Reaction:
                            UnitFactProcessor.InsertReactionSorted(ref state, mod.reactionSub.Phase, virtualAddress, mod.reactionSub.Priority);
                            break;

                        case AffixModType.DamageIntercept:
                            state.damageInterceptRegistry.Add(virtualAddress);
                            break;

                        case AffixModType.RollIntercept:
                            state.rollInterceptRegistry.Add(virtualAddress);
                            break;

                        case AffixModType.HealIntercept:
                            state.healInterceptRegistry.Add(virtualAddress);
                            break;
                    }
                }
            }
        }
    }
}