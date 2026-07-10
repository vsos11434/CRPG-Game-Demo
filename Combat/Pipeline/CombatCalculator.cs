using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static Constants.EquipmentConfig;

public static class CombatCalculator
{
    [Obsolete]
    public static bool IsUnitIncapacitated(ref BattleState context, int unitID)
    {
        if (!context.IsValidBattleID(unitID)) { return false; }
        ref UnitState state = ref context.GetUnitState(unitID);
        return UnitFactProcessor.HasTag(ref state, UnitFactTag.Incapacitated);
    }

    public static int GetStatMod(ref BattleState context, int unitID, StatType statType)
    {
        return StatModifierProcessor.GetModifier(ref context, unitID, statType);
    }

    public static DamageIntent CreateAttackIntent(ref BattleState context, int attackerID, int defenderID, ItemInstance weapon, DamageSourceFlags sourceFlags, int targetX = 0, int targetY = 0)
    {
        int atkDexMod = GetStatMod(ref context, attackerID, StatType.Dexterity);
        int atkStrMod = GetStatMod(ref context, attackerID, StatType.Strength);
        int defDexMod = GetStatMod(ref context, defenderID, StatType.Dexterity);
        int defAC = CalculateArmorClass(ref context, defenderID);

        var atkPayload = new AttackRollPayload
        {
            AttackerID = attackerID,
            DefenderID = defenderID,
            SourceType = sourceFlags
        };

        RollPayload rollPayload = new RollPayload { Attack = atkPayload };

        RollIntent attackIntent = new RollIntent(attackerID, RollType.AttackRoll, rollPayload, defAC, new DiceFormula(1, 20));

        if ((sourceFlags & DamageSourceFlags.Melee) != 0)
        {
            attackIntent.PrecisionScoreCache += atkDexMod;
        }

        AttackResultType hitType;
        if (attackIntent.IsSuccess)
        {
            hitType = AttackResultType.Hit;
        }
        else
        {
            if (IsUnitIncapacitated(ref context, defenderID))
            {
                hitType = AttackResultType.Glance;
            }
            else if (atkDexMod < defDexMod)
            {
                hitType = AttackResultType.Dodge;
            }
            else
            {
                hitType = AttackResultType.Glance;
            }
        }

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnRollResultPostApply, ReactionPayloadType.AttackRollPayload, ref attackIntent);

        int weaponUUID = weapon != null ? weapon.instanceID : 0;
        DamageIntent intent = new DamageIntent(attackerID, defenderID, sourceFlags, weaponUUID);

        if (hitType == AttackResultType.Dodge)
        {
            intent.IsEvaded = true;
        }
        else if (hitType == AttackResultType.Glance)
        {
            intent.IsGlance = true;
        }
        else
        {
        }

        if (RuntimeItemManager.TryGetEquip(in RuntimeItemManager.ItemDB, weaponUUID, out EquipComponent equipComp))
        {
            for (int i = 0; i < equipComp.EquipDice.Length; i++)
            {
                intent.DiceRecipes.Add(equipComp.EquipDice[i]);
            }
        }
        else
        {
            intent.DiceRecipes.Add(new DiceRecipe(DamageType.Physical, new DiceFormula(1, 1)));
        }

        if ((sourceFlags & (DamageSourceFlags.Melee | DamageSourceFlags.RangedWeapon | DamageSourceFlags.Thrown)) != 0)
        {
            intent.AddFlatDamage(DamageType.Physical, atkStrMod);
        }

        DamagePipeline.ProcessDamage(ref context, ref intent);

        Debug.Log($"<color=#00FFFF>[CombatCalculator]</color> 武器:{weaponUUID} | 命中结果:{hitType} | 预期总伤害:{intent.BaseDamageBundle.GetTotalDamage()} | 最终打出伤害:{intent.FinalDamageBundle.GetTotalDamage()}");

        bool isReaction = (sourceFlags & (DamageSourceFlags.CounterAttack | DamageSourceFlags.OpportunityAttack)) != 0;
        string actionName = isReaction ? "[反击/借机]" : ((sourceFlags & DamageSourceFlags.Thrown) != 0 ? "[投掷攻击]" : "[主动攻击]");

        Debug.Log($"<color=orange>{actionName}</color> 攻击者ID:{attackerID} -> 防御者ID:{defenderID} | 判定:{hitType}");

        return intent;
    }

    public static DamageIntent CreateThrowIntent(
    ref BattleState context,
    int attackerID,
    int defenderID,
    int itemID,
    DamageSourceFlags sourceFlags,
    int targetX, int targetY,
    in RollIntent rollIntent,
    in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        AttackResultType hitType = DetermineHitType(ref context, attackerID, defenderID, in rollIntent, in unitFactMap, in itemDB);

        DamageIntent intent = new DamageIntent(attackerID, defenderID, sourceFlags, itemID);

        if (hitType == AttackResultType.Dodge) intent.IsEvaded = true;
        else if (hitType == AttackResultType.Glance) intent.IsGlance = true;

        if (RuntimeItemManager.TryGetThrow(in itemDB, itemID, out ThrowComponent throwComp))
        {
            FixedList32Bytes<DiceRecipe> throwRecipes = throwComp.ThrowDice;

            foreach (var diceRecipe in throwRecipes)
            {
                intent.DiceRecipes.Add(diceRecipe);
            }
        }

        int atkStrMod = StatQueryPipeline.GetStat(ref context, in unitFactMap, attackerID, StatQueryPhase.Strength, in itemDB);
        intent.AddFlatDamage(DamageType.Physical, atkStrMod);

        return intent;
    }

    public static HealIntent CreateHealIntent(ref BattleState context, int sourceID, int targetID, ItemInstance item, HealSourceFlags sourceFlags)
    {
        HealIntent intent = new HealIntent(sourceID, targetID, sourceFlags);

        if (item != null && item.data != null)
        {
            ConsumeLogic consumeLogic = item.data.GetLogic<ConsumeLogic>();

            if (consumeLogic != null && consumeLogic.effectType == EffectType.Heal)
            {
                intent.AddBaseDice(consumeLogic.effectDice.Formula);
            }
        }
        else if ((sourceFlags & HealSourceFlags.Spell) != 0)
        {
        }

        string sourceName = (sourceFlags & HealSourceFlags.Potion) != 0 ? "[消耗品治疗]" : "[法术/其它治疗]";
        int itemUUID = item != null ? item.instanceID : 0;

        Debug.Log($"<color=#00FF00>{sourceName}</color> 来源ID:{sourceID} -> 目标ID:{targetID} | 物品UUID:{itemUUID}");
        Debug.Log($"<color=#00FF00>[HealCalculator]</color> 状态结论:{intent.Outcome} | 保底治疗:{intent.BaseHealAmount} | 最终生效治疗:{intent.FinalHealAmount}");

        return intent;
    }

    public static RollIntent ProcessAttackRoll(ref BattleState context, int attackerID, int defenderID, DamageSourceFlags sourceFlags)
    {
        return ProcessAttackRoll(ref context, in UnitFactRegistry.GlobalFactDataMap, attackerID, defenderID, sourceFlags, in RuntimeItemManager.ItemDB);
    }

    public static RollIntent ProcessAttackRoll(ref BattleState context, in NativeHashMap<int, UnitFactData> unitFactMap, int attackerID, int defenderID, DamageSourceFlags sourceFlags, in SharedItemDB itemDB)
    {
        int atkDexMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, attackerID, StatQueryPhase.Dexterity, in itemDB);
        int defAC = StatQueryPipeline.GetStat(ref context, in unitFactMap, defenderID, StatQueryPhase.ArmorClass, in itemDB);

        var atkPayload = new AttackRollPayload { AttackerID = attackerID, DefenderID = defenderID, SourceType = sourceFlags };
        var RollPayload = new RollPayload { Attack = atkPayload };

        RollIntent attackIntent = new RollIntent(attackerID, RollType.AttackRoll, RollPayload, defAC, new DiceFormula(1, 20));

        if (context.isSimulation)
        {
            for (int i = 0; i <= 20; i++)
            {
                attackIntent.InjectedRollResults.Add(i);
            }
        }

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnRollIntentCreated, ReactionPayloadType.AttackRollPayload, ref attackIntent);
        if (attackIntent.isInterrupted) return attackIntent;

        attackIntent.PrecisionScoreCache += atkDexMod;

        RollPipeline.ProcessStandardRoll(ref context, ref attackIntent, in unitFactMap, in itemDB);

        if (context.isSimulation)
        {
        }

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnRollResultPostApply, ReactionPayloadType.AttackRollPayload, ref attackIntent);

        return attackIntent;
    }

    public static DamageIntent BuildDamageIntent(ref BattleState battleState, RollIntent rollIntent, ItemInstance weapon, DamageSourceFlags sourceFlags)
    {
        return BuildDamageIntent(ref battleState, ref rollIntent, weapon == null ? 0 : weapon.uuid, sourceFlags, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);
    }

    public static DamageIntent BuildDamageIntent(ref BattleState battleState, ref RollIntent rollIntent, int itemID, DamageSourceFlags sourceFlags, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        AttackRollPayload attackPayload = rollIntent.Payload.Attack;

        int attackerID = attackPayload.AttackerID;
        int defenderID = attackPayload.DefenderID;

        AttackResultType hitType = DetermineHitType(ref battleState, attackerID, defenderID, in rollIntent, in unitFactMap, in itemDB);

        DamageIntent damageIntent = new DamageIntent(attackerID, defenderID, sourceFlags, itemID)
        {
            IsEvaded = (hitType == AttackResultType.Dodge),
            IsGlance = (hitType == AttackResultType.Glance)
        };

        bool hasWeapon = RuntimeItemManager.TryGetEquip(in itemDB, itemID, out EquipComponent component);

        if (hasWeapon)
        {
            for (int i = 0; i < component.EquipDice.Length; i++)
            {
                damageIntent.DiceRecipes.Add(component.EquipDice[i]);
            }
        }
        else
        {
            damageIntent.DiceRecipes.Add(new DiceRecipe(DamageType.Physical, new DiceFormula(1, 1)));
        }

        int atkStrMod = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, attackerID, StatQueryPhase.Strength, in itemDB);
        damageIntent.AddFlatDamage(DamageType.Physical, atkStrMod);

        RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnDamageIntentCreated, ReactionPayloadType.DamageIntent, ref damageIntent);

        return damageIntent;
    }

    private static AttackResultType DetermineHitType(ref BattleState context, int attackerID, int defenderID, in RollIntent roll, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        if (roll.IsSuccess || context.isSimulation) return AttackResultType.Hit;

        if (!context.IsValidBattleID(attackerID) || !context.IsValidBattleID(defenderID)) { return AttackResultType.Hit; }

        ref UnitState defenderState = ref context.GetUnitState(defenderID);
        int atkDexMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, attackerID, StatQueryPhase.Dexterity, in itemDB);
        int defDexMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, defenderID, StatQueryPhase.Dexterity, in itemDB);

        if (UnitFactProcessor.HasTag(in defenderState, UnitFactTag.Incapacitated, in unitFactMap)) return AttackResultType.Glance;
        if (atkDexMod < defDexMod) return AttackResultType.Dodge;
        return AttackResultType.Glance;
    }

    public struct CollisionInteractionResult
    {
        public bool IsRelayAttack;
        public bool IsBilliardsCollision;
    }

    public static PushIntent CreatePushIntent(ref BattleState battleState, int pusherID, int victimID, Node2D targetNode, Vector2Int pushDirection)
    {
        PushIntent pushIntent = new PushIntent(pusherID, victimID, new int2(pushDirection.x, pushDirection.y), Allocator.Temp);

        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );
        CreatePushIntent(ref battleState, pusherID, victimID, new int2(targetNode.GetGridPos().x, targetNode.GetGridPos().y), new int2(pushDirection.x, pushDirection.y), in globalData, ref pushIntent);
        return pushIntent;
    }

    public static void CreatePushIntent(
        ref BattleState battleState,
        int pusherID, int victimID,
        int2 targetPos, int2 pushDirection,
        in GlobalData globalData,
        ref PushIntent pushIntent)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        var pusherPayload = new ContestedRollPayload { OpponentID = victimID, MyStat = StatType.Strength, OpponentStat = StatType.Dexterity };
        var victimPayload = new ContestedRollPayload { OpponentID = pusherID, MyStat = StatType.Dexterity, OpponentStat = StatType.Strength };

        RollIntent pusherIntent = new RollIntent(pusherID, RollType.ContestedCheck, new RollPayload { Contested = pusherPayload }, 0, new DiceFormula(1, 20));
        RollIntent victimIntent = new RollIntent(victimID, RollType.ContestedCheck, new RollPayload { Contested = victimPayload }, 0, new DiceFormula(1, 20));

        int pusherStr = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, pusherID, StatQueryPhase.Strength, in itemDB);
        int victimStr = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, victimID, StatQueryPhase.Strength, in itemDB);
        int victimDex = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, victimID, StatQueryPhase.Dexterity, in itemDB);

        pusherIntent.PrecisionScoreCache += pusherStr;
        victimIntent.PrecisionScoreCache += Mathf.Max(victimStr, victimDex);

        ref UnitState victimState = ref battleState.GetUnitState(victimID);

        if (battleState.isSimulation)
        {
            pusherIntent.InjectedRollResults.Add(0); victimIntent.InjectedRollResults.Add(0);
            for (byte i = 1; i <= 20; i++)
            {
                pusherIntent.InjectedRollResults.Add(i);
                victimIntent.InjectedRollResults.Add(i);
            }
        }

        if (UnitFactProcessor.HasTag(in victimState, UnitFactTag.Incapacitated, in unitFactMap))
        {
            pushIntent.IsSuccess = true;
        }
        else
        {
            RollPipeline.ProcessContestedRoll(ref battleState, ref pusherIntent, ref victimIntent, in globalData);

            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollResultPostApply, ReactionPayloadType.ContestedRollPayload, ref pusherIntent, in globalData);
            RulesEngine.ProcessReactions(ref battleState, ReactionPhase.OnRollResultPostApply, ReactionPayloadType.ContestedRollPayload, ref victimIntent, in globalData);

            pushIntent.IsSuccess = battleState.isSimulation || (pusherIntent.IsSuccess && !victimIntent.IsSuccess);
        }

        pushIntent.PusherRollIntent = pusherIntent;
        pushIntent.VictimRollIntent = victimIntent;

        if (!pushIntent.IsSuccess) return;

        pushIntent.Displacement = GridDisplacementEngine.CalculatePushTrajectory(ref battleState, pusherID, targetPos, pushDirection, in gridData);
    }

    public static void ProcessPushConsequences(
        ref BattleState context,
        int pusherID,
        ref PushIntent pushIntent,
        ref MoveIntent moveIntent,
        in DisplacementResult displacement,
        int originalStartFloor,
        in GlobalData globalData)
    {
        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;

        int victimID = moveIntent.moverID;

        if (displacement.IsInstantKilled)
        {
            pushIntent.IsSuccess = true;
            UnitLifecycleProcessor.ExecuteUnit(ref context, victimID, ReactionPayloadType.PushIntent, ref pushIntent);
        }

        NativeList<DamageIntent> intentsToProcess = new NativeList<DamageIntent>(4, Allocator.Temp);

        try
        {
            int fallHeightDifference = originalStartFloor - displacement.FinalFloor;
            if (fallHeightDifference > 0)
            {
                int fallDiceCount = GetFallDamageDiceCount(ref context, victimID, originalStartFloor, displacement.FinalFloor, false);

                if (fallDiceCount > 0)
                {
                    DamageIntent fallIntent = new DamageIntent(pusherID, victimID, DamageSourceFlags.Environment | DamageSourceFlags.Push);
                    fallIntent.AddBaseDice(DamageType.Physical, fallDiceCount, 6);
                    intentsToProcess.Add(fallIntent);
                }
            }

            if (displacement.ObstacleGrid.x != -1 && displacement.ObstacleGrid.y != -1)
            {
                Node2DDynamicState obstacleDyn = context.GetDynamicState(displacement.ObstacleGrid.x, displacement.ObstacleGrid.y);
                int obstacleUnitID = obstacleDyn.occupyingUnitID;

                bool isUnitCollision = false;

                ref UnitState occUnit = ref context.GetUnitState(obstacleUnitID);
                if (!Unsafe.IsNullRef(ref occUnit) && !occUnit.IsEmpty && !occUnit.isDead)
                {
                    isUnitCollision = true;
                }

                if (isUnitCollision)
                {
                    int crushDiceCount = GetWallDamageDiceCount(ref context, pusherID, victimID);

                    if (crushDiceCount > 0)
                    {
                        DamageIntent crushTargetIntent = new DamageIntent(victimID, obstacleUnitID, DamageSourceFlags.Push, pusherID);
                        crushTargetIntent.AddBaseDice(DamageType.Physical, crushDiceCount, 3);

                        DamageIntent backlashVictimIntent = new DamageIntent(obstacleUnitID, victimID, DamageSourceFlags.Push, pusherID);
                        backlashVictimIntent.AddBaseDice(DamageType.Physical, crushDiceCount, 3);

                        intentsToProcess.Add(crushTargetIntent);
                        intentsToProcess.Add(backlashVictimIntent);
                    }
                }
                else
                {
                    int crashDiceCount = GetWallDamageDiceCount(ref context, pusherID, -1);

                    if (crashDiceCount > 0)
                    {
                        DamageIntent crashWallIntent = new DamageIntent(pusherID, victimID, DamageSourceFlags.Push | DamageSourceFlags.Environment);
                        crashWallIntent.AddBaseDice(DamageType.Physical, crashDiceCount, 3);

                        intentsToProcess.Add(crashWallIntent);
                    }
                }
            }

            if (intentsToProcess.Length > 0)
            {
                DamagePipeline.ProcessDamage(ref context, intentsToProcess, in globalData);

                if (!pushIntent.ConsequenceDamages.IsCreated)
                {
                    pushIntent.ConsequenceDamages = new NativeList<DamageIntent>(intentsToProcess.Length, Allocator.Temp);
                }
                pushIntent.ConsequenceDamages.AddRange(intentsToProcess.AsArray());
            }
        }
        finally
        {
            intentsToProcess.Dispose();
        }
    }

    public static int GetFallDamageDiceCount(Unit unit, int startFloor, int endFloor, bool isJump) => GetFallDamageDiceCount(ref TurnManager.Instance.RealBattleState, unit?.globalID ?? -1, startFloor, endFloor, isJump);

    public static CollisionInteractionResult EvaluateCollisionType(ref BattleState context, int victimID, int collidedUnitID)
    {
        CollisionInteractionResult result = new CollisionInteractionResult();
        if (collidedUnitID == -1) return result;

        UnitState victim = context.GetUnitState(victimID);
        UnitState collided = context.GetUnitState(collidedUnitID);

        if (victim.IsEmpty || collided.IsEmpty) return result;

        bool isEnemyOfVictim = UnitFactionUtility.AreHostile(in collided, in victim);
        bool isCapable = !IsUnitIncapacitated(ref context, collidedUnitID);

        bool hasMeleeWeapon = true;
        if (collided.equipmentUUIDs != null && collided.equipmentUUIDs.Length > EquipmentSystem.SLOT_MAIN_HAND)
        {
            int wUUID = collided.equipmentUUIDs[EquipmentSystem.SLOT_MAIN_HAND];
            if (wUUID != 0)
            {
                ItemInstance w = RuntimeItemManager.GetItem(wUUID);
                if (w != null && (w.GetSupportedAttackSources() & DamageSourceFlags.Melee) == 0) hasMeleeWeapon = false;
            }
        }
        else hasMeleeWeapon = false;

        if (isEnemyOfVictim && isCapable && hasMeleeWeapon) result.IsRelayAttack = true;
        else result.IsBilliardsCollision = true;

        return result;
    }

    public static int GetWallDamageDiceCount(ref BattleState context, int pusherID, int targetID)
    {
        int pusherStr = GetStatMod(ref context, pusherID, StatType.Strength);
        int targetStr = GetStatMod(ref context, targetID, StatType.Strength);
        return Mathf.Max(1, pusherStr - targetStr);
    }

    public static int GetFallDamageDiceCount(ref BattleState context, int unitID, int startFloor, int endFloor, bool isJump)
    {
        if (startFloor <= endFloor) return 0;
        int diceCount = CalculateFloorHeightDiff(startFloor, endFloor);
        if (isJump)
        {
            int conMod = unitID != -1 ? GetStatMod(ref context, unitID, StatType.Constitution) : 0;
            diceCount = diceCount - conMod - 2;
        }
        return Mathf.Max(0, diceCount);
    }

    public static int CalculateFloorHeightDiff(int startFloor, int endFloor)
    {
        if (startFloor <= endFloor) return 0;
        int startH = TurnManager.Instance.grid.GetTotalLayerHeight(startFloor);
        int endH = TurnManager.Instance.grid.GetTotalLayerHeight(endFloor);
        return startH - endH;
    }

    public static int CalculateTotalStat(Unit unit, StatType statType, int baseValue)
=> CalculateTotalStat(ref TurnManager.Instance.RealBattleState, unit.battleID, statType, baseValue);

    public static int CalculateArmorClass(Unit unit)
        => CalculateArmorClass(ref TurnManager.Instance.RealBattleState, unit.battleID);

    public static int CalculateTotalStat(ref BattleState context, int unitID, StatType statType, int baseValue)
    {
        int bonus = 0;

        if (!context.IsValidBattleID(unitID))
        {
            Debug.LogError($"[CombatCalculator] 无效的 UnitID {unitID}，无法计算属性总值！");
            return baseValue;
        }

        ref UnitState state = ref context.GetUnitState(unitID);

        if (state.IsEmpty) return baseValue;

        if (state.equipmentUUIDs != null)
        {
            foreach (var uuid in state.equipmentUUIDs)
            {
                if (uuid == 0) continue; ItemInstance item = RuntimeItemManager.GetItem(uuid);
                if (item != null && item.data != null)
                {
                    var equipData = item.data.GetLogic<EquipLogic>();
                    if (equipData != null)
                    {
                    }
                }
            }
        }
        return baseValue + bonus;
    }

    [Obsolete]
    public static int CalculateArmorClass(ref BattleState battleState, int battleID)
    {
        return CalculateArmorClass(ref battleState, battleID, in UnitFactRegistry.GlobalFactDataMap, in RuntimeItemManager.ItemDB);
    }

    public static int CalculateArmorClass(ref BattleState battleState, int battleID, in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB)
    {
        if (!battleState.IsValidBattleID(battleID)) { return 0; }

        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);

        if (unitState.IsEmpty || unitState.isDead) return 0;

        int baseAC = unitState.baseStats.armorClass;

        int finalAC = baseAC;
        int dexMod = StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Dexterity, in itemDB);
        bool isIncapacitated = UnitFactProcessor.HasTag(in unitState, UnitFactTag.Incapacitated, in unitFactMap);
        int dexBonus = isIncapacitated ? Mathf.Min(0, dexMod) : dexMod;

        if (unitState.equipmentUUIDs.Length > Body)
        {
            int bodyUUID = unitState.equipmentUUIDs[Body];

            if (!RuntimeItemManager.TryGetEquip(in itemDB, bodyUUID, out EquipComponent equipComponent)) { return finalAC = 10 + dexBonus; }
            if (!RuntimeItemManager.TryGetCore(in itemDB, bodyUUID, out CoreComponent coreComponent)) { return finalAC = 10 + dexBonus; }

            int bodyArmorClass = equipComponent.BaseArmorClass;
            int bodyWeightClass = coreComponent.WeightClass;

            switch (bodyWeightClass)
            {
                case 0: finalAC = bodyArmorClass + dexBonus; break;
                case 1: finalAC = bodyArmorClass + dexBonus; break;
                case 2: finalAC = bodyArmorClass + Mathf.Min(dexBonus, 2); break;
                case 3: finalAC = bodyArmorClass; break;
            }
        }

        return finalAC;
    }
}