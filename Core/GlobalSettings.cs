using SaveSystem;
using UnityEngine;

namespace Constants
{
    public static class Game
    {
        public static GameVersion GameVersion { get; } = new GameVersion(1, 0, 0);
    }

    public static class BattleConfig
    {
        public static readonly int MaxUnits = 63;
    }

    public static class EquipmentConfig
    {
        public static readonly int Head = 0;
        public static readonly int Body = 1;
        public static readonly int Feet = 2;
        public static readonly int MainHand = 3;
        public static readonly int OffHand = 4;
        public static readonly int Ring1 = 5;
        public static readonly int Ring2 = 6;

        public static readonly int EquipmentSlotCount = 7;

        public static readonly int EquipmentVirtualOffset = 99;
        public static readonly int MaxModifiersPerItem = 200;
    }

    public static class Pathfinding
    {
        public static readonly int BaseMoveCost = 10;
        public static readonly int JumpPenalty = 100000;

        public static readonly int MaxPossibleJumps = 5;

        public static readonly float DistanceToMovePointRatio = 0.5f;
    }

    public static class Action
    {
        public static readonly int MaxActionCount = 16;
    }

    public static class Pipeline
    {
        public static readonly byte MaxDamagePipelineDepth = 3;
    }

    public static class AIEvaluationConfig
    {
        [Header("基础资源评分")]
        [Tooltip("每保留 1 点 HP 带来的战术分数。")]
        public static readonly float scorePerHP = 1.0f;

        [Tooltip("每 1 点 五维属性调整值的战术分数。")]
        public static readonly float scorePerStatMod = 1.0f;

        [Tooltip("每 1 点 主要行动点的战术分数。")]
        public static readonly float scorePerAP = 1.0f;

        [Tooltip("每 1 点 附赠动作的战术分数。")]
        public static readonly float scorePerBAP = 1.0f;

        [Tooltip("每 1 点 移动力的战术分数。")]
        public static readonly float scorePerMP = 1.0f;

        [Tooltip("本轮是否还有行动机会的乘数, 会乘在行动资源分数的总和上")]
        public static readonly float multiplierForPotentialTurn = 1.5f;

        public static readonly float scorePerArmorClass;
    }

    public static class AI
    {
        public static readonly int MaxParallelAIThoughts = 3;
    }

    public static class Surface
    {
        public static readonly int SurfacePhaseMask =
            (1 << (int)ReactionPhase.OnNormalTurnPreStart) |
            (1 << (int)ReactionPhase.OnBeforeMove) |
            (1 << (int)ReactionPhase.OnMoveCompleted);
    }

    public static class UI
    {
        public static readonly int IsEscapableUILayerUpperLimit = (int)UILayer.ModalConfirmation;
        public static readonly int IsEscapableUILayerLowerLimit = (int)UILayer.WindowCharacterAndInventory;
    }
}