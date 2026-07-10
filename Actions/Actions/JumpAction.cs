using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public class JumpAction : BaseAction
{
    [Header("Jump Settings")]
    [Tooltip("跳跃每移动 2 格 3D曼哈顿距离，扣除 1 点移动力")]
    public float distanceToMovePointRatio = 0.5f;

    protected override void Awake()
    {
        base.Awake();
        if (actionID == ActionID.None) actionID = ActionID.Jump;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.Flexible;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (!battleState.IsValidBattleID(payload.SourceUnitID)) { return false; }
        ref UnitState sourceState = ref battleState.GetUnitState(payload.SourceUnitID);
        if (sourceState.IsEmpty) return false;

        if (sourceState.bonusActionPoints < 1) return false;

        return true;
    }

    protected override void ConsumeResources(ActionPayload payload)
    {
        bool spentBonus = UnitCostProcessor.TrySpendBonusActionPoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, 1);
        if (!spentBonus)
        {
            Debug.LogError($"[管线异常] {unit.unitName} 尝试跳跃，但没有附赠动作！");
            return;
        }

        if (GridPositionProcessor.GetLogicalNode(payload.TargetGridPos.x, payload.TargetGridPos.y) != null)
        {
            int jumpDistance = PathfindingUtility.GetTileDistance(unit.CurrentLogicalNode, GridPositionProcessor.GetLogicalNode(payload.TargetGridPos.x, payload.TargetGridPos.y));
            int moveCost = Mathf.CeilToInt(jumpDistance * distanceToMovePointRatio);
            UnitCostProcessor.TrySpendMovePoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, moveCost);
            Debug.Log($"[系统管线] 跳跃成功，扣除 1 附赠动作，并消耗 {moveCost} 点移动力 (跨越距离: {jumpDistance})");
        }
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D gridPosition, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        int maxJumpRangeFromStats = StatQueryPipeline.GetStat(ref battleState, payload.SourceUnitID, StatQueryPhase.MaxJumpRange);

        int maxJumpRangeFromResources = Mathf.FloorToInt(unit.currentMovePoints / distanceToMovePointRatio);

        int finalSearchRange = Mathf.Min(maxJumpRangeFromStats, maxJumpRangeFromResources);

        validNodes = PathfindingUtility.GetNodesInCombatRange(
    GridPositionProcessor.GlobalGrid,
    startNode: gridPosition,
    maxRange: finalSearchRange,
    minRange: 1, allowCrossFloor: true,
    needsLineOfSight: true,
    pattern: RangePattern.Diamond
);

        for (int i = validNodes.Count - 1; i >= 0; i--)
        {
            Node2D node = validNodes[i];
            Node2DDynamicState nodeState = battleState.GetDynamicState(node.gridX, node.gridY);

            if (battleState.IsValidBattleID(nodeState.occupyingUnitID))
            {
                ref UnitState targetUnit = ref battleState.GetUnitState(nodeState.occupyingUnitID);

                if (!targetUnit.isDead && !targetUnit.IsEmpty)
                {
                    validNodes.RemoveAt(i);
                }
            }
        }

        return validNodes;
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

        payload.ActionID = ActionID.Jump;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
    }
}