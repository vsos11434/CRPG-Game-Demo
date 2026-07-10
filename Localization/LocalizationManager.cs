using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct LanguageFontConfig
{
    public SupportedLanguage Language;
    public TMPro.TMP_FontAsset FontAsset;
}

public enum SupportedLanguage
{
    ZH, EN, JA
}

[Serializable]
public class LocalizationItem
{
    public string key;
    public string zh;
    public string en;
    public string ja;
}

[Serializable]
public class LocalizationData
{
    public LocalizationItem[] items;
}

public class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance { get; private set; }

    public SupportedLanguage CurrentLanguage { get; private set; } = SupportedLanguage.ZH;

    public event Action OnLanguageChanged;

    [Header("字体配置")]
    public List<LanguageFontConfig> fontConfigs;

    private Dictionary<SupportedLanguage, TMPro.TMP_FontAsset> _fontDictionary = new Dictionary<SupportedLanguage, TMPro.TMP_FontAsset>();

    private Dictionary<string, LocalizationItem> _textDictionary = new Dictionary<string, LocalizationItem>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (Application.systemLanguage == SystemLanguage.Chinese ||
    Application.systemLanguage == SystemLanguage.ChineseSimplified)
            {
                CurrentLanguage = SupportedLanguage.ZH;
            }
            else if (Application.systemLanguage == SystemLanguage.Japanese)
            {
                CurrentLanguage = SupportedLanguage.JA;
            }
            else
            {
                CurrentLanguage = SupportedLanguage.EN;
            }

            LoadDictionary();
        }
        else
        {
            Destroy(gameObject);
        }

        foreach (var config in fontConfigs)
        {
            if (!_fontDictionary.ContainsKey(config.Language))
            {
                _fontDictionary.Add(config.Language, config.FontAsset);
            }
        }
    }

    public TMPro.TMP_FontAsset GetCurrentFontAsset()
    {
        if (_fontDictionary.TryGetValue(CurrentLanguage, out var fontAsset))
        {
            return fontAsset;
        }
        return null;
    }

    private void LoadDictionary()
    {
        TextAsset[] jsonFiles = Resources.LoadAll<TextAsset>("LocalizationData");

        if (jsonFiles.Length > 0)
        {
            foreach (TextAsset jsonText in jsonFiles)
            {
                LocalizationData data = JsonUtility.FromJson<LocalizationData>(jsonText.text);

                if (data != null && data.items != null)
                {
                    foreach (var item in data.items)
                    {
                        if (!_textDictionary.ContainsKey(item.key))
                        {
                            _textDictionary.Add(item.key, item);
                        }
                        else
                        {
                            Debug.LogWarning($"[本地化] 发现重复的 Key: {item.key}，来源文件: {jsonText.name}");
                        }
                    }
                }
            }
            Debug.Log($"[本地化] 成功从 {jsonFiles.Length} 个文件中加载了 {_textDictionary.Count} 条数据。");
        }
        else
        {
            Debug.LogError("[本地化] 文件夹 LocalizationData 为空或不存在！请检查路径。");
        }
    }

    public void ChangeLanguage(SupportedLanguage newLanguage)
    {
        if (CurrentLanguage != newLanguage)
        {
            CurrentLanguage = newLanguage;
            Debug.Log($"[本地化] 语言已切换为: {CurrentLanguage}");

            OnLanguageChanged?.Invoke();
        }
    }

    public string GetText(string key)
    {
        if (string.IsNullOrEmpty(key) || !_textDictionary.ContainsKey(key))
        {
            return $"[{key}]";
        }

        LocalizationItem item = _textDictionary[key];
        switch (CurrentLanguage)
        {
            case SupportedLanguage.ZH: return item.zh;
            case SupportedLanguage.EN: return item.en;
            case SupportedLanguage.JA: return item.ja;
            default: return item.en;
        }
    }

    public string GetFormatText(string key, params object[] args)
    {
        string rawText = GetText(key);
        try
        {
            return string.Format(rawText, args);
        }
        catch (FormatException)
        {
            Debug.LogError($"[本地化] 文本格式化失败！Key: {key}");
            return rawText;
        }
    }

#if UNITY_EDITOR

    [ContextMenu("切换至 - 中文")]
    public void TestZH() => ChangeLanguage(SupportedLanguage.ZH);

    [ContextMenu("切换至 - 英文")]
    public void TestEN() => ChangeLanguage(SupportedLanguage.EN);

    [ContextMenu("切换至 - 日文")]
    public void TestJA() => ChangeLanguage(SupportedLanguage.JA);

#endif
}