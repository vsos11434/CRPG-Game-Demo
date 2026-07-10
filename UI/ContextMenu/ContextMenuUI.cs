using System;
using System.Collections.Generic;
using UnityEngine;

public class ContextMenuUI : MonoBehaviour
{
    public static ContextMenuUI Instance;

    [Header("UI 引用")]
    public GameObject menuPanel; public GameObject itemPrefab; public Transform itemsParent;

    private List<ContextMenuItemUI> activeItems = new List<ContextMenuItemUI>();

    public struct Option
    {
        public string text;
        public Action action;
        public bool isInteractable;
    }

    private void Awake()
    {
        Instance = this;
        Hide();
    }

    private void OnEnable()
    {
        EventManager.OnAllUICloseRequested += Hide;

        EventManager.OnCancel_HighPriority += HandleCancelIntended;
        EventManager.OnConfirm_UI += HandleConfirmIntended;
    }

    private void OnDisable()
    {
        EventManager.OnAllUICloseRequested -= Hide;

        EventManager.OnCancel_HighPriority -= HandleCancelIntended;
        EventManager.OnConfirm_UI -= HandleConfirmIntended;
    }

    public void Show(Vector2 mousePosition, List<Option> options)
    {
        if (options == null || options.Count == 0) return;

        foreach (var item in activeItems)
        {
            Destroy(item.gameObject);
        }
        activeItems.Clear();

        foreach (var opt in options)
        {
            GameObject go = Instantiate(itemPrefab, itemsParent);
            ContextMenuItemUI itemUI = go.GetComponent<ContextMenuItemUI>();

            itemUI.Init(opt.text, () =>
{
    opt.action?.Invoke();
    Hide();
}, opt.isInteractable);

            activeItems.Add(itemUI);
        }

        menuPanel.SetActive(true);
        gameObject.SetActive(true);

        RectTransform rect = menuPanel.GetComponent<RectTransform>();

        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

        float menuWidth = rect.rect.width * rect.lossyScale.x;
        float menuHeight = rect.rect.height * rect.lossyScale.y;

        float pivotX = (mousePosition.x + menuWidth > Screen.width) ? 1f : 0f;

        float pivotY = (mousePosition.y - menuHeight < 0f) ? 0f : 1f;

        rect.pivot = new Vector2(pivotX, pivotY);

        rect.position = mousePosition;
    }

    public void Hide()
    {
        if (menuPanel != null) menuPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    private void HandleCancelIntended(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || !gameObject.activeInHierarchy) return;

        Hide();

        args.Handled = true;
    }

    private void HandleConfirmIntended(EventManager.InputIntentEventArgs args)
    {
        if (args.Handled || menuPanel == null || !gameObject.activeInHierarchy) return;

        if (PlayerInputManager.Instance != null)
        {
            Vector2 pointerPos = PlayerInputManager.Instance.GetPointerPosition();

            if (!RectTransformUtility.RectangleContainsScreenPoint(menuPanel.GetComponent<RectTransform>(), pointerPos))
            {
                Hide();
                args.Handled = true;
            }
        }
    }
}