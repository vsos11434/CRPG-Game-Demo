using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [Header("本地化配置")]
    [TextKey] public string textKey;

    private TMP_Text _textComponent;
    private object[] _currentArgs;

    private void Awake()
    {
        _textComponent = GetComponent<TMP_Text>();
    }

    private void Start()
    {
        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged += RefreshText;
            RefreshText();
        }
    }

    private void OnDestroy()
    {
        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged -= RefreshText;
        }
    }

    private void RefreshText()
    {
        UpdateText(_currentArgs);
    }

    public void UpdateText()
    {
        UpdateText(null);
    }

    public void UpdateText(params object[] args)
    {
        if (string.IsNullOrEmpty(textKey)) return;

        if (_textComponent == null) _textComponent = GetComponent<TMP_Text>();

        _currentArgs = args;

        if (LocalizationManager.Instance != null)
        {
            TMP_FontAsset currentFont = LocalizationManager.Instance.GetCurrentFontAsset();
            if (currentFont != null && _textComponent.font != currentFont)
            {
                _textComponent.font = currentFont;
            }

            if (args == null || args.Length == 0)
            {
                _textComponent.text = LocalizationManager.Instance.GetText(textKey);
            }
            else
            {
                _textComponent.text = LocalizationManager.Instance.GetFormatText(textKey, args);
            }
        }
    }

    public float GetAutoSizedFontSize()
    {
        if (_textComponent == null) return float.MaxValue;

        _textComponent.enableAutoSizing = true;
        _textComponent.ForceMeshUpdate(); return _textComponent.fontSize;
    }

    public void SetFixedFontSize(float size)
    {
        if (_textComponent == null) return;

        _textComponent.enableAutoSizing = false;
        _textComponent.fontSize = size;
    }
}