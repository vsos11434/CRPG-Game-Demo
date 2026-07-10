using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "NewSpell", menuName = "Combat/Spell Definition")]
public class SpellDefinition : ScriptableObject
{
    [Header("Identity")]
    public int spellID;

    public string spellNameKey;
    public Sprite icon;

    [Obsolete]
    public ActionResourceType costType => Costs.Count > 0
        ? Costs[0].actionResourceType
        : ActionResourceType.None;

    [Obsolete]
    public int costAmount => Costs.Count > 0
        ? Costs[0].costAmount
        : 0;

    [Header("Resource Cost")]
    public List<CostPair> Costs = new List<CostPair>();

    [Header("Cast Targeting (瞄准与施法范围)")]
    [Tooltip("施法者距离目标格子的最小距离")]
    public int castMinRange = 0;

    [Tooltip("施法者距离目标格子的最大距离 (如视野极值)")]
    public int castMaxRange = 12;

    public int baseCooldown = 0;

    public bool needsLineOfSight = true;

    public RangePattern pattern = RangePattern.Diamond;

    public int effectMaxRange = 0;
    public int effectMinRange = 0;

    public RangePattern effectPattern = RangePattern.Diamond;

    [Header("Visual Presentation (表现层)")]
    [Tooltip("法术的视觉特效预制体 (如唤雷术Prefab)")]
    public GameObject vfxPrefab;

    [Tooltip("特效生成后，需要等待多久才播放敌人的受击/死亡动画？")]
    public float vfxImpactDelay = 0.3f;

    [Header("Spell Effects (多态效果组合)")]
    public List<SpellEffectData> effectDatas = new List<SpellEffectData>();

    [Header("核心执行逻辑")]
    public SpellLogicType logicType;

    [Obsolete]
    public virtual List<Node2D> GetValidNodes(ref BattleState battleState, ActionPayload payload)
    {
        return new List<Node2D>();
    }

    [Obsolete]
    public virtual void GenerateIntents(ref BattleState battleState, ActionPayload payload, ref NativeList<DamageIntent> damageIntents)
    {
        return;
    }

    [Obsolete]
    public virtual void Execute(ActionPayload payload, ref BattleState battleState, Action onComplete)
    {
        onComplete?.Invoke();
        return;
    }
}