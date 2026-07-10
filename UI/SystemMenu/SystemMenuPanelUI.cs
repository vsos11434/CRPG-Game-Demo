using System;
using System.Collections.Generic;
using UnityEngine;

public class SystemMenuPanelUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("整个菜单的根节点（包含背景和Pivot）")]
    [SerializeField] private GameObject _menuRootObject;

    [Tooltip("按钮的父节点起点")]
    [SerializeField] private RectTransform _menuItemPivot;

    [Tooltip("按钮的 Prefab")]
    [SerializeField] private SystemMenuItemUI _menuItemPrefab;

    [Header("Manual Layout Settings")]
    [Tooltip("第一个按钮相对于 Pivot 的初始偏移位置")]
    [SerializeField] private Vector2 _startOffset = new Vector2(0, 0);

    [Tooltip("垂直方向上每个按钮的间距 (通常为负数，表示向下排布)")]
    [SerializeField] private float _verticalSpacing = -80f;

    [Tooltip("水平方向上的偏移 (如果是斜向排布可以调整这个)")]
    [SerializeField] private float _horizontalSpacing = 0f;

    private List<SystemMenuItemUI> _activeItems = new List<SystemMenuItemUI>();

    private void Awake()
    {
        if (_menuRootObject != null)
        {
            _menuRootObject.SetActive(false);
        }
    }

    public void ShowMenu(List<SystemMenuItemData> dataList, Action<MenuActionType> onClickAction)
    {
        _menuRootObject.SetActive(true);

        ClearItems();

        for (int i = 0; i < dataList.Count; i++)
        {
            SystemMenuItemUI newItem = Instantiate(_menuItemPrefab, _menuItemPivot);

            newItem.Initialize(dataList[i], onClickAction);

            RectTransform rectTrans = newItem.GetComponent<RectTransform>();
            if (rectTrans != null)
            {
                float posX = _startOffset.x + (i * _horizontalSpacing);
                float posY = _startOffset.y + (i * _verticalSpacing);

                rectTrans.anchoredPosition = new Vector2(posX, posY);
            }

            _activeItems.Add(newItem);
        }

        SyncFontSizeAcrossItems();
    }

    private void SyncFontSizeAcrossItems()
    {
        if (_activeItems.Count == 0) return;

        float minFontSize = float.MaxValue;

        foreach (var item in _activeItems)
        {
            float size = item.GetPreferredFontSize();
            if (size < minFontSize)
            {
                minFontSize = size;
            }
        }

        if (minFontSize < float.MaxValue)
        {
            foreach (var item in _activeItems)
            {
                item.SetUnifiedFontSize(minFontSize);
            }
        }
    }

    public void HideMenu()
    {
        if (_menuRootObject != null)
        {
            _menuRootObject.SetActive(false);
        }
        ClearItems();
    }

    private void ClearItems()
    {
        foreach (var item in _activeItems)
        {
            if (item != null)
            {
                Destroy(item.gameObject);
            }
        }
        _activeItems.Clear();
    }
}