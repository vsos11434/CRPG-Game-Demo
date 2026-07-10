using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(ScrollRect))]
public class ScrollSnapper : MonoBehaviour, IEndDragHandler, IBeginDragHandler
{
    [Header("吸附配置")]
    [Tooltip("子物体的标准高度")]
    public float itemHeight = 150f;

    [Tooltip("VerticalLayoutGroup 中的 Spacing")]
    public float spacing = 10f;

    [Tooltip("吸附回弹的动画速度")]
    public float snapSpeed = 10f;

    private ScrollRect _scrollRect;
    private RectTransform _content;
    private Coroutine _snapCoroutine;
    private bool _isDragging = false;

    private float StepSize => itemHeight + spacing;

    private void Awake()
    {
        _scrollRect = GetComponent<ScrollRect>();
        _content = _scrollRect.content;

        _scrollRect.inertia = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _isDragging = true;
        if (_snapCoroutine != null)
        {
            StopCoroutine(_snapCoroutine);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _isDragging = false;

        float currentY = _content.anchoredPosition.y;

        int targetIndex = Mathf.RoundToInt(currentY / StepSize);

        float viewportHeight = _scrollRect.viewport != null ? _scrollRect.viewport.rect.height : GetComponent<RectTransform>().rect.height;

        int visibleItemsCount = Mathf.FloorToInt(viewportHeight / StepSize);

        int maxIndex = Mathf.Max(0, _content.childCount - visibleItemsCount);
        targetIndex = Mathf.Clamp(targetIndex, 0, maxIndex);

        float targetY = targetIndex * StepSize;

        _snapCoroutine = StartCoroutine(SmoothSnap(targetY));
    }

    private IEnumerator SmoothSnap(float targetY)
    {
        while (Mathf.Abs(_content.anchoredPosition.y - targetY) > 0.1f)
        {
            if (_isDragging) yield break;
            float newY = Mathf.Lerp(_content.anchoredPosition.y, targetY, Time.deltaTime * snapSpeed);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, newY);

            yield return null;
        }

        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, targetY);
    }
}