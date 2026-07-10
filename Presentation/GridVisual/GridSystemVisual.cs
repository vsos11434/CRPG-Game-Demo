using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum GridVisualType
{
    None,
    White, Green_Soft, Red_Aggressive, Blue_Selection, Yellow_Warning, Yellow_Turn, Hover
}

public struct OutlineRequestPayload
{
    public List<Node2D> targetNodes;
    public Color outerColor; public Color innerColor;

    public OutlineRequestPayload(List<Node2D> nodes, Color outer, Color inner)
    {
        targetNodes = nodes;
        outerColor = outer;
        innerColor = inner;
    }
}

public class GridSystemVisual : MonoBehaviour
{
    public static GridSystemVisual Instance;

    [Header("配置")]
    public GameObject gridCellVisualPrefab; public Transform visualContainer;

    [Header("颜色定义")]
    public Color colorMove = Color.white;

    public Color colorFriendly = new Color(0, 1, 0, 0.5f);
    public Color colorHostile = new Color(1, 0, 0, 0.5f);
    public Color colorSelection = Color.blue;
    public Color colorTurn = new Color(1f, 0.92f, 0.016f, 0.5f);

    [Header("视觉参数")]
    public float constantAlpha = 0.7f;

    private Dictionary<Node2D, List<GridVisualType>> activeGridVisuals;

    private Dictionary<Node2D, GridCellVisual> visualPool;

    private float timer;

    private void Awake()
    {
        Instance = this;
        activeGridVisuals = new Dictionary<Node2D, List<GridVisualType>>();
        visualPool = new Dictionary<Node2D, GridCellVisual>();
    }

    private void OnEnable()
    {
        CombatEvent.OnTurnStarted += HandleTurnStarted;
    }

    private void OnDisable()
    {
        CombatEvent.OnTurnStarted -= HandleTurnStarted;
    }

    private void HandleTurnStarted(Unit u)
    {
        HideAll();
    }

    private void Update()
    {
        timer += Time.deltaTime;

        UpdateVisualsLogic();
    }

    public void HideAll()
    {
        foreach (var visual in visualPool.Values)
        {
            visual.Hide();
        }
        activeGridVisuals.Clear();
    }

    public void AddVisualRequest(List<Node2D> nodes, GridVisualType visualType)
    {
        foreach (var node in nodes)
        {
            if (!activeGridVisuals.ContainsKey(node))
            {
                activeGridVisuals[node] = new List<GridVisualType>();
            }
            if (!activeGridVisuals[node].Contains(visualType))
            {
                activeGridVisuals[node].Add(visualType);
            }
        }

        RefreshPoolObjects();
    }

    private void RefreshPoolObjects()
    {
        foreach (var kvp in activeGridVisuals)
        {
            Node2D node = kvp.Key;

            if (!visualPool.ContainsKey(node))
            {
                GameObject obj = Instantiate(gridCellVisualPrefab, node.worldPosition, Quaternion.identity, visualContainer);
                visualPool[node] = obj.GetComponent<GridCellVisual>();
            }

            visualPool[node].Show();
            visualPool[node].transform.position = node.worldPosition;
            string targetLayerName = "Floor" + node.floorHeight;
            visualPool[node].visualSprite.sortingLayerName = targetLayerName;
        }
    }

    private void UpdateVisualsLogic()
    {
        float cycleDuration = 2.0f;
        foreach (var kvp in activeGridVisuals)
        {
            Node2D node = kvp.Key;
            List<GridVisualType> types = kvp.Value;

            if (types.Count == 0) continue;

            GridVisualType currentType;
            float currentAlpha;
            var baseTypes = types.Where(t => t != GridVisualType.Hover).ToList();
            bool hasHover = types.Contains(GridVisualType.Hover);

            List<GridVisualType> listToProcess = null;
            bool isRotating = false;
            if (hasHover)
            {
                if (baseTypes.Count >= 2)
                {
                    listToProcess = baseTypes;
                    isRotating = true;
                }
                else
                {
                    currentType = GridVisualType.Hover;
                    currentAlpha = constantAlpha;
                    ApplyVisual(node, currentType, currentAlpha);
                    continue;
                }
            }
            else
            {
                if (types.Count == 1)
                {
                    currentType = types[0];
                    currentAlpha = constantAlpha;
                    ApplyVisual(node, currentType, currentAlpha);
                    continue;
                }
                else
                {
                    listToProcess = types;
                    isRotating = true;
                }
            }

            if (isRotating && listToProcess != null)
            {
                float totalProgress = timer / cycleDuration;

                int index = Mathf.FloorToInt(totalProgress) % listToProcess.Count;
                currentType = listToProcess[index];

                float subProgress = totalProgress - Mathf.Floor(totalProgress);

                float rawSine = Mathf.Sin(subProgress * Mathf.PI);

                float peakFactor = 2.0f;

                float curve = Mathf.Clamp01(rawSine * peakFactor);

                float minAlpha = 0.2f;
                float maxAlpha = constantAlpha; currentAlpha = Mathf.Lerp(minAlpha, maxAlpha, curve);

                ApplyVisual(node, currentType, currentAlpha);
            }
        }
    }

    private void ApplyVisual(Node2D node, GridVisualType type, float alpha)
    {
        if (visualPool.TryGetValue(node, out GridCellVisual visual))
        {
            visual.SetColor(GetColorByType(type));
            visual.SetAlpha(alpha);
        }
    }

    private Color GetColorByType(GridVisualType type)
    {
        switch (type)
        {
            case GridVisualType.Green_Soft: return colorFriendly;
            case GridVisualType.Red_Aggressive: return colorHostile;
            case GridVisualType.Blue_Selection: return colorSelection;
            case GridVisualType.White: return colorMove;
            case GridVisualType.Yellow_Turn: return colorTurn;
            case GridVisualType.Hover: return colorSelection;

            case GridVisualType.None:
            default:
                return new Color(0, 0, 0, 0);
        }
    }
}