using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Renderer))]
public class HoverOutliner : MonoBehaviour
{
    [Header("描边图层设置")]
    public string outlineLayerName = "OutlineMask";

    [Header("个性化外观设置")]
    [Tooltip("当前物体被悬停时的描边颜色")]
    public Color hoverColor = Color.yellow;

    [Tooltip("呼吸闪烁的速度。设为0表示常亮无呼吸")]
    [Range(0f, 15f)] public float breathSpeed = 5f;

    public static int ActiveHoverCount { get; private set; } = 0;

    private int _outlineLayerId;
    private MaterialPropertyBlock _propBlock;

    private bool _isHovered = false;

    private static readonly int MaskColorId = Shader.PropertyToID("_MaskColor");
    private static readonly int BreathSpeedId = Shader.PropertyToID("_DynamicBreathSpeed");

    private Dictionary<GameObject, int> _originalLayerDict = new Dictionary<GameObject, int>();

    private void Awake()
    {
        _propBlock = new MaterialPropertyBlock();
        _outlineLayerId = LayerMask.NameToLayer(outlineLayerName);
    }

    private void OnDisable()
    {
        if (_isHovered)
        {
            ForceClearHoverState();
        }
    }

    public void SetHover(bool active)
    {
        if (_isHovered == active) return;
        _isHovered = active;

        if (active)
        {
            ApplyOutline();
            ActiveHoverCount++;
        }
        else
        {
            RemoveOutline();
            ActiveHoverCount--;
            if (ActiveHoverCount < 0) ActiveHoverCount = 0;
        }
    }

    private void ApplyOutline()
    {
        _originalLayerDict.Clear();
        Renderer[] currentRenderers = GetComponentsInChildren<Renderer>(true);

        foreach (var r in currentRenderers)
        {
            GameObject childObj = r.gameObject;

            _originalLayerDict[childObj] = childObj.layer;

            childObj.layer = _outlineLayerId;

            r.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(MaskColorId, hoverColor);
            _propBlock.SetFloat(BreathSpeedId, breathSpeed);
            r.SetPropertyBlock(_propBlock);
        }
    }

    private void RemoveOutline()
    {
        foreach (var kvp in _originalLayerDict)
        {
            if (kvp.Key != null)
            {
                kvp.Key.layer = kvp.Value;
            }
        }
        _originalLayerDict.Clear();
    }

    private void ForceClearHoverState()
    {
        _isHovered = false;
        RemoveOutline();
        ActiveHoverCount--;
        if (ActiveHoverCount < 0) ActiveHoverCount = 0;
    }

    public void RefreshHoverState()
    {
        if (_isHovered)
        {
            RemoveOutline();
            ApplyOutline();
        }
    }
}