using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class OutlineVisualRenderer : MonoBehaviour
{
    public static OutlineVisualRenderer Instance;

    [Header("渲染资源")]
    public GameObject meshRendererPrefab;

    public Transform container;

    [Header("坐标配置")]
    public float cellSize = 1.0f;

    public Vector2 gridOriginOffset = Vector2.zero;

    [Header("表现配置")]
    public float globalThickness = 0.12f;

    public OutlineAlignment edgeAlignment = OutlineAlignment.Inside;

    [Header("层级配置 (关键)")]
    [Tooltip("勾边在对应 Floor 层级中的排序")]
    public int sortingOrder = 1;

    [Header("呼吸灯")]
    public bool enableBreathing = true;

    public float cycleDuration = 2.0f;
    public float minAlpha = 0.3f;
    public float maxAlpha = 0.9f;

    private class ActiveMesh
    {
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public Color BaseColor;
        public Material Mat;
    }

    private List<ActiveMesh> activeList = new List<ActiveMesh>();
    private Queue<GameObject> pool = new Queue<GameObject>();
    private float timer;

    private void Awake() => Instance = this;

    private void Update()
    {
        if (activeList.Count == 0) return;
        timer += Time.deltaTime;
        float alpha = enableBreathing ? Mathf.Lerp(minAlpha, maxAlpha, Mathf.Clamp01(Mathf.Sin((timer / cycleDuration) * Mathf.PI) * 2.0f)) : 1f;

        foreach (var item in activeList)
        {
            Color c = item.BaseColor;
            c.a = alpha;
            item.Mat.color = c;
        }
    }

    public void DrawOutline(List<int2> path, Color color, int floorHeight, int2 anchorGrid, Vector2 anchorWorld, bool isInner)
    {
        if (path == null || path.Count < 3) return;

        List<int2> cleanPath = SimplifyPath(path);
        if (cleanPath.Count < 3) return;

        Mesh mesh = OutlineMeshGenerator.GenerateOutlineMesh(cleanPath, cellSize, anchorGrid, globalThickness, edgeAlignment, isInner);

        GameObject obj = GetFromPool();
        obj.transform.position = new Vector3(anchorWorld.x + gridOriginOffset.x, anchorWorld.y + gridOriginOffset.y, 0);

        MeshFilter filter = obj.GetComponent<MeshFilter>();
        filter.mesh = mesh;

        MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
        renderer.sortingLayerName = "Floor" + floorHeight;
        renderer.sortingOrder = sortingOrder;

        activeList.Add(new ActiveMesh { Filter = filter, Renderer = renderer, BaseColor = color, Mat = renderer.material });
    }

    public void HideAllOutlines()
    {
        foreach (var item in activeList)
        {
            item.Filter.gameObject.SetActive(false);

            if (item.Filter.mesh != null) Destroy(item.Filter.mesh);

            pool.Enqueue(item.Filter.gameObject);
        }
        activeList.Clear();
    }

    private GameObject GetFromPool()
    {
        if (pool.Count > 0)
        {
            GameObject o = pool.Dequeue();
            o.SetActive(true);
            return o;
        }
        return Instantiate(meshRendererPrefab, container);
    }

    private List<int2> SimplifyPath(List<int2> p)
    {
        List<int2> res = new List<int2>();
        for (int i = 0; i < p.Count; i++)
        {
            int2 prev = p[(i - 1 + p.Count) % p.Count];
            int2 next = p[(i + 1) % p.Count];
            if ((p[i].x - prev.x != next.x - p[i].x) || (p[i].y - prev.y != next.y - p[i].y)) res.Add(p[i]);
        }
        return res;
    }
}