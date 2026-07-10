using System.Text;
using Unity.Collections;
using UnityEngine;
using static Constants.AIEvaluationConfig;

public class AIBoardDebugTool : MonoBehaviour
{
    [Header("调试按键配置")]
    public KeyCode evaluateKey = KeyCode.F10;

    private void Update()
    {
        if (Input.GetKeyDown(evaluateKey))
        {
            EvaluateAndLogDetailedScores();
        }
    }

    private void EvaluateAndLogDetailedScores()
    {
        if (TurnManager.Instance == null)
        {
            Debug.LogWarning("<color=yellow>TurnManager.Instance 为空！无法获取盘面数据。</color>");
            return;
        }

        BattleState battleState = TurnManager.Instance.RealBattleState;

        /* 替换为真实的引用获取方式：
        NativeHashMap<int, UnitFactData> UnitFactMap = TurnManager.Instance.UnitFactMap;
        SharedItemDB itemDB = TurnManager.Instance.ItemDB;
        AIEvaluationConfig config = TurnManager.Instance.AIEvaluationConfig;
        */

        NativeHashMap<int, UnitFactData> unitFactMap = UnitFactRegistry.GlobalFactDataMap; SharedItemDB itemDB = RuntimeItemManager.ItemDB; AIEvaluationConfig config = default;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<color=#00FF00><b>====== 🤖 盘面 AI 战术价值分 详细报告 ======</b></color>");

        float totalPlayerScore = 0f;
        float totalEnemyScore = 0f;

        for (int i = 0; i < battleState.unitStates.Length; i++)
        {
            ref UnitState unitState = ref battleState.GetUnitStateByRawIndex(i);

            if (unitState.IsEmpty || unitState.isDead)
                continue;

            int battleID = unitState.battleID;

            float armorScore = StatQueryPipeline.GetStat(ref battleState, in unitFactMap, battleID, StatQueryPhase.ArmorClass, in itemDB) * scorePerArmorClass;

            float statScore = 0f;
            statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Strength, in itemDB) * scorePerStatMod;
            statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Dexterity, in itemDB) * scorePerStatMod;
            statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Constitution, in itemDB) * scorePerStatMod;
            statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Spirit, in itemDB) * scorePerStatMod;
            statScore += StatQueryPipeline.GetModifier(ref battleState, in unitFactMap, battleID, StatQueryPhase.Charisma, in itemDB) * scorePerStatMod;

            float actionScore = 0f;
            bool hasUnfinishedTurnThisRound = battleState.HasUnfinishedTurnThisRound(battleID);

            actionScore += unitState.actionPoints * scorePerAP;
            actionScore += unitState.bonusActionPoints * scorePerBAP;
            actionScore += unitState.currentMovePoints * scorePerMP;

            float finalActionScore = hasUnfinishedTurnThisRound ? actionScore * multiplierForPotentialTurn : 0f;

            float hpScore = unitState.currentHP * scorePerHP;
            int MaxHP = StatQueryPipeline.GetStat(ref battleState, in unitFactMap, battleID, StatQueryPhase.MaxHP, in itemDB);
            float hpRatio = MaxHP > 0 ? (float)unitState.currentHP / MaxHP : 0f;

            float unitFactScore = 0f;
            for (int j = 0; j < unitState.activeConditions.Length; j++)
            {
                UnitFactInstance instance = unitState.activeConditions[j];
                if (unitFactMap.TryGetValue(instance.unitFactID, out UnitFactData unitFactData))
                {
                    unitFactScore += unitFactData.tacticalValueCache;
                }
            }

            float finalUnitScore = (statScore * armorScore) * (1 + finalActionScore + unitFactScore) * hpScore;

            string factionColor = "#FFFFFF";
            if (unitState.faction == UnitFaction.PlayerParty || unitState.faction == UnitFaction.Ally)
            {
                totalPlayerScore += finalUnitScore;
                factionColor = "#00FFFF";
            }
            else if (unitState.faction == UnitFaction.Enemy)
            {
                totalEnemyScore += finalUnitScore;
                factionColor = "#FF4444";
            }

            sb.AppendLine($"<color={factionColor}><b>[单位 ID: {battleID}] 阵营: {unitState.faction}</b></color>");
            sb.AppendLine($"  ├─ 🛡️ 护甲分: <b>{armorScore:F2}</b>");
            sb.AppendLine($"  ├─ ⚔️ 属性分: <b>{statScore:F2}</b>");
            sb.AppendLine($"  ├─ 🏃 行动分: <b>{finalActionScore:F2}</b> (原始: {actionScore:F2}, 本轮未行动: {hasUnfinishedTurnThisRound})");
            sb.AppendLine($"  ├─ ❤️ 血量分: <b>{hpScore:F2}</b> (当前/最大: {unitState.currentHP}/{MaxHP}, 占比: {hpRatio:P1})");
            sb.AppendLine($"  ├─ ❇️ 状态分: <b>{unitFactScore:F2}</b>");
            sb.AppendLine($"  └─ 👉 <b>总计战术价值: {finalUnitScore:F2}</b>");
            sb.AppendLine("--------------------------------------------------");
        }

        sb.AppendLine("\n<color=#FFFF00><b>=== 🏆 盘面阵营局势汇总 ===</b></color>");
        sb.AppendLine($"🔵 玩家阵营 (Player+Ally) 总分: <b>{totalPlayerScore:F2}</b>");
        sb.AppendLine($"🔴 敌方阵营 (Enemy) 总分: <b>{totalEnemyScore:F2}</b>");

        float advantage = totalPlayerScore - totalEnemyScore;
        string advantageStr = advantage > 0 ? "玩家优势" : (advantage < 0 ? "敌方优势" : "均势");
        sb.AppendLine($"⚖️ 当前局势差值: <b>{Mathf.Abs(advantage):F2} ({advantageStr})</b>");

        Debug.Log(sb.ToString());
    }
}