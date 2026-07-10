using DG.Tweening;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class DynamicPayloadDrawer : MonoBehaviour
{
    [Header("配置")]
    public float dynamicWidgetScale = 0.6f;

    [Header("引用")]
    [SerializeField] private InventoryCellUI[] preAllocatedCells;

    private Action<int> _onItemClicked;
    private BottomPanelAnimator _animator;

    public void Init(BottomPanelAnimator animator)
    {
        _animator = animator;
        if (preAllocatedCells == null || preAllocatedCells.Length == 0)
        {
            preAllocatedCells = GetComponentsInChildren<InventoryCellUI>(true);
        }
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        Debug.LogError("【内务府遇刺】DynamicPayloadDrawer 被意外销毁了！销毁时间：" + Time.frameCount);
    }

    public void Draw(List<ActionPayload> payloads, BaseAction action, Unit owner, Action<int> onClickCallback)
    {
        Clear(); _onItemClicked = onClickCallback;
        gameObject.SetActive(true);

        int cellIndex = 0;
        InventorySystem invSys = owner.GetComponent<InventorySystem>();

        foreach (var payload in payloads)
        {
            if (cellIndex >= preAllocatedCells.Length) break;

            Sprite displayIcon = null;
            int displayStack = 0;
            bool isValid = false;

            ActionConfigUtility.ActionItemConfig(action.actionID, out bool requiresItem, out bool hasOptionalItem);

            if (action.actionID == ActionID.SpellCast)
            {
                var spell = SpellRegistry.GetSpellDefinition(payload.ItemUUID);
                if (spell != null) { displayIcon = spell.icon; isValid = true; }
            }
            else if (requiresItem || hasOptionalItem)
            {
                if (invSys?.inventoryData != null)
                {
                    var invSlot = invSys.inventoryData.slots.FirstOrDefault(s => s.itemUUID == payload.ItemUUID);
                    if (!invSlot.IsEmpty && invSlot.GetItemInstance() != null)
                    {
                        displayIcon = invSlot.GetItemInstance().Icon;
                        displayStack = invSlot.stackSize;
                        isValid = true;
                    }
                }
            }

            if (!isValid) continue;

            InventoryCellUI targetCell = preAllocatedCells[cellIndex];
            GameObject widgetObj = UIPoolManager.Instance.GetWidget(targetCell.transform);
            ItemWidgetUI widgetUI = widgetObj.GetComponent<ItemWidgetUI>();

            RectTransform widgetRect = widgetUI.GetComponent<RectTransform>();
            widgetRect.SetParent(targetCell.transform, false);
            widgetRect.anchoredPosition = Vector2.zero;
            widgetRect.localScale = new Vector3(dynamicWidgetScale, dynamicWidgetScale, 1f);

            widgetUI.RenderGeneric(payload.ItemUUID, displayIcon, displayStack);
            targetCell.AssignWidget(widgetUI);

            ShinyRotationController cellGlow = targetCell.GetComponentInChildren<ShinyRotationController>(true);
            if (cellGlow != null)
            {
                cellGlow.transform.SetAsLastSibling();
                cellGlow.SetEffectActive(false);
            }

            widgetUI.isDraggable = false;
            widgetUI.allowRightClick = false; widgetUI.onLeftClickCallback = (uuid) => HandleCellClicked(uuid, targetCell);

            targetCell.gameObject.SetActive(true);

            CanvasGroup cellCG = targetCell.GetComponent<CanvasGroup>();
            if (cellCG == null) cellCG = targetCell.gameObject.AddComponent<CanvasGroup>();

            if (_animator != null) _animator.PlayDynamicItemFadeIn(cellCG, 0.3f);

            cellIndex++;
        }
    }

    private void HandleCellClicked(int uuid, InventoryCellUI cell)
    {
        foreach (var c in preAllocatedCells)
        {
            var glow = c.GetComponentInChildren<ShinyRotationController>(true);
            if (glow != null)
            {
                if (c == cell) glow.ActivateWithMode(ShinyRotationController.RotationMode.ConstantAngular);
                else glow.SetEffectActive(false);
            }
        }

        _onItemClicked?.Invoke(uuid);
    }

    public void Clear()
    {
        if (preAllocatedCells == null) return;
        foreach (var cell in preAllocatedCells)
        {
            if (cell != null)
            {
                DOTween.Kill(cell.gameObject);
                CanvasGroup cg = cell.GetComponent<CanvasGroup>();
                if (cg != null) DOTween.Kill(cg);

                cell.ClearWidget();

                var glow = cell.GetComponentInChildren<ShinyRotationController>(true);
                if (glow != null) glow.SetEffectActive(false);

                cell.gameObject.SetActive(false);
            }
        }
        gameObject.SetActive(false);
    }
}