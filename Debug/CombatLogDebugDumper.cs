using Sirenix.OdinInspector;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace CombatLogSystem.DebugTools
{
    public class CombatLogDebugDumper : MonoBehaviour
    {
        [Button("打印所有战斗日志到控制台", ButtonSizes.Large)]
        [ContextMenu("打印所有战斗日志到控制台")]
        public void DumpAllLogsToConsole()
        {
            if (CombatLogHistorySystem.Instance == null)
            {
                Debug.LogWarning("<color=yellow>[LogDumper]</color> CombatLogHistorySystem 尚未初始化！");
                return;
            }

            FieldInfo fieldInfo = typeof(CombatLogHistorySystem).GetField("_historyBook", BindingFlags.NonPublic | BindingFlags.Instance);

            if (fieldInfo == null)
            {
                Debug.LogError("<color=red>[LogDumper]</color> 找不到 _historyBook 字段，请检查命名是否变更！");
                return;
            }

            var historyBook = fieldInfo.GetValue(CombatLogHistorySystem.Instance) as Dictionary<int, CombatLogEntryDTO>;

            if (historyBook == null || historyBook.Count == 0)
            {
                Debug.Log("<color=cyan>[LogDumper]</color> 当前时光机中没有任何战斗日志记录。");
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<b><color=#00FFFF>========== 战斗日志全记录导出 ==========</color></b>");

            var sortedLogs = historyBook.Values.OrderBy(log => log.HistoryID).ToList();

            foreach (var log in sortedLogs)
            {
                string logText = CombatLogTranslator.TranslateEntry(log);

                if (string.IsNullOrEmpty(logText)) continue;

                sb.AppendLine($"[ID:{log.HistoryID:D3}] {logText}");
            }

            sb.AppendLine("<b><color=#00FFFF>================ 导出结束 ================</color></b>");

            Debug.Log(sb.ToString());
        }
    }
}