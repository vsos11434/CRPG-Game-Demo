using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

[BurstCompile]
public static class SpellExecuteLogics
{
    #region [BurstDiscard] 表现层剥离

    [BurstDiscard]
    private static void PlayStandardSpellCastWindup(in BattleState battleState, int casterID, int targetX, int targetY)
    {
        if (battleState.isSimulation) return;
        Unit attacker = UnitRegistry.GetAvatarByBattleID(casterID);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        CombatDirector.Instance.RequestAttackWindupSequence(CombatDirector.SequenceChoice.Main, attacker, targetNode);
    }

    [BurstDiscard]
    private static void PlayLightningStrike(in BattleState battleState, int casterID, int spellID, int targetX, int targetY)
    {
        if (battleState.isSimulation) return;
        Unit caster = UnitRegistry.GetAvatarByBattleID(casterID);
        Node2D targetNode = GridPositionProcessor.GetLogicalNode(targetX, targetY);
        SpellDefinition spellDefinition = SpellRegistry.GetSpellDefinition(spellID);

        if (caster == null || targetNode == null || spellDefinition == null) { return; }

        CombatDirector.Instance.RequestCompleteAttackSequence(CombatDirector.SequenceChoice.Main, caster, AnimEventType.SpellCast);
        CombatDirector.Instance.RequestLightningStriketSequence(CombatDirector.SequenceChoice.Main, caster, targetNode, spellDefinition);
    }

    #endregion [BurstDiscard] 表现层剥离

    #region [CombatLog] 战斗日志剥离

    [BurstDiscard]
    private static void ExtractAndQueueSpellLog(
        ref BattleState battleState,
        in ActionPayload actionPayload,
        in NativeArray<RollIntent> rollIntents,
        in NativeArray<DamageIntent> damageIntents)
    {
        CombatLogExtractor.ExtractAndQueueMultiTargetActionLog(
    ref battleState,
    in actionPayload,
    in rollIntents,
    in damageIntents);
    }

    #endregion [CombatLog] 战斗日志剥离

    [BurstCompile]
    private static float CalculateProbabilityFromIntent(
        in RollIntent intent,
        ref BattleState battleState,
        int casterID,
        int defenderID,
        in NativeHashMap<int, UnitFactData> unitFactMap,
        in SharedItemDB itemDB)
    {
        FixedList32Bytes<byte> rollResults = intent.InjectedRollResults;
        if (rollResults.Length == 0) return 0f;

        int count = intent.Formula.Count;
        int sides = intent.Formula.Sides;
        int advantage = intent.Formula.Advantage;

        bool hasDexAdvantage = DetermineHitType(
    ref battleState,
    casterID, defenderID,
    in intent,
    in unitFactMap, in itemDB,
    StatType.Spirit, StatType.Dexterity) == AttackResultType.Glance;

        float winProb = 0f;
        int maxFace = count * sides;

        for (int face = count; face <= maxFace; face++)
        {
            if (face >= rollResults.Length) break;

            int finalResult = rollResults[face];

            float faceProb = Dice.GetFaceProbability(count, sides, advantage, face);

            if (face >= intent.CritSuccessThreshold)
            {
                winProb += faceProb;
                continue;
            }
            else if (face <= intent.CritFailThreshold)
            {
                continue;
            }

            if (finalResult >= intent.TargetDC)
            {
                winProb += faceProb;
            }
            else if (hasDexAdvantage)
            {
                winProb += faceProb * 0.5f;
            }
        }

        return winProb;
    }

    [BurstCompile]
    private static AttackResultType DetermineHitType(
        ref BattleState context,
        int casterID, int defenderID,
        in RollIntent roll,
        in NativeHashMap<int, UnitFactData> unitFactMap, in SharedItemDB itemDB,
        StatType casterStatType, StatType defStatType)
    {
        if (roll.IsSuccess || context.isSimulation) return AttackResultType.Hit;

        if (!context.IsValidBattleID(casterID) || !context.IsValidBattleID(defenderID)) { return AttackResultType.Hit; }

        ref UnitState defenderState = ref context.GetUnitState(defenderID);
        int atkMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, casterID, casterStatType, in itemDB);
        int defMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, defenderID, defStatType, in itemDB);

        if (UnitFactProcessor.HasTag(in defenderState, UnitFactTag.Incapacitated, in unitFactMap)) return AttackResultType.Glance;
        if (atkMod < defMod) return AttackResultType.Dodge;
        return AttackResultType.Glance;
    }

    [BurstCompile]
    private static void ProcessSavingThrowRoll(
        ref BattleState context,
        in SpellData spellData,
        in GlobalData globalData,
        int casterID, int defenderID,
        DamageSourceFlags sourceFlags,
        in SharedItemDB itemDB,
        ref RollIntent rollIntent)
    {
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;

        int atkSpiMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, casterID, StatQueryPhase.Spirit, in itemDB);
        int defDexMod = StatQueryPipeline.GetModifier(ref context, in unitFactMap, defenderID, StatQueryPhase.Dexterity, in itemDB);

        DamageType damageType = DamageType.None;
        for (int i = 0; i < spellData.Effects.Length; i++)
        {
            if (spellData.Effects[i].EffectType != SpellEffectType.Damage) { continue; }
            for (int j = 0; j < spellData.Effects[i].DamageDiceRecipes.Length; j++)
            {
                damageType |= spellData.Effects[i].DamageDiceRecipes[j].Type;
            }
            break;
        }

        var savePayload = new SavingThrowPayload(casterID, StatType.Dexterity, damageType);
        var RollPayload = new RollPayload { SavingThrow = savePayload };

        rollIntent = new RollIntent(casterID, RollType.SavingThrow, RollPayload, 10 + atkSpiMod, new DiceFormula(1, 20));

        if (context.isSimulation)
        {
            for (int i = 0; i <= 20; i++)
            {
                rollIntent.InjectedRollResults.Add(i);
            }
        }

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnRollIntentCreated, ReactionPayloadType.SavingThrowPayload, ref rollIntent, in globalData);
        if (rollIntent.isInterrupted) return;

        rollIntent.PrecisionScoreCache -= atkSpiMod;

        RollPipeline.ProcessStandardRoll(ref context, ref rollIntent, in globalData);

        if (context.isSimulation)
        {
        }

        RulesEngine.ProcessReactions(ref context, ReactionPhase.OnRollResultPostApply, ReactionPayloadType.AttackRollPayload, ref rollIntent, in globalData);

        return;
    }

    public static DamageIntent CreateSpellIntent(
        ref BattleState context,
        int casterID, int defenderID,
        int spellID,
        DamageSourceFlags sourceFlags,
        int targetX, int targetY,
        in RollIntent rollIntent,
        in NativeHashMap<int, SpellData> bakedSpellData, in SharedItemDB itemDB, in NativeHashMap<int, UnitFactData> unitFactMap)
    {
        if (!bakedSpellData.TryGetValue(spellID, out SpellData spellData)) { return default; }

        AttackResultType hitType = DetermineHitType(ref context, casterID, defenderID, in rollIntent, in unitFactMap, in itemDB, StatType.Spirit, StatType.Dexterity);

        DamageIntent intent = new DamageIntent(casterID, defenderID, sourceFlags, spellID);

        if (hitType == AttackResultType.Dodge) intent.IsEvaded = true;
        else if (hitType == AttackResultType.Glance) intent.IsGlance = true;

        FixedList32Bytes<DiceRecipe> damageRecipes = new FixedList32Bytes<DiceRecipe>();
        for (int i = 0; i < spellData.Effects.Length; i++)
        {
            if (spellData.Effects[i].EffectType != SpellEffectType.Damage) { continue; }
            damageRecipes = spellData.Effects[i].DamageDiceRecipes;
            break;
        }

        foreach (DiceRecipe diceRecipe in damageRecipes)
        {
            intent.DiceRecipes.Add(diceRecipe);
        }

        int spiMod = StatQueryPipeline.GetStat(ref context, in unitFactMap, casterID, StatQueryPhase.Spirit, in itemDB);
        intent.AddFlatDamage(DamageType.Physical, spiMod);

        return intent;
    }

    [BurstCompile]
    public static void GenericExecute(
    ref BattleState battleState,
    in SpellData spellData,
    in ActionPayload payload,
    in GlobalData globalData,
    ref FixedList32Bytes<float> chances)
    {
    }

    [BurstCompile]
    public static void LightningStrikeExecute(
        ref BattleState battleState,
        in SpellData spellData,
        in ActionPayload payload,
        in GlobalData globalData,
        ref FixedList32Bytes<float> chances)
    {
        if (!battleState.IsAllocated) { return; }
        int battleID = payload.SourceUnitID;
        if (!battleState.IsValidBattleID(battleID)) { return; }
        ref UnitState unitState = ref battleState.GetUnitState(battleID);

        ref readonly SharedGridData gridData = ref globalData.GridData;
        ref readonly SharedItemDB itemDB = ref globalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> unitFactMap = ref globalData.UnitFactMap;
        ref readonly NativeHashMap<int, SpellData> bakedSpellData = ref globalData.BakedSpellData;

        if (!gridData.IsAllocated || !itemDB.IsAllocated || !unitFactMap.IsCreated || !bakedSpellData.IsCreated) { return; }

        int casterID = payload.SourceUnitID;
        int spellID = spellData.SpellID;

        int targetX = payload.TargetGridPos.x;
        int targetY = payload.TargetGridPos.y;

        PlayStandardSpellCastWindup(in battleState, casterID, targetX, targetY);

        FixedList512Bytes<int> affectedUnitIDs = PathfindingUtility.GetUnitIDsInCombatRange(
            ref battleState,
            targetX,
            targetY,
            spellData.EffectMinRange,
            spellData.EffectMaxRange,
            in gridData,
            allowCrossFloor: false,
            needsLineOfSight: true,
            spellData.EffectPattern,
            excludeBattleID: -1,
            includeDead: false);

        chances.Clear();

        if (affectedUnitIDs.Length != 0)
        {
            NativeList<RollIntent> rollIntents = new NativeList<RollIntent>(affectedUnitIDs.Length, Allocator.Temp);

            try
            {
                for (int i = 0; i < affectedUnitIDs.Length; i++)
                {
                    int victimID = affectedUnitIDs[i];

                    RollIntent rollIntent = new RollIntent();

                    ProcessSavingThrowRoll(
    ref battleState,
    in spellData,
    in globalData,
    battleID,
    victimID,
    DamageSourceFlags.Spell,
    in itemDB,
    ref rollIntent);

                    if (rollIntent.isInterrupted)
                    {
                        chances.Add(0f);
                    }
                    else
                    {
                        float prob = CalculateProbabilityFromIntent(in rollIntent,
                            ref battleState,
                            casterID,
                            victimID,
                            in unitFactMap,
                            in itemDB);

                        if (chances.Length < chances.Capacity)
                        {
                            chances.Add(math.saturate(prob));
                        }
                    }

                    rollIntents.Add(rollIntent);
                }

                PlayLightningStrike(in battleState, casterID, spellData.SpellID, targetX, targetY);

                NativeList<DamageIntent> batchIntents = new NativeList<DamageIntent>(affectedUnitIDs.Length, Allocator.Temp);
                try
                {
                    for (int i = 0; i < affectedUnitIDs.Length; i++)
                    {
                        int victimID = affectedUnitIDs[i];

                        DamageIntent intent = CreateSpellIntent(
    ref battleState,
    casterID,
    victimID,
    spellID,
    DamageSourceFlags.Spell,
    targetX,
    targetY,
    rollIntents[i],
    in bakedSpellData,
    in itemDB,
    in unitFactMap
);

                        batchIntents.Add(intent);
                    }

                    DamagePipeline.ProcessDamage(ref battleState, batchIntents, in globalData);

                    ExtractAndQueueSpellLog(
                        ref battleState,
                        in payload,
                        rollIntents.AsArray(),
                        batchIntents.AsArray());
                }
                finally
                {
                    if (batchIntents.IsCreated) { batchIntents.Dispose(); }
                }
            }
            finally
            {
                if (rollIntents.IsCreated) { rollIntents.Dispose(); }
            }
        }
    }
}