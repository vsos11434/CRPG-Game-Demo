using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum ActionResourceType : byte
{
    None = 0,
    Action = 1 << 0, BonusAction = 1 << 1, Move = 1 << 2, Flexible = 1 << 3
}

[Serializable]
public struct ActionIconMapping
{
    [Tooltip("状态标识，如 'Default', 'Sword', 'Fire' 等")]
    public string key;

    public Sprite icon;
}

public abstract class BaseAction : MonoBehaviour
{
    protected Unit unit;
    protected bool isActive;
    protected Action onActionComplete;

    [Header("UI Data")]
    [Tooltip("图标容器。默认显示 key 为 Default 的图标，或列表的第一个。")]
    public List<ActionIconMapping> actionIcons = new List<ActionIconMapping>();

    public bool showInMainBottomUIPanel = true;

    [Header("Identity")]
    [Tooltip("全局唯一的动作ID，用于取代类名字符串，保证存档安全")]
    public ActionID actionID = ActionID.None;

    [Header("行为特征")]
    [Tooltip("该动作是否必须携带物品载荷才能执行？(如投掷、吃药)")]
    public virtual bool RequiresItemPayload => false;

    [Tooltip("该动作是否既支持点选网格，又允许(但不强制)携带特定物品？(如 Dip, Help)")]
    public virtual bool HasOptionalItemPayload => false;

    [Header("管线控制")]
    [Tooltip("该动作是否允许被撤回？默认不允许，执行即视为 Commit 并清空历史栈。")]
    public virtual bool IsUndoable => false;

    protected virtual void Awake()
    {
        unit = GetComponent<Unit>();
    }

    public void ExecuteAction(ref BattleState battleState, ActionPayload payload, Action onComplete)
    {
        TakeAction(ref battleState, payload, onComplete);
    }

    protected virtual void ConsumeResources(ActionPayload payload)
    {
        int cost = GetActionPointCost();
        ActionResourceType resourceType = GetActionResourceType();

        if (cost > 0 && resourceType != ActionResourceType.Move && resourceType != ActionResourceType.Flexible)
        {
            bool paymentSuccess = false;
            if (resourceType == ActionResourceType.Action)
            {
                paymentSuccess = UnitCostProcessor.TrySpendActionPoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, cost);
            }
            else if (resourceType == ActionResourceType.BonusAction)
            {
                paymentSuccess = UnitCostProcessor.TrySpendBonusActionPoints(in TurnManager.Instance.RealBattleState, payload.SourceUnitID, cost);
            }

            if (!paymentSuccess)
            {
                Debug.LogError($"[管线异常] {ActionPresentationRegistry.Instance.GetData(actionID).actionName} 扣费失败，但预检却通过了！请检查资源配置。");
            }
            else
            {
                Debug.Log($"[系统管线] 成功代扣 {cost} 点 {resourceType}。");
            }
        }
    }

    public abstract void TakeAction(ref BattleState battleState, ActionPayload payload, Action onActionComplete);

    public abstract List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D gridPosition, ActionPayload payload);

    public virtual List<Node2D> GetValidActionNodes(ref BattleState battleState, ActionPayload payload)
    {
        if (unit == null) return new List<Node2D>();

        Node2D currentUnitNode = unit.GetCurrentLogicalNode();

        if (currentUnitNode == null) return new List<Node2D>();

        return GetValidActionNodesAtPosition(ref battleState, currentUnitNode, payload);
    }

    public virtual int GetActionPointCost()
    {
        return 1;
    }

    public virtual bool IsValidActionNode(ref BattleState battleState, Node2D node, ActionPayload payload)
    {
        return GetValidActionNodes(ref battleState, payload).Contains(node);
    }

    public virtual ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.Action;
    }

    public virtual bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        ActionResourceType type = GetActionResourceType();
        int cost = GetActionPointCost();

        switch (type)
        {
            case ActionResourceType.Action:
                return unit.actionPoints >= cost;

            case ActionResourceType.BonusAction:
                return unit.bonusActionPoints >= cost;

            case ActionResourceType.Move:
                return unit.currentMovePoints >= cost;

            case ActionResourceType.None:
                return true;

            default:
                return true;
        }
    }

    public virtual bool IsPayloadComplete(ref BattleState battleState, ActionPayload payload)
    {
        if (RequiresItemPayload && (payload.ItemUUID == 0))
        {
            return false;
        }
        return true;
    }

    public virtual List<ActionPayload> GeneratePossiblePayloads()
    {
        return new List<ActionPayload> { new ActionPayload(unit) };
    }

    [Obsolete]
    public virtual float EvaluateTacticalYield(ref BattleState battleState, ActionPayload payload)
    {
        return -999f;
    }

    public virtual string GetVisualStateKey()
    {
        return "Default";
    }
}