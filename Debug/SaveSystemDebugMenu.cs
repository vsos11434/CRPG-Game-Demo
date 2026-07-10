using Newtonsoft.Json;
using SaveSystem;
using System.Collections.Generic;
using UnityEngine;

public class SaveSystemDebugMenu : MonoBehaviour
{
    [Header("操作说明")]
    [TextArea(2, 4)]
    public string Note = "运行游戏后，在Inspector勾选 RunPhase1Test 来测试纯数据流。\n在游戏内按 F5 保存，按 F9 原地读取。";

    [Header("阶段一：纯数据流测试")]
    [Tooltip("在运行状态下勾选此项，将执行脱水与重水合测试")]
    public bool RunPhase1Test = false;

    private void Update()
    {
        if (RunPhase1Test)
        {
            RunPhase1Test = false; ExecutePhase1();
        }

        if (Input.GetKeyDown(KeyCode.F5))
        {
            Debug.Log("<color=magenta>[第二阶段测试]</color> 按下 F5，触发原地保存...");
            SaveLoadManager.Instance.SaveGame();
        }

        if (Input.GetKeyDown(KeyCode.F9))
        {
            Debug.Log("<color=magenta>[第二阶段测试]</color> 按下 F9，触发原地读取...");
            SaveLoadManager.Instance.LoadGame();
        }
    }

    private void ExecutePhase1()
    {
        Debug.Log("<b><color=orange>=== 开始第一阶段：纯数据脱水与重水合测试 ===</color></b>");

        try
        {
            SavedGameData dummyData = new SavedGameData();
            dummyData.GameVersion = new GameVersion(1, 2, 3);
            dummyData.TimeStamp = new TimeStamp(System.DateTime.Now);
            dummyData.PlayTime = new PlayTime(3600);
            dummyData.InitiativeSortedIDs = new List<int> { 101, 102, 103 };

            dummyData.CurrentSceneUnitDatas = new List<SavedUnitData>();
            dummyData.ItemSeeds = new List<ItemSeed>();

            Debug.Log("<color=orange>[Phase 1]</color> 步骤 1：假数据构建完毕，开始序列化...");

            string json = JsonConvert.SerializeObject(dummyData, Formatting.Indented);

            string jsonPreview = json.Length > 200 ? json.Substring(0, 200) + "..." : json;
            Debug.Log($"<color=orange>[Phase 1]</color> 步骤 2：序列化成功！JSON 预览：\n<color=grey>{jsonPreview}</color>");

            SavedGameData restoredData = JsonConvert.DeserializeObject<SavedGameData>(json);

            Debug.Log("<color=orange>[Phase 1]</color> 步骤 3：反序列化成功！开始校验核心数据：");
            Debug.Log($" - 版本号比对: 预期 v1.2.3, 实际 {restoredData.GameVersion}");
            Debug.Log($" - 游玩时间比对: 预期 1h, 实际 {restoredData.PlayTime.ToString()}");
            Debug.Log($" - 列表元素比对: 预期 3个, 实际 {restoredData.InitiativeSortedIDs?.Count}个");

            if (restoredData.GameVersion == new GameVersion(1, 2, 3) && restoredData.InitiativeSortedIDs.Count == 3)
            {
                Debug.Log("<b><color=green>=== 第一阶段测试完美通过！Newtonsoft.Json 与你的 DTO 结构非常契合。 ===</color></b>");
            }
            else
            {
                Debug.LogError("<b><color=red>=== 第一阶段测试失败：数据出现了破损或丢失！ ===</color></b>");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"<b><color=red>=== 第一阶段测试崩溃！异常信息：</color></b>\n{e}");
        }
    }
}