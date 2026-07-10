using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ContextMenuItemUI : MonoBehaviour
{
    public TextMeshProUGUI actionText;
    public Button button;

    public void Init(string text, Action onClickAction, bool isInteractable)
    {
        actionText.text = text;

        button.interactable = isInteractable;

        actionText.color = isInteractable ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);

        button.onClick.RemoveAllListeners();
        if (isInteractable)
        {
            button.onClick.AddListener(() =>
            {
                onClickAction?.Invoke();
            });
        }
    }
}