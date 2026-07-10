using System;
using UnityEngine;

public class ProjectileVisual : MonoBehaviour
{
    [Header("参数设置")]
    public float moveSpeed = 10f; public float arcHeight = 2f;

    private Vector3 startPos;
    private Vector3 targetPos;
    private SpriteRenderer spriteRenderer;
    private Action onHitCallback; private float totalDistance;
    private float progress;
    private bool isFlying = false;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
    }

    public void Setup(Vector3 start, Vector3 end, Sprite icon, Action onHit)
    {
        this.startPos = start;
        this.targetPos = end;
        this.onHitCallback = onHit;

        if (icon != null) spriteRenderer.sprite = icon;

        totalDistance = Vector3.Distance(startPos, targetPos);

        progress = 0f;
        isFlying = true;

        transform.rotation = Quaternion.Euler(0, 0, -45);
    }

    private void Update()
    {
        if (!isFlying) return;

        progress += (Time.deltaTime * moveSpeed) / totalDistance;

        transform.position = CalculateBezierPoint(progress);

        transform.Rotate(0, 0, -360 * Time.deltaTime * 2);

        if (progress >= 1f)
        {
            isFlying = false;
            transform.position = targetPos;
            onHitCallback?.Invoke();

            Destroy(gameObject);
        }
    }

    private Vector3 CalculateBezierPoint(float t)
    {
        Vector3 p0 = startPos;
        Vector3 p2 = targetPos;
        Vector3 p1 = (p0 + p2) / 2f;
        p1.y += arcHeight;
        float u = 1 - t;
        float tt = t * t;
        float uu = u * u;

        Vector3 p = (uu * p0) + (2 * u * t * p1) + (tt * p2);
        return p;
    }
}