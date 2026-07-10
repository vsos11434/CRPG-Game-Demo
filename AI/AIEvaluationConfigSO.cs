using UnityEngine;

[CreateAssetMenu(fileName = "NewAIEvalConfig", menuName = "Combat/AI/Evaluation Config")]
public class AIEvaluationConfigSO : ScriptableObject
{
    [Header("编号")]
    [Tooltip("这个配置的唯一标识符, 用于在代码中引用这个配置")]
    public int configID;

    [Header("基础资源评分")]
    [Tooltip("每保留 1 点 HP 带来的战术分数。")]
    public float scorePerHP = 1.0f;

    [Tooltip("每 1 点 五维属性调整值的战术分数。")]
    public float scorePerStatMod = 1.0f;

    [Tooltip("每 1 点 主要行动点的战术分数。")]
    public float scorePerAP = 1.0f;

    [Tooltip("每 1 点 附赠动作的战术分数。")]
    public float scorePerBAP = 1.0f;

    [Tooltip("每 1 点 移动力的战术分数。")]
    public float scorePerMP = 1.0f;

    [Tooltip("本轮是否还有行动机会的乘数, 会乘在行动资源分数的总和上")]
    public float multiplierForPotentialTurn = 1.5f;
}