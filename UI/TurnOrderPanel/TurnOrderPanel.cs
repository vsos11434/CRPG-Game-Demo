using System.Collections.Generic;
using UnityEngine;

public class TurnOrderPanel : MonoBehaviour
{
    [Header("=== 核心引用 ===")]
    [SerializeField, Tooltip("Scroll View 的 Content 节点")]
    private RectTransform content;

    [SerializeField, Tooltip("正常的角色头像预制体")]
    private CharacterPortraitUI portraitPrefab;

    [SerializeField, Tooltip("等待栈的间隔/占位预制体")]
    private CharacterPortraitUI waitSymbolPrefab;

    [Header("=== 排版参数 ===")]
    [SerializeField, Tooltip("头像的基础宽度（占地面积）")]
    private float baseWidth = 100f;

    [SerializeField, Tooltip("头像之间的间隔")]
    private float gap = 10f;

    [SerializeField, Tooltip("同动池放大的倍率 (需与 PortraitUI 一致)")]
    private float activeScale = 1.2f;

    [SerializeField, Tooltip("如果有人正在移动或插入，是否强制居中 ScrollRect?")]
    private bool autoScrollToFocus = false;

    [Header("=== 动画特效参数 ===")]
    [SerializeField, Tooltip("首次生成时的阶梯时间间隔 (秒)")]
    private float spawnStaggerInterval = 0.25f;

    private Dictionary<int, CharacterPortraitUI> activePortraits = new Dictionary<int, CharacterPortraitUI>();

    private Stack<CharacterPortraitUI> portraitPool = new Stack<CharacterPortraitUI>();
    private Stack<CharacterPortraitUI> waitSymbolPool = new Stack<CharacterPortraitUI>();

    public void RefreshSequence(List<PortraitUIData> newList)
    {
        List<int> keysToRemove = new List<int>();
        foreach (var kvp in activePortraits)
        {
            if (!newList.Exists(d => d.uiKey == kvp.Key))
            {
                keysToRemove.Add(kvp.Key);
            }
        }

        foreach (int key in keysToRemove)
        {
            ReturnToPool(activePortraits[key], key);
            activePortraits.Remove(key);
        }

        float currentX = 0f;

        int newlySpawnedCount = 0;

        for (int i = 0; i < newList.Count; i++)
        {
            PortraitUIData data = newList[i];

            CharacterPortraitUI ui;

            float actualWidth = data.isActiveBlock && !data.isWaitStackSymbol ? baseWidth * activeScale : baseWidth;
            float targetX = currentX + (actualWidth / 2f);
            Vector2 targetPos = new Vector2(targetX, 0);

            if (!activePortraits.TryGetValue(data.uiKey, out ui))
            {
                ui = GetFromPool(data.isWaitStackSymbol);
                activePortraits[data.uiKey] = ui;

                ui.SyncVisuals(data);

                float delay = newlySpawnedCount * spawnStaggerInterval;
                ui.InitializeSpawnSequence(targetPos, delay);

                newlySpawnedCount++;
            }
            else
            {
                ui.SyncVisuals(data);
                ui.SetTargetPosition(targetPos);
            }

            currentX += actualWidth + gap;
        }

        float totalWidth = Mathf.Max(0, currentX - gap);
        content.sizeDelta = new Vector2(totalWidth, content.sizeDelta.y);
    }

    private CharacterPortraitUI GetFromPool(bool isWaitSymbol)
    {
        Stack<CharacterPortraitUI> pool = isWaitSymbol ? waitSymbolPool : portraitPool;
        CharacterPortraitUI ui;

        if (pool.Count > 0)
        {
            ui = pool.Pop();
            ui.gameObject.SetActive(true);
        }
        else
        {
            CharacterPortraitUI prefab = isWaitSymbol ? waitSymbolPrefab : portraitPrefab;
            ui = Instantiate(prefab, content);

            ui.gameObject.SetActive(true);
        }

        ui.transform.SetAsLastSibling();
        return ui;
    }

    private void ReturnToPool(CharacterPortraitUI ui, int uiKey)
    {
        ui.gameObject.SetActive(false);
        if (uiKey == -999999)
        {
            waitSymbolPool.Push(ui);
        }
        else
        {
            portraitPool.Push(ui);
        }
    }
}