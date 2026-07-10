using System.Collections.Generic;
using UnityEngine;

public class UIPoolManager : MonoBehaviour
{
    public static UIPoolManager Instance;

    [Header("Prefabs")]
    public GameObject cellPrefab;

    public GameObject widgetPrefab;

    [Header("Pool Settings")]
    public int prewarmWidgetCount = 15;

    private Queue<GameObject> cellPool = new Queue<GameObject>();
    private Queue<GameObject> widgetPool = new Queue<GameObject>();

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        for (int i = 0; i < prewarmWidgetCount; i++)
        {
            GameObject go = Instantiate(widgetPrefab, transform);
            go.SetActive(false);
            widgetPool.Enqueue(go);
        }
    }

    private void OnEnable()
    {
        EventManager.OnWidgetReturnToPoolRequested += ReturnWidget;
    }

    private void OnDisable()
    {
        EventManager.OnWidgetReturnToPoolRequested -= ReturnWidget;
    }

    public GameObject GetCell(Transform parent) => GetFromPool(cellPool, cellPrefab, parent);

    public GameObject GetWidget(Transform parent) => GetFromPool(widgetPool, widgetPrefab, parent);

    public void ReturnCell(GameObject go) => ReturnToPool(cellPool, go);

    public void ReturnWidget(GameObject go) => ReturnToPool(widgetPool, go);

    private GameObject GetFromPool(Queue<GameObject> pool, GameObject prefab, Transform parent)
    {
        GameObject go = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab);
        go.transform.SetParent(parent, false);
        go.SetActive(true);
        return go;
    }

    private void ReturnToPool(Queue<GameObject> pool, GameObject go)
    {
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        pool.Enqueue(go);
    }
}