using System.Collections.Generic;
using UnityEngine;

namespace CombatLogSystem
{
    public class CombatLogHistorySystem : MonoBehaviour
    {
        public static CombatLogHistorySystem Instance { get; private set; }

        private int _nextHistoryID = 1;

        private Dictionary<int, CombatLogEntryDTO> _historyBook = new Dictionary<int, CombatLogEntryDTO>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            CombatEvent.OnCombatEnded += ClearHistory;
        }

        private void OnDisable()
        {
            CombatEvent.OnCombatEnded -= ClearHistory;
        }

        public int RegisterLog(CombatLogEntryDTO entry)
        {
            if (entry == null) return -1;

            int newID = _nextHistoryID++;
            entry.HistoryID = newID;

            _historyBook.Add(newID, entry);

            return newID;
        }

        public CombatLogEntryDTO GetLogEntry(int historyID)
        {
            if (_historyBook.TryGetValue(historyID, out CombatLogEntryDTO entry))
            {
                return entry;
            }

            Debug.LogWarning($"[CombatLogHistory] 试图查询不存在的日志条目！HistoryID: {historyID}");
            return null;
        }

        public T GetTooltipData<T>(int historyID) where T : CombatLogEntryDTO
        {
            var entry = GetLogEntry(historyID);
            return entry as T;
        }

        public void ClearHistory()
        {
            _historyBook.Clear();
            _nextHistoryID = 1;
            Debug.Log("<color=cyan>[CombatLogHistory]</color> 历史记录库已清空。");
        }
    }
}