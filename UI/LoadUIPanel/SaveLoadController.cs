using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using SaveSystem;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public enum SaveLoadMode
{
    Save,
    Load
}

public class SaveLoadController : MonoBehaviour
{
    public static SaveLoadController Instance { get; private set; }

    private SaveLoadMode _currentMode;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public async void RequestLoadSlots(SaveLoadUIView view)
    {
        List<SaveHeader> headers = await ScanAllSaveHeadersAsync();

        if (headers.Count == 0)
        {
            headers.Add(new SaveHeader { SlotIndex = 1, SaveTime = new TimeStamp(), PlayTime = new PlayTime(0), PartyTemplateIDs = new List<int>() });
        }

        view.PopulateSlots(headers);
    }

    public async void OpenPanel(SaveLoadMode mode)
    {
        _currentMode = mode;

        SaveLoadUIView view = await UIManager.Instance.ShowAsync<SaveLoadUIView>();

        view.OnSlotSelected -= HandleSlotSelected;
        view.OnSlotSelected += HandleSlotSelected;

        List<SaveHeader> headers = await ScanAllSaveHeadersAsync();

        if (_currentMode == SaveLoadMode.Save && headers.Count == 0)
        {
            headers.Add(new SaveHeader { SlotIndex = 1, SaveTime = new TimeStamp(), PlayTime = new PlayTime(0), PartyTemplateIDs = new List<int>() });
        }

        if (_currentMode == SaveLoadMode.Save && headers.Count > 0)
        {
            int nextIndex = headers.Max(h => h.SlotIndex) + 1;
            headers.Add(new SaveHeader { SlotIndex = nextIndex, SaveTime = new TimeStamp(), PlayTime = new PlayTime(0), PartyTemplateIDs = new List<int>() });
        }

        view.PopulateSlots(headers);
    }

    private void HandleSlotSelected(int slotIndex)
    {
        UIManager.Instance.Hide<SaveLoadUIView>();

        if (_currentMode == SaveLoadMode.Save)
        {
            Debug.Log($"<color=cyan>[SaveLoadController]</color> 执行存档到槽位 {slotIndex}...");
            SaveLoadManager.Instance.SaveGameAsync(slotIndex).AsUniTask().Forget();
        }
        else
        {
            Debug.Log($"<color=yellow>[SaveLoadController]</color> 准备读取槽位 {slotIndex}...");
            SaveLoadManager.Instance.LoadGameAsync(slotIndex).AsUniTask().Forget();
        }
    }

    private async UniTask<List<SaveHeader>> ScanAllSaveHeadersAsync()
    {
        List<SaveHeader> validHeaders = new List<SaveHeader>();

#if UNITY_EDITOR
        string folderPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Saves");
#else
        string folderPath = Path.Combine(Application.persistentDataPath, "Saves");
#endif

        if (!Directory.Exists(folderPath)) return validHeaders;

        string[] metaFiles = Directory.GetFiles(folderPath, "*_meta.json");

        await UniTask.RunOnThreadPool(() =>
        {
            foreach (string file in metaFiles)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    SaveHeader header = JsonConvert.DeserializeObject<SaveHeader>(json);
                    if (header != null)
                    {
                        validHeaders.Add(header);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[存档系统] 读取 Meta 数据失败: {file}\n{e.Message}");
                }
            }
        });

        return validHeaders.OrderBy(h => h.SlotIndex).ToList();
    }

    public void OnSlotSelected(int slotIndex)
    {
        Debug.Log($"<color=yellow>[SaveLoadController]</color> 接收到指令，准备读取槽位 {slotIndex}...");

        UIManager.Instance.Hide<SaveLoadUIView>();

        SaveLoadManager.Instance.LoadGameAsync(slotIndex).AsUniTask().Forget();
    }
}