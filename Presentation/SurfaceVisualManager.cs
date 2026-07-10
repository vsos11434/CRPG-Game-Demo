using System.Collections.Generic;
using UnityEngine;

public class SurfaceVisualManager : MonoBehaviour
{
    [System.Serializable]
    public struct SurfacePrefab
    {
        public SurfaceType type;
        public GameObject prefab;
    }

    public List<SurfacePrefab> prefabs;

    private Dictionary<SurfaceType, GameObject> prefabDict = new Dictionary<SurfaceType, GameObject>();

    private Dictionary<Node2D, GameObject> activeVisuals = new Dictionary<Node2D, GameObject>();

    private void Awake()
    {
        foreach (var item in prefabs)
        {
            prefabDict[item.type] = item.prefab;
        }
    }

    private void OnEnable() => CombatEvent.OnNodeSurfaceChanged += HandleSurfaceChanged;

    private void OnDisable() => CombatEvent.OnNodeSurfaceChanged -= HandleSurfaceChanged;

    private void HandleSurfaceChanged(SurfaceChangeContext context)
    {
        Node2D targetNode = context.Node;
        SurfaceType newType = context.NewSurface;

        if (activeVisuals.TryGetValue(targetNode, out GameObject oldVisual))
        {
            if (oldVisual != null) Destroy(oldVisual);
            activeVisuals.Remove(targetNode);
        }

        if (newType != SurfaceType.None && prefabDict.TryGetValue(newType, out GameObject prefabToSpawn))
        {
            GameObject newVisual = Instantiate(prefabToSpawn, targetNode.worldPosition, Quaternion.identity, transform);
            activeVisuals[targetNode] = newVisual;
        }
    }
}