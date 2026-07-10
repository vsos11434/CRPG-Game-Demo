using Coffee.UIEffects;
using UnityEngine;

[RequireComponent(typeof(UIShiny))]
[RequireComponent(typeof(RectTransform))]
public class ShinyRotationController : MonoBehaviour
{
    public enum RotationMode
    {
        ConstantAngular, ConstantLinear
    }

    [Header("Rotation Settings")]
    public RotationMode currentMode = RotationMode.ConstantLinear;

    [Tooltip("【匀角速度模式】的速度 (度/秒)。例如 180 表示1秒转半圈")]
    public float angularSpeed = 135f;

    [Tooltip("【匀线速度模式】的速度 (圈/秒)。例如 1 表示1秒跑完一整圈")]
    public float linearSpeed = 0.1f;

    private UIShiny uiShiny;
    private RectTransform rectTransform;

    private float linearProgress = 0f;
    private float currentAngle = 0f;

    private void Awake()
    {
        uiShiny = GetComponent<UIShiny>();
        rectTransform = GetComponent<RectTransform>();

        currentAngle = uiShiny.rotation;
        linearProgress = currentAngle / 360f;
    }

    private void Update()
    {
        if (uiShiny == null) return;

        if (currentMode == RotationMode.ConstantAngular)
        {
            currentAngle += angularSpeed * Time.deltaTime;
            currentAngle %= 360f;
            if (currentAngle < 0) currentAngle += 360f;

            uiShiny.rotation = currentAngle;

            linearProgress = currentAngle / 360f;
        }
        else if (currentMode == RotationMode.ConstantLinear)
        {
            linearProgress += linearSpeed * Time.deltaTime;
            linearProgress %= 1f;
            if (linearProgress < 0) linearProgress += 1f;

            uiShiny.rotation = GetDynamicLinearAngle(linearProgress);

            currentAngle = uiShiny.rotation;
        }
    }

    private float GetDynamicLinearAngle(float t)
    {
        float w = rectTransform.rect.width;
        float h = rectTransform.rect.height;
        float perimeter = 2f * w + 2f * h;
        float d = t * perimeter;
        float x = 0f, y = 0f;

        float step1 = h / 2f; float step2 = step1 + w; float step3 = step2 + h; float step4 = step3 + w;
        if (d <= step1)
        {
            x = w / 2f;
            y = d;
        }
        else if (d <= step2)
        {
            x = w / 2f - (d - step1);
            y = h / 2f;
        }
        else if (d <= step3)
        {
            x = -w / 2f;
            y = h / 2f - (d - step2);
        }
        else if (d <= step4)
        {
            x = -w / 2f + (d - step3);
            y = -h / 2f;
        }
        else
        {
            x = w / 2f;
            y = -h / 2f + (d - step4);
        }

        return Mathf.Atan2(y, x) * Mathf.Rad2Deg;
    }

    public void SetRotating(bool isRotating)
    {
        this.enabled = isRotating;
    }

    public void SetEffectActive(bool isActive)
    {
        gameObject.SetActive(isActive);
    }

    public void ActivateWithMode(RotationMode mode)
    {
        currentMode = mode;
        gameObject.SetActive(true);
        this.enabled = true;
    }
}