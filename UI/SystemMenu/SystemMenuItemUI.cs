using System;
using UnityEngine;
using UnityEngine.UI;

public class SystemMenuItemUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Button _button;

    [SerializeField] private LocalizedText _localizedText;

    private MenuActionType _actionType;

    private Action<MenuActionType> _onClickedCallback;

    public void Initialize(SystemMenuItemData data, Action<MenuActionType> onClicked)
    {
        _actionType = data.ActionType;
        _onClickedCallback = onClicked;

        if (_localizedText != null)
        {
            _localizedText.textKey = data.LocalizationKey;
            _localizedText.UpdateText();
        }

        _button.interactable = data.IsInteractable;

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(OnButtonClicked);
    }

    private void OnButtonClicked()
    {
        _onClickedCallback?.Invoke(_actionType);
    }

    public float GetPreferredFontSize()
    {
        if (_localizedText != null)
        {
            return _localizedText.GetAutoSizedFontSize();
        }
        return float.MaxValue;
    }

    public void SetUnifiedFontSize(float size)
    {
        if (_localizedText != null)
        {
            _localizedText.SetFixedFontSize(size);
        }
    }
}