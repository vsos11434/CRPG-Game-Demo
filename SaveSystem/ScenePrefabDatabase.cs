using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ScenePrefabDatabase", menuName = "Data/Scene Prefab Database")]
public class ScenePrefabDatabase : ScriptableObject
{
    [System.Serializable]
    public struct SceneEntry
    {
        public Scene scene; public Grid2D gridPrefab;
    }

    public List<SceneEntry> entries = new List<SceneEntry>();

    private static ScenePrefabDatabase _instance;
    private static Dictionary<Scene, Grid2D> _cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Dispose() => _instance = null;

    public static void Initialize()
    {
        _instance = Resources.Load<ScenePrefabDatabase>("ScenePrefabDatabase/ScenePrefabDatabase");
        _cache = new Dictionary<Scene, Grid2D>();
        if (_instance != null)
        {
            foreach (var entry in _instance.entries)
                if (entry.gridPrefab != null && !_cache.ContainsKey(entry.scene))
                    _cache.Add(entry.scene, entry.gridPrefab);
        }
    }

    public static Grid2D GetPrefab(Scene scene)
    {
        if (_cache == null) Initialize();
        return _cache.TryGetValue(scene, out var p) ? p : null;
    }
}