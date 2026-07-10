using Sirenix.OdinInspector;
using TMPro;
using UIGuild;
using UnityEngine;
using UnityEngine.UI;

namespace CombatLogSystem
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    [UIRoute(UIContext.Global, autoOpen: false)]
    public class TooltipUIPanel : MonoBehaviour, IUIContract
    {
        [field: SerializeField, LabelText("UI 层级")]
        public UILayer UILayer { get; set; }

        [field: SerializeField, LabelText("UI GameObject")]
        public GameObject GameObject { get; set; }

        [field: SerializeField, LabelText("UI Transform")]
        public Transform Transform { get; set; }

        [field: SerializeField, LabelText("UI IsEscapable")]
        public bool IsEscapable { get; set; } = false;

        [Header("UI 核心组件绑定")]
        [SerializeField] private TextMeshProUGUI headerTitle;

        [SerializeField] private RectTransform contentParent;
        [SerializeField] private Image background;

        [Header("预制体引用")]
        [SerializeField] private GameObject rowPrefab; [SerializeField] private GameObject dividerPrefab;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;

        private BaseTooltipData _lastInjectedData;
        private Vector2 _lastScreenPos;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            if (LocalizationManager.Instance != null)
                LocalizationManager.Instance.OnLanguageChanged += RefreshContentOnLanguageSwitch;
        }

        private void OnDisable()
        {
            if (LocalizationManager.Instance != null)
                LocalizationManager.Instance.OnLanguageChanged -= RefreshContentOnLanguageSwitch;
        }

        public void Open()
        { gameObject.SetActive(true); _canvasGroup.alpha = 1f; }

        public void Close()
        { _canvasGroup.alpha = 0f; gameObject.SetActive(false); }

        public void Refresh()
        { }

        private void RefreshContentOnLanguageSwitch()
        {
            if (_lastInjectedData != null) SetData(_lastInjectedData, _lastScreenPos);
        }

        public void SetData(BaseTooltipData data, Vector2 screenPosition)
        {
            _lastInjectedData = data;
            _lastScreenPos = screenPosition;

            foreach (Transform child in contentParent) Destroy(child.gameObject);

            SyncComponentFont(headerTitle);

            switch (data)
            {
                case RollTooltipData roll: RenderRoll(roll); break;
                case DamageTooltipData dmg: RenderDamage(dmg); break;
                case HealTooltipData heal: RenderHeal(heal); break;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentParent);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rectTransform);
            AdjustPosition(screenPosition);
        }

        private void RenderRoll(RollTooltipData data)
        {
        }

        private void RenderDamage(DamageTooltipData data)
        {
        }

        private void RenderHeal(HealTooltipData data)
        {
        }

        private void AddRow(string keyOrText, string value, Color? color = null)
        {
            GameObject go = Instantiate(rowPrefab, contentParent);
            TooltipRowItem row = go.GetComponent<TooltipRowItem>();

            string label = (keyOrText.Contains("<")) ? keyOrText : LocalizationManager.Instance.GetText(keyOrText);
            row.SetContent(label, value);

            if (color.HasValue) row.SetColor(color.Value);

            foreach (var tmp in go.GetComponentsInChildren<TextMeshProUGUI>()) SyncComponentFont(tmp);
        }

        private void AddDivider() => Instantiate(dividerPrefab, contentParent);

        private void SyncComponentFont(TextMeshProUGUI tmp)
        {
            var font = LocalizationManager.Instance.GetCurrentFontAsset();
            if (font != null && tmp.font != font) tmp.font = font;
        }

        private void AdjustPosition(Vector2 pos)
        {
            float px = pos.x / Screen.width > 0.5f ? 1.05f : -0.05f;
            float py = pos.y / Screen.height > 0.5f ? 1.05f : -0.05f;
            _rectTransform.pivot = new Vector2(px, py);
            _rectTransform.position = pos;
        }
    }
}