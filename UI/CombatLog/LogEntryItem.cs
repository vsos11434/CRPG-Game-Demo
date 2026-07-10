using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CombatLogSystem
{
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class LogEntryItem : MonoBehaviour, IPointerClickHandler, ISubmitHandler, ISelectHandler
    {
        private TextMeshProUGUI _textComponent;
        private RectTransform _rectTransform;

        private int _historyID = -1;

        private int _associatedHistoryID;

        private void Awake()
        {
            _textComponent = GetComponent<TextMeshProUGUI>();
            _rectTransform = GetComponent<RectTransform>();
        }

        private void OnEnable()
        {
            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged += RefreshTranslation;
            }
        }

        private void OnDisable()
        {
            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged -= RefreshTranslation;
            }
        }

        public void Initialize(int historyID)
        {
            _historyID = historyID;
            RefreshTranslation();
        }

        private void RefreshTranslation()
        {
            if (_historyID == -1) return;

            var currentFont = LocalizationManager.Instance.GetCurrentFontAsset();
            if (currentFont != null && _textComponent.font != currentFont)
            {
                _textComponent.font = currentFont;
            }

            var dto = CombatLogHistorySystem.Instance.GetLogEntry(_historyID);
            if (dto != null)
            {
                _textComponent.text = CombatLogTranslator.TranslateEntry(dto);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            int linkIndex = TMP_TextUtilities.FindIntersectingLink(_textComponent, eventData.position, eventData.pressEventCamera);
            if (linkIndex != -1)
            {
                TMP_LinkInfo linkInfo = _textComponent.textInfo.linkInfo[linkIndex];
                string linkID = linkInfo.GetLinkID();
                EventManager.TriggerLinkActivated(linkID, eventData.position);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (_associatedHistoryID != -1)
            {
                string dummyLink = $"Row_{_associatedHistoryID}";
                EventManager.TriggerLinkActivated(dummyLink, _rectTransform.position);
            }
        }
    }
}