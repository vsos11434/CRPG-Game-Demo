using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "UnitTemplateDatabase", menuName = "Data/Unit Template Database")]
public class UnitTemplateDatabase : ScriptableObject
{
    [System.Serializable]
    public struct TemplateEntry
    {
        public int templateID;
        public Unit prefab;
    }

    public List<TemplateEntry> entries = new List<TemplateEntry>();

    private static UnitTemplateDatabase _instance;
    private static Dictionary<int, Unit> _cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Dispose()
    {
        _cache = null;
        _instance = null;
    }

    public static void Initialize()
    {
        Dispose();

        Debug.Log("<color=yellow>[模板库] 启动全盘扫描...</color>");

        var allAssets = Resources.LoadAll<ScriptableObject>("");
        foreach (var asset in allAssets)
        {
            Debug.Log($"[扫描发现] 名字: {asset.name}, 类型: {asset.GetType()}");
        }

        _instance = Resources.Load<UnitTemplateDatabase>("UnitTemplateDatabase");

        if (_instance == null)
        {
            Debug.LogError("<color=red>[模板库] 扫描结束，依然找不到资产！</color>\n" +
                           "硬盘路径存在但这里找不到，说明该文件不是合法的 UnitTemplateDatabase 实例。");
            return;
        }

        if (_instance == null)
        {
            Debug.LogError("<color=red>[模板库] 致命错误：找不到 Resources/UnitTemplateDatabase！</color>");
            _cache = new Dictionary<int, Unit>();
            return;
        }

        _cache = new Dictionary<int, Unit>();
        foreach (var entry in _instance.entries)
        {
            if (entry.prefab != null && !_cache.ContainsKey(entry.templateID))
            {
                _cache.Add(entry.templateID, entry.prefab);
            }
        }

        Debug.Log($"<color=green>[模板库] 初始化成功！已注册 ID: {string.Join(", ", _cache.Keys)}</color>");
    }

    public static Unit GetPrefab(int templateID)
    {
        if (_cache == null) Initialize();

        if (_cache.TryGetValue(templateID, out Unit prefab))
        {
            return prefab;
        }

        string availableIDs = _cache != null ? string.Join(", ", _cache.Keys) : "Empty";
        Debug.LogError($"<color=red>[模板库] 找不到 ID 为 {templateID} 的预制体！当前库里只有: {availableIDs}</color>");
        return null;
    }
}