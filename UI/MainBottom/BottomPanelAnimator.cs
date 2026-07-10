using DG.Tweening;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BottomPanelAnimator : MonoBehaviour
{
    [Header("Animation Stage")]
    public RectTransform divider;

    public HorizontalLayoutGroup mainLayout;
    public HorizontalLayoutGroup bonusLayout;
    public float dividerOffset = -60f;
    public List<CanvasGroup> extraElementsToFade;
    private Sequence currentAnimSequence; private Dictionary<RectTransform, Vector2> originalPositions = new Dictionary<RectTransform, Vector2>();

    public void PlayItemSelectionEnter(ActionSlotUI targetSlot, List<ActionSlotUI> activeSlots, Action onComplete)
    {
        currentAnimSequence?.Kill();
        currentAnimSequence = DOTween.Sequence();

        if (originalPositions.Count == 0)
        {
            foreach (var slot in activeSlots)
            {
                RectTransform r = slot.GetComponent<RectTransform>();
                originalPositions[r] = r.anchoredPosition;
            }
            originalPositions[divider] = divider.anchoredPosition;
        }

        mainLayout.enabled = false;
        bonusLayout.enabled = false;

        ActionSlotUI firstSlotInRow = activeSlots.Find(s => s.rowType == targetSlot.rowType);
        float targetX = firstSlotInRow != null ? originalPositions[firstSlotInRow.GetComponent<RectTransform>()].x : 0f;

        foreach (var cg in extraElementsToFade)
        {
            if (cg != null) currentAnimSequence.Join(cg.DOFade(0f, 0.2f));
        }

        foreach (var slot in activeSlots)
        {
            RectTransform rect = slot.GetComponent<RectTransform>();
            CanvasGroup cg = slot.GetComponent<CanvasGroup>();
            if (cg == null) continue;

            if (slot == targetSlot)
            {
                currentAnimSequence.Join(rect.DOAnchorPosX(targetX, 0.3f).SetEase(Ease.OutQuad));
                currentAnimSequence.Join(cg.DOFade(1f, 0.3f));
            }
            else
            {
                currentAnimSequence.Join(cg.DOFade(0f, 0.2f));
            }
        }

        currentAnimSequence.Join(divider.DOAnchorPosX(targetX + dividerOffset, 0.3f).SetEase(Ease.OutQuad));

        if (onComplete != null)
        {
            currentAnimSequence.OnComplete(() => onComplete.Invoke());
        }
    }

    public void PlayItemSelectionExit(List<ActionSlotUI> activeSlots, Action onComplete)
    {
        currentAnimSequence?.Kill();
        currentAnimSequence = DOTween.Sequence();

        foreach (var cg in extraElementsToFade)
        {
            if (cg != null) currentAnimSequence.Join(cg.DOFade(1f, 0.3f));
        }

        foreach (var slot in activeSlots)
        {
            RectTransform rect = slot.GetComponent<RectTransform>();
            CanvasGroup cg = slot.GetComponent<CanvasGroup>();

            if (originalPositions.TryGetValue(rect, out Vector2 origPos))
            {
                currentAnimSequence.Join(rect.DOAnchorPos(origPos, 0.3f).SetEase(Ease.OutQuad));
            }
            if (cg != null) currentAnimSequence.Join(cg.DOFade(1f, 0.3f));
        }

        if (originalPositions.TryGetValue(divider, out Vector2 divOrigPos))
        {
            currentAnimSequence.Join(divider.DOAnchorPos(divOrigPos, 0.3f).SetEase(Ease.OutQuad));
        }

        currentAnimSequence.OnComplete(() =>
        {
            mainLayout.enabled = true;
            bonusLayout.enabled = true;
            originalPositions.Clear();
            onComplete?.Invoke();
        });
    }

    public void PlayDynamicItemFadeIn(CanvasGroup cellCG, float delay)
    {
        if (cellCG == null) return;
        cellCG.alpha = 0f;
        cellCG.DOFade(1f, 0.15f).SetDelay(delay);
    }

    public void ForceStopAndReset()
    {
        if (currentAnimSequence != null && currentAnimSequence.IsActive())
        {
            currentAnimSequence.Kill();
        }
        currentAnimSequence = null;

        originalPositions.Clear();

        if (mainLayout != null) mainLayout.enabled = true;
        if (bonusLayout != null) bonusLayout.enabled = true;
    }
}