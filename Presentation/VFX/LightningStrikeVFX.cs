using System.Collections;
using UnityEngine;

public class LightningStrikeVFX : MonoBehaviour
{
    [Header("Sprites (直接拖入切好的精灵图片)")]
    public Sprite[] headSprites;

    public Sprite[] bodySprites;

    [Header("Generation Settings (生成设置)")]
    [Tooltip("闪电身体的节数")]
    public int bodySegmentCount = 20;

    [Header("Animation Phase 1: Spawn (生成阶段)")]
    [Tooltip("每节身体生成的间隔时间 (秒)，控制闪电劈下的速度")]
    public float spawnInterval = 0.015f;

    [Tooltip("闪电最亮时的初始透明度 (0~1)")]
    [Range(0f, 1f)]
    public float maxAlpha = 1.0f;

    [Header("Animation Phase 2: Hold & Subtle Fade (停留与阶梯衰减阶段)")]
    [Tooltip("闪电生成完毕后的整体停留时间 (秒)")]
    public float holdDuration = 2.0f;

    [Tooltip("在停留期间，阶梯式降低的透明度量")]
    [Range(0f, 1f)]
    public float subtleAlphaDrop = 0.25f;

    [Header("Animation Phase 3: Rapid Fade (断崖式消失阶段)")]
    [Tooltip("最后整体断崖式下滑直至消失的耗时 (秒)")]
    public float rapidFadeDuration = 0.1f;

    [Header("Sorting Settings (层级设置)")]
    [Tooltip("填入你在 Unity 里设置的 Sorting Layer 名字")]
    public string sortingLayerName = "Airborne";

    public int orderInLayer = 10;

    public void SpawnLightning(Node2D targetNode)
    {
        if (targetNode == null || headSprites.Length == 0 || bodySprites.Length == 0) return;

        StartCoroutine(LightningAnimationRoutine(targetNode.worldPosition));
    }

    private IEnumerator LightningAnimationRoutine(Vector3 hitPos)
    {
        GameObject lightningRoot = new GameObject("Lightning_VFX");
        lightningRoot.transform.position = hitPos;

        SpriteRenderer[] allRenderers = new SpriteRenderer[bodySegmentCount + 1];

        Sprite randomHead = headSprites[Random.Range(0, headSprites.Length)];
        allRenderers[0] = CreateSpriteObj(randomHead, hitPos, lightningRoot.transform, "Head");
        float headHeight = randomHead.bounds.size.y;
        float segmentHeight = bodySprites[0].bounds.size.y;

        for (int i = 0; i < bodySegmentCount; i++)
        {
            Sprite randomBody = bodySprites[Random.Range(0, bodySprites.Length)];
            Vector3 spawnPos = hitPos + Vector3.up * (headHeight + (i * segmentHeight));
            allRenderers[i + 1] = CreateSpriteObj(randomBody, spawnPos, lightningRoot.transform, $"Body_{i}");
        }

        for (int i = bodySegmentCount; i >= 0; i--)
        {
            if (allRenderers[i] != null)
            {
                SetAlpha(allRenderers[i], maxAlpha);
            }
            yield return new WaitForSeconds(spawnInterval);
        }

        float stepWaitDuration = holdDuration / (bodySegmentCount + 1);

        for (int i = 0; i <= bodySegmentCount; i++)
        {
            if (allRenderers[i] != null)
            {
                SetAlpha(allRenderers[i], maxAlpha - subtleAlphaDrop);
            }
            yield return new WaitForSeconds(stepWaitDuration);
        }

        float fadeTimer = 0f;
        float currentStartAlpha = maxAlpha - subtleAlphaDrop;
        while (fadeTimer < rapidFadeDuration)
        {
            fadeTimer += Time.deltaTime;
            float progress = fadeTimer / rapidFadeDuration;
            float currentAlpha = Mathf.Lerp(currentStartAlpha, 0f, progress);

            for (int i = 0; i <= bodySegmentCount; i++)
            {
                if (allRenderers[i] != null)
                {
                    SetAlpha(allRenderers[i], currentAlpha);
                }
            }
            yield return null;
        }

        if (lightningRoot != null)
        {
            Destroy(lightningRoot);
        }
    }

    private SpriteRenderer CreateSpriteObj(Sprite sprite, Vector3 pos, Transform parent, string objName)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.position = pos;
        obj.transform.SetParent(parent);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = orderInLayer;

        SetAlpha(sr, 0f);

        return sr;
    }

    private void SetAlpha(SpriteRenderer sr, float alpha)
    {
        Color c = sr.color;
        c.a = Mathf.Clamp01(alpha);
        sr.color = c;
    }
}