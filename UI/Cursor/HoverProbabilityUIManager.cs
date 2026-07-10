using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class HoverProbabilityUIManager : MonoBehaviour
{
    [Header("层级配置")]
    [Tooltip("请把 Canvas 下准备放数字的父物体拖进来")]
    [SerializeField] private RectTransform uiParent;

    [SerializeField] private GameObject probabilityPrefab;

    [Header("视觉与坐标配置")]
    [SerializeField] private Vector2 screenOffset = new Vector2(0, 80f); [SerializeField] private float hoverDelay = 0.1f;

    private Stack<GameObject> _pool = new Stack<GameObject>();
    private Dictionary<Transform, RectTransform> _trackedElements = new Dictionary<Transform, RectTransform>();
    private List<GameObject> _activePoolList = new List<GameObject>();

    private Camera _mainCam;

    private void Awake()
    {
        _mainCam = Camera.main;
        for (int i = 0; i < 5; i++) CreateNewElementToPool();
    }

    private void OnEnable()
    {
        EventManager.OnActionProbabilityEvaluated += HandleShowProbabilities;
        EventManager.OnActionProbabilityCleared += HandleClearUI;
    }

    private void OnDisable()
    {
        EventManager.OnActionProbabilityEvaluated -= HandleShowProbabilities;
        EventManager.OnActionProbabilityCleared -= HandleClearUI;
        HandleClearUI();
    }

    private void HandleShowProbabilities(Dictionary<int, float> probabilities)
    {
        HandleClearUI();

        foreach (var kvp in probabilities)
        {
            Unit unit = TurnManager.Instance.GetAvatarByBattleID(kvp.Key);
            if (unit == null || unit.GetStateRef().isDead) continue;

            GameObject uiElement = GetElementFromPool();
            RectTransform rect = uiElement.GetComponent<RectTransform>();

            rect.SetParent(uiParent, false);

            TextMeshProUGUI textComp = uiElement.GetComponentInChildren<TextMeshProUGUI>();
            if (textComp != null)
            {
                textComp.text = $"{Mathf.RoundToInt(kvp.Value * 100)}%";
                textComp.color = kvp.Value >= 0.7f ? Color.green : (kvp.Value <= 0.3f ? Color.red : Color.white);
            }

            uiElement.SetActive(true);
            _trackedElements.Add(unit.transform, rect);
            _activePoolList.Add(uiElement);
        }
    }

    private void LateUpdate()
    {
        if (_trackedElements.Count == 0) return;

        foreach (var track in _trackedElements)
        {
            if (track.Key == null) continue;

            Vector2 screenPos = _mainCam.WorldToScreenPoint(track.Key.position);

            track.Value.position = screenPos + screenOffset;
        }
    }

    private void HandleClearUI()
    {
        foreach (var obj in _activePoolList)
        {
            obj.SetActive(false);
            _pool.Push(obj);
        }
        _activePoolList.Clear();
        _trackedElements.Clear();
    }

    private void CreateNewElementToPool()
    {
        GameObject obj = Instantiate(probabilityPrefab, uiParent);
        obj.SetActive(false);
        _pool.Push(obj);
    }

    private GameObject GetElementFromPool()
    {
        if (_pool.Count == 0) CreateNewElementToPool();
        return _pool.Pop();
    }
}