using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using static Constants.EquipmentConfig;
using static Constants.Surface;

public static class RulesEngine
{
    public static void GatherHealModifiers(ref BattleState context, HealContext healContext, in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        int count = context.healInterceptRegistry.Length;

        for (int i = 0; i < count; i++)
        {
            FactAddress address = context.healInterceptRegistry[i];
            ref UnitState unitState = ref context.GetUnitState(address.unitID);

            if (unitState.IsEmpty) continue;

            if (address.factIndex < EquipmentVirtualOffset)
            {
                UnitFactInstance cond = unitState.activeConditions[address.factIndex];
                if (!cond.IsEmpty && unitFactMap.TryGetValue(cond.unitFactID, out UnitFactData factData))
                {
                    if (factData.onHealInterceptFunc.IsCreated)
                    {
                        factData.onHealInterceptFunc.Invoke(ref context, address.unitID, ref cond, ref healContext);
                        unitState.activeConditions[address.factIndex] = cond;
                    }
                }
            }
            else
            {
                int rawCode = address.factIndex - EquipmentVirtualOffset;
                int equipSlotIndex = rawCode / MaxModifiersPerItem; int modifierIndex = rawCode % MaxModifiersPerItem;
                if (equipSlotIndex >= 0 && equipSlotIndex < unitState.equipmentUUIDs.Length)
                {
                    int equipUUID = unitState.equipmentUUIDs[equipSlotIndex];

                    if (itemDB.AffixDB.TryGetValue(equipUUID, out FixedList32Bytes<AffixModifier> modifiers))
                    {
                        if (modifierIndex >= 0 && modifierIndex < modifiers.Length)
                        {
                            var mod = modifiers[modifierIndex];
                            if (mod.Type == AffixModType.HealIntercept && mod.onHealInterceptFunc.IsCreated)
                            {
                                UnitFactInstance dummyCond = default;
                                mod.onHealInterceptFunc.Invoke(ref context, address.unitID, ref dummyCond, ref healContext);
                            }
                        }
                    }
                }
            }
        }
    }

    public static void GatherDamageModifiers(ref BattleState context, DamageContext dmgContext, in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        int count = context.damageInterceptRegistry.Length;

        for (int i = 0; i < count; i++)
        {
            FactAddress address = context.damageInterceptRegistry[i];
            ref UnitState unitState = ref context.GetUnitState(address.unitID);
            if (unitState.IsEmpty) continue;

            dmgContext.CurrentFactIndex = address.factIndex;

            if (address.factIndex < EquipmentVirtualOffset)
            {
                UnitFactInstance cond = unitState.activeConditions[address.factIndex];
                if (!cond.IsEmpty && UnitFactRegistry.GlobalFactDataMap.TryGetValue(cond.unitFactID, out UnitFactData factData))
                {
                    if (factData.onDamageInterceptFunc.IsCreated)
                    {
                        factData.onDamageInterceptFunc.Invoke(ref context, address.unitID, ref cond, ref dmgContext);
                        unitState.activeConditions[address.factIndex] = cond;
                    }
                }
            }
            else
            {
                int rawCode = address.factIndex - EquipmentVirtualOffset;
                int equipSlotIndex = rawCode / MaxModifiersPerItem;
                int modifierIndex = rawCode % MaxModifiersPerItem;

                if (equipSlotIndex >= 0 && equipSlotIndex < unitState.equipmentUUIDs.Length)
                {
                    int equipUUID = unitState.equipmentUUIDs[equipSlotIndex];
                    if (itemDB.AffixDB.TryGetValue(equipUUID, out var modifiers))
                    {
                        if (modifierIndex >= 0 && modifierIndex < modifiers.Length)
                        {
                            var mod = modifiers[modifierIndex];
                            if (mod.Type == AffixModType.DamageIntercept && mod.onDamageInterceptFunc.IsCreated)
                            {
                                UnitFactInstance dummyCond = default;
                                mod.onDamageInterceptFunc.Invoke(ref context, address.unitID, ref dummyCond, ref dmgContext);
                            }
                        }
                    }
                }
            }
        }

        dmgContext.CurrentFactIndex = -1;
    }

    public static void GatherRollModifiers(ref BattleState context, RollContext rollContext, in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        int count = context.rollInterceptRegistry.Length;

        for (int i = 0; i < count; i++)
        {
            FactAddress address = context.rollInterceptRegistry[i];
            ref UnitState unitState = ref context.GetUnitState(address.unitID);
            if (unitState.IsEmpty) continue;

            if (address.factIndex < EquipmentVirtualOffset)
            {
                UnitFactInstance cond = unitState.activeConditions[address.factIndex];

                if (!cond.IsEmpty)
                {
                    if (unitFactMap.TryGetValue(cond.unitFactID, out UnitFactData factData))
                    {
                        if (factData.onRollInterceptFunc.IsCreated)
                        {
                            factData.onRollInterceptFunc.Invoke(ref context, address.unitID, ref cond, ref rollContext);

                            unitState.activeConditions[address.factIndex] = cond;
                        }
                    }
                }
            }
            else
            {
                int rawCode = address.factIndex - EquipmentVirtualOffset;
                int equipSlotIndex = rawCode / MaxModifiersPerItem;
                int modifierIndex = rawCode % MaxModifiersPerItem;

                if (equipSlotIndex >= 0 && equipSlotIndex < unitState.equipmentUUIDs.Length)
                {
                    int equipUUID = unitState.equipmentUUIDs[equipSlotIndex];
                    if (itemDB.AffixDB.TryGetValue(equipUUID, out var modifiers))
                    {
                        if (modifierIndex >= 0 && modifierIndex < modifiers.Length)
                        {
                            var mod = modifiers[modifierIndex];
                            if (mod.Type == AffixModType.RollIntercept && mod.onRollInterceptFunc.IsCreated)
                            {
                                UnitFactInstance dummyCond = default;
                                mod.onRollInterceptFunc.Invoke(ref context, address.unitID, ref dummyCond, ref rollContext);
                            }
                        }
                    }
                }
            }
        }
    }

    public static unsafe void ProcessReactions<T>(ref BattleState context, ReactionPhase phase, ReactionPayloadType payloadType, ref T payload) where T : unmanaged
    {
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );
        ProcessReactions(ref context, phase, payloadType, ref payload, in globalData);
    }

    public static unsafe void ProcessReactions<T>(ref BattleState context, ReactionPhase phase, ReactionPayloadType payloadType, ref T payload, in GlobalData globalData) where T : unmanaged
    {
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;

        int targetBit = (int)phase;
        if (targetBit >= 32) return;

        if (((1 << targetBit) & SurfacePhaseMask) != 0)
        {
            SurfaceEngine.ProcessSurfaceReactions(ref context, phase, payloadType, ref payload, in globalData);
        }

        ref NativeList<FactAddress> registryRow = ref GetReactionRegistry(ref context, phase);

        if (registryRow.Length == 0) return;

        void* ptr = UnsafeUtility.AddressOf(ref payload);

        int count = registryRow.Length;

        for (int i = 0; i < count; i++)
        {
            FactAddress address = registryRow[i];
            if (!context.IsValidBattleID(address.unitID)) { continue; }
            ref UnitState unitState = ref context.GetUnitState(address.unitID);
            if (unitState.IsEmpty) continue;

            if (address.factIndex < EquipmentVirtualOffset)
            {
                UnitFactInstance cond = unitState.activeConditions[address.factIndex];

                if (!cond.IsEmpty && unitFactMap.TryGetValue(cond.unitFactID, out UnitFactData factData))
                {
                    if (factData.checkReactionsFunc.IsCreated)
                    {
                        factData.checkReactionsFunc.Invoke(ref context, address.unitID, ref cond, payloadType, ptr, in globalData);

                        unitState.activeConditions[address.factIndex] = cond;
                    }
                }
            }
            else
            {
                int rawCode = address.factIndex - EquipmentVirtualOffset;
                int equipSlotIndex = rawCode / MaxModifiersPerItem;
                int modifierIndex = rawCode % MaxModifiersPerItem;

                if (equipSlotIndex >= 0 && equipSlotIndex < unitState.equipmentUUIDs.Length)
                {
                    int equipUUID = unitState.equipmentUUIDs[equipSlotIndex];
                    if (itemDB.AffixDB.TryGetValue(equipUUID, out var modifiers))
                    {
                        var mod = modifiers[modifierIndex];
                        if (mod.Type == AffixModType.Reaction && mod.checkReactionsFunc.IsCreated)
                        {
                            UnitFactInstance dummyCond = default;
                            mod.checkReactionsFunc.Invoke(ref context, address.unitID, ref dummyCond, payloadType, ptr, in globalData);
                        }
                    }
                }
            }
        }
    }

    public static ref NativeList<FactAddress> GetReactionRegistry(ref BattleState state, ReactionPhase phase)
    {
        switch (phase)
        {
            case ReactionPhase.OnRoundPreStart: return ref state.OnRoundPreStartRegistry;
            case ReactionPhase.OnRoundPostStart: return ref state.OnRoundPostStartRegistry;
            case ReactionPhase.OnRoundPreEnd: return ref state.OnRoundPreEndRegistry;
            case ReactionPhase.OnRoundPostEnd: return ref state.OnRoundPostEndRegistry;
            case ReactionPhase.OnNormalTurnPreStart: return ref state.OnNormalTurnPreStartRegistry;
            case ReactionPhase.OnNormalTurnPostStart: return ref state.OnNormalTurnPostStartRegistry;
            case ReactionPhase.OnNormalTurnPreEnd: return ref state.OnNormalTurnPreEndRegistry;
            case ReactionPhase.OnNormalTurnPostEnd: return ref state.OnNormalTurnPostEndRegistry;
            case ReactionPhase.OnDelayedTurnPreStart: return ref state.OnDelayedTurnPreStartRegistry;
            case ReactionPhase.OnDelayedTurnPostStart: return ref state.OnDelayedTurnPostStartRegistry;
            case ReactionPhase.OnDelayedTurnPreEnd: return ref state.OnDelayedTurnPreEndRegistry;
            case ReactionPhase.OnDelayedTurnPostEnd: return ref state.OnDelayedTurnPostEndRegistry;
            case ReactionPhase.OnDamageIntentCreated: return ref state.OnDamageIntentCreatedRegistry;
            case ReactionPhase.OnDamagePreApply: return ref state.OnDamagePreApplyRegistry;
            case ReactionPhase.OnDamagePostApply: return ref state.OnDamagePostApplyRegistry;
            case ReactionPhase.OnUnitAboutToDie: return ref state.OnUnitAboutToDieRegistry;
            case ReactionPhase.OnUnitDied: return ref state.OnUnitDiedRegistry;
            case ReactionPhase.OnUnitAboutToResurrect: return ref state.OnUnitAboutToResurrectRegistry;
            case ReactionPhase.OnUnitResurrected: return ref state.OnUnitResurrectedRegistry;
            case ReactionPhase.OnRollIntentCreated: return ref state.OnRollIntentCreatedRegistry;
            case ReactionPhase.OnRollResultPreApply: return ref state.OnRollResultPreApplyRegistry;
            case ReactionPhase.OnRollResultPostApply: return ref state.OnRollResultPostApplyRegistry;
            case ReactionPhase.OnBeforeMove: return ref state.OnBeforeMoveRegistry;
            case ReactionPhase.OnMoveCompleted: return ref state.OnMoveCompletedRegistry;
            case ReactionPhase.OnUnitFactPreApply: return ref state.OnUnitFactPreApplyRegistry;
            default: throw new System.Exception($"未映射的 ReactionPhase: {phase}");
        }
    }
}