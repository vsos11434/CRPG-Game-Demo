using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using System.Linq;
using UIGuild;
using UnityEngine;
using UnityEngine.AddressableAssets;

#if UNITY_EDITOR
#endif

[CreateAssetMenu(fileName = "UIManifest", menuName = "UI/UIManifest")]
public class UIManifestSO : SerializedScriptableObject
{
    [Serializable]
    public struct UIInfo
    {
        public AssetReferenceGameObject Prefab; public UIContext Context;
        public bool AutoOpen;

        public UIInfo(AssetReferenceGameObject prefab, UIContext context, bool autoOpen = true)
        {
            Prefab = prefab;
            Context = context;
            AutoOpen = autoOpen;
        }
    }

    [Title("UI 强类型路由表")]
    [ReadOnly, DictionaryDrawerSettings(KeyLabel = "UI 类型 (Type)", ValueLabel = "配置信息")]
    public Dictionary<Type, UIInfo> RouteTable = new Dictionary<Type, UIInfo>();

#if UNITY_EDITOR

    [Button("一键同步全项目 UI (Sync from Project)", ButtonSizes.Large)]
    [GUIColor(0.4f, 0.8f, 1f)]
    public void Sync()
    {
        RouteTable.Clear();
        var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab");
        foreach (var guid in guids)
        {
            var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var contract = prefab?.GetComponent<IUIContract>();

            if (contract != null)
            {
                var type = contract.GetType();
                var routeAttr = type.GetCustomAttributes(typeof(UIRouteAttribute), false)
                   .FirstOrDefault() as UIRouteAttribute;

                if (routeAttr != null)
                {
                    RouteTable[type] = new UIInfo
                    {
                        Prefab = new UnityEngine.AddressableAssets.AssetReferenceGameObject(guid),
                        Context = routeAttr.Context,
                        AutoOpen = routeAttr.AutoOpen
                    };
                }
            }
        }
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();

        UnityEngine.Debug.Log("<color=green>[UIManager]</color> UI 路由表同步完成！请确保这些预制体已加入 Addressables Group。");
    }

#endif
}