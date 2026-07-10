using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasScaler))]
public class PixelPerfectCanvasScaler : MonoBehaviour
{
    [Header("你的设计基准高度 (比如 360, 720, 1080)")]
    public int referenceHeight = 1080;

    private CanvasScaler canvasScaler;
    private int lastScreenHeight = 0;

    private void Awake()
    {
        canvasScaler = GetComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        UpdateScale();
    }

    private void Update()
    {
        if (Screen.height != lastScreenHeight)
        {
            UpdateScale();
        }
    }

    private void UpdateScale()
    {
        lastScreenHeight = Screen.height;

        int scaleFactor = Mathf.Max(1, Mathf.FloorToInt((float)Screen.height / referenceHeight));

        canvasScaler.scaleFactor = scaleFactor;
    }
}