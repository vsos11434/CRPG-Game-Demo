using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ActionPresentationRegistry", menuName = "GameData/Action Presentation Registry")]
public class ActionPresentationRegistry : ScriptableObject
{
    [System.Serializable]
    public struct ActionIconMapping
    {
        [Tooltip("状态标识，如 'Default', 'Sword', 'Fire' 等")]
        public string stateKey;

        public Sprite icon;
    }

    [System.Serializable]
    public struct ActionVisualData
    {
        public ActionID actionID;
        public string actionName;

        [TextArea(2, 4)]
        public string description;

        public GridVisualType gridColor;

        [Tooltip("该技能的所有动态图标状态集")]
        public List<ActionIconMapping> icons;
    }

    [Header("全游戏技能视觉数据总表")]
    public List<ActionVisualData> actionDataList = new List<ActionVisualData>();

    private static ActionPresentationRegistry _instance;

    public static ActionPresentationRegistry Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<ActionPresentationRegistry>("ActionPresentationRegistry");
            return _instance;
        }
    }

    public ActionVisualData GetData(ActionID id)
    {
        var data = actionDataList.Find(x => x.actionID == id);
        if ((data.icons == null || data.icons.Count == 0) && id != ActionID.None)
            Debug.LogWarning($"[Registry] 策划请注意：注册表中缺少 {id} 的表现数据！");
        return data;
    }

    public Sprite GetIcon(ActionID id, string stateKey)
    {
        var data = GetData(id);
        if (data.icons == null || data.icons.Count == 0) return null;

        var mapping = data.icons.Find(x => x.stateKey == stateKey);
        if (mapping.icon != null) return mapping.icon;

        var defaultMapping = data.icons.Find(x => x.stateKey == "Default");
        if (defaultMapping.icon != null) return defaultMapping.icon;

        return data.icons[0].icon;
    }
}