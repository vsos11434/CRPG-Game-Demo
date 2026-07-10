using System;
using UnityEngine;

public class ItemPopupVisual : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Action onCompleteCallback;

    private float lifeTime = 1.0f; private float timer;
    private Vector3 startPos;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
    }

    public void Setup(Sprite icon, Action onComplete)
    {
        this.onCompleteCallback = onComplete;
        if (icon != null) spriteRenderer.sprite = icon;

        startPos = transform.position;
        timer = 0f;

        transform.localScale = Vector3.one * 0.8f;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        float progress = timer / lifeTime;

        if (progress >= 1f)
        {
            onCompleteCallback?.Invoke();
            Destroy(gameObject);
            return;
        }

        float heightOffset = Mathf.Sin(progress * Mathf.PI) * 0.8f;
        transform.position = startPos + Vector3.up * heightOffset;

        float wiggle = Mathf.Sin(timer * 20f) * 15f;
        transform.rotation = Quaternion.Euler(0, 0, wiggle);

        if (progress > 0.8f)
        {
            float alpha = (1f - progress) / 0.2f; Color c = spriteRenderer.color;
            c.a = alpha;
            spriteRenderer.color = c;
        }
    }
}