using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

public class RenderOrderInputManager : MonoBehaviour
{
    [Header("核心引用与配置")]
    [Tooltip("缓存主相机，避免频繁调用 Camera.main")]
    [SerializeField] private Camera _mainCamera;

    [Tooltip("预分配的碰撞体数组大小，建议根据鼠标位置可能堆叠的最多物体数设置")]
    [SerializeField] private int _maxColliders = 8;

    [Tooltip("只检测这个 LayerMask 里的物体！把纸娃娃和可交互物体放到特定 Layer 中！")]
    [SerializeField] private LayerMask _interactableLayerMask;

    private Collider2D[] _hitResults;
    private ContactFilter2D _contactFilter;

    private HoverOutliner _currentHovered;

    private void Awake()
    {
        if (_mainCamera == null) _mainCamera = Camera.main;

        _hitResults = new Collider2D[_maxColliders];

        int outlineLayer = LayerMask.NameToLayer("OutlineMask");
        if (outlineLayer != -1)
        {
            _interactableLayerMask |= (1 << outlineLayer);
        }

        _contactFilter = new ContactFilter2D();
        _contactFilter.useTriggers = true;
        _contactFilter.useLayerMask = true;
        _contactFilter.SetLayerMask(_interactableLayerMask);
    }

    private void Update()
    {
        if (_mainCamera == null)
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null) return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            ClearHoverState();
            return;
        }

        Vector2 mouseWorldPos = _mainCamera.ScreenToWorldPoint(Input.mousePosition);

        int hitCount = Physics2D.OverlapPoint(mouseWorldPos, _contactFilter, _hitResults);

        HoverOutliner topTarget = null;
        long highestScore = long.MinValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hitCollider = _hitResults[i];

            if (hitCollider.TryGetComponent<HoverOutliner>(out var outliner))
            {
                long score = CalculateSortingScore(outliner.gameObject);
                if (score > highestScore)
                {
                    highestScore = score;
                    topTarget = outliner;
                }
            }
        }

        if (_currentHovered != topTarget)
        {
            if (_currentHovered != null) _currentHovered.SetHover(false);
            _currentHovered = topTarget;
            if (_currentHovered != null) _currentHovered.SetHover(true);
        }
    }

    private void ClearHoverState()
    {
        if (_currentHovered != null)
        {
            _currentHovered.SetHover(false);
            _currentHovered = null;
        }
    }

    private long CalculateSortingScore(GameObject targetObj)
    {
        if (targetObj.TryGetComponent<SortingGroup>(out var sortingGroup))
        {
            return CalculateScore(sortingGroup.sortingLayerID, sortingGroup.sortingOrder, targetObj.transform.position.y);
        }

        if (targetObj.TryGetComponent<Renderer>(out var renderer))
        {
            return CalculateScore(renderer.sortingLayerID, renderer.sortingOrder, targetObj.transform.position.y);
        }

        var childRenderer = targetObj.GetComponentInChildren<Renderer>();
        if (childRenderer != null)
        {
            return CalculateScore(childRenderer.sortingLayerID, childRenderer.sortingOrder, targetObj.transform.position.y);
        }

        return long.MinValue;
    }

    private long CalculateScore(int sortingLayerID, int sortingOrder, float positionY)
    {
        long score = (long)SortingLayer.GetLayerValueFromID(sortingLayerID) * 1000000;
        score += (long)sortingOrder * 10000;
        score -= (long)(positionY * 100f);
        return score;
    }
}