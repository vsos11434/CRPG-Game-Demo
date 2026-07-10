using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;

[Serializable]
public struct ReactionSubscription
{
    public ReactionPhase Phase;

    [SerializeField]
    private byte _priority;

    public int Priority
    {
        get => _priority;
        set
        {
            _priority = (byte)Math.Clamp(value, 0, 255);
        }
    }

    public ReactionSubscription(ReactionPhase phase, int priority)
    {
        Phase = phase;
        _priority = 0; Priority = priority;
    }
}

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct StatSubscription
{
    public StatQueryPhase Phase;

    [SerializeField]
    private byte _priority;

    public int Priority
    {
        get => _priority;
        set
        {
            _priority = (byte)Math.Clamp(value, 0, 255);
        }
    }

    public StatSubscription(StatQueryPhase phase, int priority)
    {
        Phase = phase;
        _priority = 0; Priority = priority;
    }
}

[CreateAssetMenu(fileName = "NewCondition", menuName = "Combat/Condition Definition")]
public class UnitFactDefinition : ScriptableObject
{
    [Header("基础信息")]
    public int unitFactID;

    public string unitFactNameKey;
    public Sprite icon;
    public string description;

    [Tooltip("该状态赋予单位的系统标签集合")]
    public UnitFactTag tags = UnitFactTag.None;

    [Header("结算规则")]
    public int defaultDuration = 1;

    public UnitFactTickTiming defaultTickTiming = UnitFactTickTiming.OnNormalTurnStart;
    public UnitFactStackingMode stackingMode = UnitFactStackingMode.Refresh;

    [Header("AI 战术价值 (Tactical Value)")]
    [Tooltip("正数代表有益(Buff)，负数代表有害(Debuff)。例如倒地填 -60，中毒填 -15")]
    public float tacticalValue;

    [Header("结算规则")]
    public int TickPriority = 0;

    [Header("ECS 管线订阅 (God Mode)")]
    [Tooltip("勾选该状态需要监听的数值查询阶段")]
    public StatQueryPhase statSubscriptionsObselete = StatQueryPhase.None;

    [Tooltip("该状态需要监听的数值查询阶段及专属优先级")]
    public StatSubscription[] Stats;

    [Tooltip("该状态需要监听的事件反应阶段及专属优先级")]
    public ReactionSubscription[] Reactions;

    [HideInInspector]
    public FixedList32Bytes<StatSubscription> statSubscriptions;

    [HideInInspector]
    public FixedList32Bytes<ReactionSubscription> reactionSubscriptions;

    public bool interceptsDamage;
    public bool interceptsRoll;

    public virtual void OnDamageIntercept(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, DamageContext dmgContext)
    { }

    public virtual void OnRollIntercept(ref BattleState context, int myOwnerID, ref UnitFactInstance instance, RollContext rollContext)
    { }

    public virtual void CheckReactions(ref BattleState context, int unitID, ref UnitFactInstance cond, IReactionPayload payload)
    {
    }

    public virtual StatQueryDelegate GetStatQueryDelegate()
    {
        return null;
    }

    public virtual CheckReactionsDelegate GetReactionsDelegate()
    {
        return null;
    }

    public virtual void OnHealIntercept(ref BattleState state, int unitID, ref UnitFactInstance instance, HealContext healContext)
    {
    }

    public virtual DamageInterceptDelegate GetDamageInterceptDelegate() => null;

    public virtual RollInterceptDelegate GetRollInterceptDelegate() => null;

    public virtual HealInterceptDelegate GetHealInterceptDelegate() => null;
}