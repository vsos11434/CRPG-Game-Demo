using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[RequireComponent(typeof(Graphic))]
public class InvertedMask : MonoBehaviour, IMaterialModifier, ICanvasRaycastFilter
{
    [Header("Raycast Settings")]
    [Tooltip("是否允许点击穿透镂空区域？")]
    public bool passThroughHole = true;

    [Tooltip("目标遮罩的 RectTransform（用于计算点击穿透的区域）。如果不填，默认使用父节点的 RectTransform。")]
    public RectTransform maskRect;

    private Material customMaterial;

    protected void Start()
    {
        if (maskRect == null && transform.parent != null)
        {
            maskRect = transform.parent.GetComponent<RectTransform>();
        }
    }

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        if (!isActiveAndEnabled)
        {
            return baseMaterial;
        }

        CleanUpMaterial();

        customMaterial = new Material(baseMaterial);
        customMaterial.name = "InvertedMaskMaterial";

        customMaterial.SetInt("_StencilComp", (int)CompareFunction.NotEqual);

        return customMaterial;
    }

    public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera)
    {
        if (!passThroughHole || maskRect == null) return true;

        bool isInsideHole = RectTransformUtility.RectangleContainsScreenPoint(maskRect, sp, eventCamera);

        return !isInsideHole;
    }

    private void OnEnable()
    {
        GetComponent<Graphic>().SetMaterialDirty();
    }

    private void OnDisable()
    {
        GetComponent<Graphic>().SetMaterialDirty();
        CleanUpMaterial();
    }

    private void OnDestroy()
    {
        CleanUpMaterial();
    }

    private void CleanUpMaterial()
    {
        if (customMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(customMaterial);
            else
                DestroyImmediate(customMaterial);

            customMaterial = null;
        }
    }
}