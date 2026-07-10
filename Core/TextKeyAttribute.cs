using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System;
#endif

public class TextKeyAttribute : PropertyAttribute { }

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(TextKeyAttribute))]
public class TextKeyDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType == SerializedPropertyType.String)
        {
                        Type textKeysType = Type.GetType("TextKeys");
            if (textKeysType != null)
            {
                string[] allKeys = (string[])textKeysType.GetField("AllKeys").GetValue(null);
                
                                int selectedIndex = Mathf.Max(0, Array.IndexOf(allKeys, property.stringValue));
                
                                selectedIndex = EditorGUI.Popup(position, label.text, selectedIndex, allKeys);
                
                                if (allKeys.Length > 0)
                {
                    property.stringValue = allKeys[selectedIndex];
                }
            }
            else
            {
                EditorGUI.PropertyField(position, property, label);             }
        }
    }
}
#endif