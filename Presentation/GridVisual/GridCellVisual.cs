using UnityEngine;

public class GridCellVisual : MonoBehaviour
{
    [Header("引用")]
    public SpriteRenderer visualSprite;

    private Color baseColor;

    private void Awake()
    {
        if (visualSprite == null) visualSprite = GetComponentInChildren<SpriteRenderer>();
    }

    public void SetColor(Color color)
    {
        baseColor = color;
        Color current = visualSprite.color;
        visualSprite.color = new Color(color.r, color.g, color.b, current.a);
    }

    public void SetAlpha(float alpha)
    {
        Color c = visualSprite.color;
        visualSprite.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
    }

    public void Show() => gameObject.SetActive(true);

    public void Hide() => gameObject.SetActive(false);
}