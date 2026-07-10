using Sirenix.OdinInspector;
using System.Collections;
using UIGuild;
using UnityEngine;
using UnityEngine.UI;

namespace CombatLogSystem
{
    [UIRoute(UIContext.Combat, autoOpen: true)]
    public class CombatLogUIPanel : MonoBehaviour, IUIContract
    {
        [field: SerializeField, LabelText("UI 层级")]
        public UILayer UILayer { get; set; }

        [field: SerializeField, LabelText("UI GameObject")]
        public GameObject GameObject { get; set; }

        [field: SerializeField, LabelText("UI Transform")]
        public Transform Transform { get; set; }

        [field: SerializeField, LabelText("UI IsEscapable")]
        public bool IsEscapable { get; set; } = false;

        [Header("UI 引用")]
        public ScrollRect scrollRect;

        public RectTransform contentParent;
        public GameObject logEntryPrefab; public Image backgroundPanel;

        [Header("最小化淡出配置")]
        public bool isMinimized = true;

        public float showDuration = 3.5f; public float fadeDuration = 1.0f;
        private CanvasGroup _canvasGroup;
        private Coroutine _fadeCoroutine;

        private void OnEnable()
        {
            CombatEvent.OnCombatLogPrintRequested += HandleLogPrintRequest;
        }

        private void OnDisable()
        {
            CombatEvent.OnCombatLogPrintRequested -= HandleLogPrintRequest;
        }

        public void Open()
        {
            if (this == null) return;
            gameObject.SetActive(true);
        }

        public void Close()
        {
            if (this == null) return;
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (this == null) return;
        }

        private void HandleLogPrintRequest(int historyID)
        {
            if (CombatLogHistorySystem.Instance == null) Debug.LogError("HistorySystem 是空的！");
            if (logEntryPrefab == null) Debug.LogError("logEntryPrefab 没有挂载！");
            if (contentParent == null) Debug.LogError("contentParent 没有挂载！");
            if (scrollRect == null) Debug.LogError("scrollRect 没有挂载！");

            CombatLogEntryDTO dto = CombatLogHistorySystem.Instance.GetLogEntry(historyID);
            if (dto == null) return;

            if (dto.EntryType == LogEntryType.Action)
            {
                ActionLogDTO actionDto = dto as ActionLogDTO;
                if (actionDto != null && actionDto.ActionID == ActionID.None)
                {
                    return;
                }
            }

            GameObject newEntryObj = Instantiate(logEntryPrefab, contentParent);

            LogEntryItem item = newEntryObj.GetComponent<LogEntryItem>();
            if (item != null)
            {
                item.Initialize(historyID);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentParent);
            scrollRect.verticalNormalizedPosition = 0f;
        }

        public void ToggleMinimizeState(bool minimize)
        {
            isMinimized = minimize;
            ApplyViewState();
        }

        private void ApplyViewState()
        {
            if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);

            if (isMinimized)
            {
                backgroundPanel.enabled = false;
                scrollRect.enabled = false;
                _canvasGroup.alpha = 0f; _canvasGroup.interactable = false;
            }
            else
            {
                backgroundPanel.enabled = true;
                scrollRect.enabled = true;
                _canvasGroup.alpha = 1f;
                _canvasGroup.interactable = true;
            }
        }

        private void WakeUpMiniLog()
        {
            if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);

            _canvasGroup.alpha = 1f;
            _fadeCoroutine = StartCoroutine(FadeOutRoutine());
        }

        private IEnumerator FadeOutRoutine()
        {
            yield return new WaitForSeconds(showDuration);

            float timer = 0f;
            while (timer < fadeDuration)
            {
                timer += Time.deltaTime;
                _canvasGroup.alpha = Mathf.Lerp(1f, 0f, timer / fadeDuration);
                yield return null;
            }

            _canvasGroup.alpha = 0f;
        }
    }
}