using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class SpellCastAction : BaseAction
{
    public override bool RequiresItemPayload => true;

    protected override void Awake()
    {
        base.Awake();
        actionID = ActionID.SpellCast;
    }

    public override List<ActionPayload> GeneratePossiblePayloads()
    {
        List<ActionPayload> payloads = new List<ActionPayload>();
        ref UnitState unitState = ref TurnManager.Instance.RealBattleState.GetUnitState(unit.battleID);
        FixedList32Bytes<SpellState> knownSpells = unitState.knownSpells;
        if (knownSpells.Length <= 0) return payloads;

        foreach (SpellState spellState in knownSpells)
        {
            payloads.Add(new ActionPayload(unit, null, spellState.spellID));
        }
        return payloads;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (payload.ItemUUID == 0)
        {
            return GeneratePossiblePayloads().Count > 0 && (unit.actionPoints > 0 || unit.bonusActionPoints > 0);
        }

        SpellDefinition spell = SpellRegistry.GetSpellDefinition(payload.ItemUUID);
        if (spell == null) return false;

        if (spell.costType == ActionResourceType.Action) return unit.actionPoints >= spell.costAmount;
        if (spell.costType == ActionResourceType.BonusAction) return unit.bonusActionPoints >= spell.costAmount;

        return true;
    }

    protected override void ConsumeResources(ActionPayload payload)
    {
        SpellDefinition spell = SpellRegistry.GetSpellDefinition(payload.ItemUUID);
        if (spell == null) return;

        bool paymentSuccess = false;
        if (spell.costType == ActionResourceType.Action)
            paymentSuccess = UnitCostProcessor.TrySpendActionPoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, spell.costAmount);
        else if (spell.costType == ActionResourceType.BonusAction)
            paymentSuccess = UnitCostProcessor.TrySpendBonusActionPoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, spell.costAmount);

        if (!paymentSuccess)
        {
            Debug.LogError($"[管线异常] 施放 {spell.spellNameKey} 扣费失败！");
        }
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D gridPosition, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        int spellID = payload.ItemUUID;
        if (!SpellRegistry.BakedSpellData.TryGetValue(spellID, out SpellData spellData)) { return validNodes; }

        Node2DStaticState casterNodeState = GridPositionProcessor.GetStaticState(gridPosition.gridX, gridPosition.gridY);

        NativeList<int2> result = new NativeList<int2>(Allocator.Temp);

        try
        {
            PathfindingUtility.GetNodesInCombatRange(
            in GridPositionProcessor.CachedSharedData,
            in casterNodeState,
            spellData.CastMaxRange,
            ref result,
            spellData.CastMinRange,
            spellData.NeedsLineOfSight,
            true,
            spellData.CastPattern
            );

            for (int i = 0; i < result.Length; i++)
            {
                int2 pos = result[i];

                Node2D node = GridPositionProcessor.GetLogicalNode(pos.x, pos.y);

                validNodes.Add(node);
            }

            return validNodes;
        }
        finally
        {
            if (result.IsCreated) result.Dispose();
        }
    }

    public override void TakeAction(ref BattleState battleState, ActionPayload payload, Action onActionComplete)
    {
        FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );

        payload.ActionID = ActionID.SpellCast;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}