using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SaveSystem
{
    public class SaveLoadManager : MonoBehaviour
    {
        public static SaveLoadManager Instance { get; private set; }

        public static bool IsLoadingGame { get; private set; }

        [Header("UI 引用")]
        public TransitionManager transitionPrefab;

        private string GetSaveFolder()
        {
            string folderPath;
#if UNITY_EDITOR
            folderPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Saves");
#else
    folderPath = Path.Combine(Application.persistentDataPath, "Saves");
#endif

            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }
            return folderPath;
        }

        public string GetSavePath(int slotIndex) => Path.Combine(GetSaveFolder(), $"Save_{slotIndex:D2}.json");

        public string GetMetaPath(int slotIndex) => Path.Combine(GetSaveFolder(), $"Save_{slotIndex:D2}_meta.json");

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else { Destroy(gameObject); }
        }

        public async void SaveGame() => await SaveGameAsync(0);

        public async void LoadGame() => await LoadGameAsync(0);

        public async Task SaveGameAsync(int slotIndex)
        {
            if (TurnManager.Instance == null) { return; }
            Debug.Log($"<color=cyan>[存档系统]</color> 开始收集 {slotIndex} 号存档的种子...");

            string currentSavePath = GetSavePath(slotIndex);
            string currentMetaPath = GetMetaPath(slotIndex);

            List<SurfaceInstance> activeSurfaces = new List<SurfaceInstance>();

            foreach (var kvp in TurnManager.Instance.RealBattleState.dynamicGridStates)
            {
                if (kvp.Value.surfaceInstance.type != SurfaceType.None)
                {
                    activeSurfaces.Add(new SurfaceInstance(
                        kvp.Value.surfaceInstance.type,
                        kvp.Value.surfaceInstance.remainingDuration,
                        kvp.Key,
                        kvp.Value.surfaceInstance.sourceUnitID));
                }
            }

            SavedGameData savedGameData = new SavedGameData(
                Constants.Game.GameVersion,
                new TimeStamp(DateTime.Now),
                new PlayTime(0),
                                RuntimeItemManager.CollectItemSeeds(),
                GetCurrentSceneData(),
                TurnManager.Instance.currentState,
                TurnManager.Instance.RealBattleState.currentRoundIndex,
                TurnManager.Instance.RealBattleState.currentTurnUnitID,
                new SavedPartyRosterState(in GlobalStateRegistry.PartyRoster),

                activeSurfaces,

                TurnManager.Instance.CollectCurrentUnits(),
                new List<SavedUnitData>(),
                TurnManager.Instance.RealBattleState.initiativeSortedIDs,
                TurnManager.Instance.RealBattleState.activeQueueIDs,
                TurnManager.Instance.RealBattleState.waitStackIDs,
                TurnManager.Instance.RealBattleState.currentActiveBlockIDs,
                TurnManager.Instance.RealBattleState.unitsFinishedThisBlockIDs
            );

            List<int> partyTemplateIDs = new List<int>();
            foreach (var globalID in savedGameData.PartyRosterState.ActivePartyGlobalIDs)
            {
                var unitData = savedGameData.CurrentSceneUnitDatas.Find(u => u.GlobalID == globalID);
                if (unitData != null)
                {
                    partyTemplateIDs.Add(unitData.TemplateID);
                }
            }

            SaveHeader header = new SaveHeader
            {
                SlotIndex = slotIndex,
                SaveTime = savedGameData.TimeStamp,
                PlayTime = savedGameData.PlayTime,
                PartyTemplateIDs = partyTemplateIDs
            };

            Debug.Log("<color=cyan>[存档系统]</color> 数据收集完毕，正在后台进行高并发序列化与磁盘写入...");

            await Task.Run(async () =>
            {
                try
                {
                    var settings = new JsonSerializerSettings
                    {
                        Formatting = Formatting.Indented,
                        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                        ContractResolver = new IgnoreUnityObjectContractResolver(),
                        Converters = new System.Collections.Generic.List<JsonConverter> { new Vector3Converter() }
                    };

                    string json = JsonConvert.SerializeObject(savedGameData, settings);
                    await File.WriteAllTextAsync(currentSavePath, json);

                    string metaJson = JsonConvert.SerializeObject(header, Formatting.Indented);
                    await File.WriteAllTextAsync(currentMetaPath, metaJson);
                }
                catch (Exception e)
                {
                    Debug.LogError($"<color=red>[存档系统]</color> 后台存档失败: {e.Message}");
                    throw;
                }
            });

            Debug.Log($"<color=green>[存档系统]</color> 存档已异步保存至: {currentSavePath}");
        }

        public async Task LoadGameAsync(int slotIndex)
        {
            if (IsLoadingGame) { Debug.LogWarning("已经在读档了，别重复点了！"); return; }
            IsLoadingGame = true; EventManager.TriggerGameLoadingStateChanged(IsLoadingGame);
            CombatDirector.Instance?.HaltAllDirecting();

            string currentSavePath = GetSavePath(slotIndex);
            if (!File.Exists(currentSavePath)) { Debug.LogError("存档文件不存在！"); return; }

            TransitionManager transition = null;
            if (transitionPrefab != null)
            {
                transition = Instantiate(transitionPrefab);
                await transition.FadeToBlackAsync();
            }

            Debug.Log("<color=yellow>[存档系统]</color> 开启重水合管线...");

            SavedGameData saveData = null;

            await Task.Run(async () =>
{
    try
    {
        string json = await File.ReadAllTextAsync(currentSavePath);

        var settings = new JsonSerializerSettings
        {
            ContractResolver = new IgnoreUnityObjectContractResolver(),
            Converters = new List<JsonConverter> { new Vector3Converter() }
        };

        saveData = JsonConvert.DeserializeObject<SavedGameData>(json, settings);
    }
    catch (Exception e)
    {
        Debug.LogError($"<color=red>[存档系统]</color> 后台读取存档失败: {e.Message}");
        throw;
    }
});

            if (saveData == null) return;

            transition?.UpdateProgress(0.2f);

            Debug.Log("<color=yellow>[存档系统]</color> 数据反序列化完毕，主线程开始洗胃和复活实体...");

            string targetSceneName = saveData.CurrentScene.Scene.ToString();
            Debug.Log($"<color=yellow>[存档系统]</color> 正在装载关卡场景: {targetSceneName}");

            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetSceneName);
            while (!asyncLoad.isDone)
            {
                await Task.Yield();
            }

            await Task.Yield();
            await Task.Yield();

            GameManager.InitializeAllRegistries();

            EnemyVisionManager visionManager = FindFirstObjectByType<EnemyVisionManager>();
            if (visionManager != null) visionManager.ClearAllVisionData();

            RehydrateItemPool(saveData.ItemSeeds);

            transition?.UpdateProgress(0.4f);

            await Task.Yield();

            while (TurnManager.Instance == null)
            {
                Debug.LogWarning("等待 TurnManager 初始化...");
                await Task.Yield();
            }

            GlobalStateRegistry.PartyRoster = GlobalStateRegistry.RestoreRoster(saveData.PartyRosterState);

            GlobalStateRegistry.ExplorationTargets.ClearAll();

            if (GlobalStateRegistry.PartyRoster.CurrentFormation == PartyFormationMode.Split)
            {
                foreach (int globalID in GlobalStateRegistry.PartyRoster.ActivePartyGlobalIDs)
                {
                    GlobalStateRegistry.ExplorationTargets.AddTarget(globalID);
                }
            }
            else
            {
                GlobalStateRegistry.ExplorationTargets.AddTarget(GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID);
            }

            ExplorationEvent.TriggerExplorationLeaderChanged(0, GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID);

            Debug.Log("<color=yellow>[存档系统]</color> 正在清理旧世界...");
            Grid2D oldGrid = FindFirstObjectByType<Grid2D>();
            if (oldGrid != null) DestroyImmediate(oldGrid.gameObject);

            await Task.Yield();

            if (saveData.HasGridData)
            {
                Debug.Log($"<color=cyan>[存档系统]</color> 检测到固定场景 {saveData.CurrentScene.Scene}，从库中提取预制体...");
                Grid2D prefab = ScenePrefabDatabase.GetPrefab(saveData.CurrentScene.Scene);
                if (prefab != null)
                {
                    AsyncInstantiateOperation<Grid2D> operation = InstantiateAsync(prefab);

                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }

                    Grid2D newGrid = operation.Result[0];

                    TurnManager.Instance.grid = newGrid;

                    await Task.Yield();
                }
            }
            else
            {
            }

            transition?.UpdateProgress(0.7f);

            await RehydrateUnits(saveData.CurrentSceneUnitDatas);

            RestoreCombatState(saveData, ref TurnManager.Instance.RealBattleState);

            transition?.UpdateProgress(0.9f);

            Unit[] allUnits = FindObjectsByType<Unit>(FindObjectsSortMode.None);
            foreach (Unit u in allUnits)
            {
                if (u.faction == UnitFaction.Enemy &&
                    !TurnManager.Instance.RealBattleState.IsInCombat(u.battleID)
                    )
                {
                    ExplorationEvent.TriggerEnemyVisionDirty(u.globalID);
                }
            }

            Debug.Log("<color=yellow>[存档系统]</color> 开始心脏起搏，恢复表现层与控制器...");

            TurnManager.Instance.ResumeBattleFromSave(
    saveData.CurrentGameState,
    saveData.CurrentRoundIndex,
    saveData.CurrentTurnUnitID
);

            Debug.Log("<color=green>[存档系统]</color> 游戏世界已成功异步苏醒！");

            await Task.Yield();
            await Task.Yield();

            EventManager.TriggerGameLoadCompleted(saveData.CurrentGameState);

            if (transition != null)
            {
                transition.UpdateProgress(1.0f);

                while (!transition.IsVisualProgressFinished)
                {
                    await Task.Yield();
                }

                IsLoadingGame = false;
                EventManager.TriggerGameLoadingStateChanged(IsLoadingGame);

                await Task.Yield();
                await Task.Yield();

                await transition.RevealSceneAsync();
            }
            else
            {
                IsLoadingGame = false;
                EventManager.TriggerGameLoadingStateChanged(IsLoadingGame);
            }
        }

        private async Task RehydrateUnits(List<SavedUnitData> savedUnits)
        {
            Dictionary<int, Queue<Unit>> recycleBin = new Dictionary<int, Queue<Unit>>();

            Unit[] remnants = FindObjectsByType<Unit>(FindObjectsSortMode.None);
            foreach (Unit remnant in remnants)
            {
                if (remnant.globalID != 0)
                {
                    UnitRegistry.Unregister(remnant.globalID);
                }

                remnant.ClearIdentityForRecycle();

                remnant.gameObject.SetActive(false);

                int tId = remnant.characterSheet.TemplateID;
                if (!recycleBin.ContainsKey(tId))
                {
                    recycleBin[tId] = new Queue<Unit>();
                }
                recycleBin[tId].Enqueue(remnant);

                await Task.Yield();
            }

            UnitRegistry.ResetForPlayMode();

            if (TurnManager.Instance == null)
            {
                Debug.LogError("<color=red>[存档系统]</color> 致命错误：场景中没有 TurnManager！");
                return;
            }
            TurnManager.Instance.InitializeWorldSandbox();

            TurnManager.Instance.allUnitsInBattle.Clear();

            foreach (var savedData in savedUnits)
            {
                UnitState restoredState = new UnitState
                {
                    battleID = savedData.BattleID,
                    faction = savedData.Faction,
                    controller = savedData.Controller,
                    isDead = savedData.IsDead,
                    currentHP = savedData.CurrentHP,
                    currentMovePoints = savedData.CurrentMovePoints,
                    actionPoints = savedData.ActionPoints,
                    bonusActionPoints = savedData.BonusActionPoints,
                    remainingRetaliations = savedData.RemainingRetaliations,
                    initiative = savedData.Initiative,
                    isTurnActive = savedData.IsTurnActive,
                    hasWaitedThisRound = savedData.HasWaitedThisRound,
                    statsCache = savedData.StatsCache,
                    baseStats = savedData.BaseStats,
                    gridX = savedData.GridX,
                    gridY = savedData.GridY,
                    availableActionFlags = savedData.AvailableActionFlags,

                    equipmentUUIDs = new FixedList32Bytes<int>(),
                    backpackSlots = new FixedList128Bytes<InventorySlotState>(),
                    activeConditions = new FixedList128Bytes<UnitFactInstance>(),
                    knownSpells = new FixedList32Bytes<SpellState>()
                };

                if (savedData.EquipmentUUIDs != null) foreach (var item in savedData.EquipmentUUIDs) restoredState.equipmentUUIDs.Add(item);
                if (savedData.BackpackSlots != null) foreach (var item in savedData.BackpackSlots) restoredState.backpackSlots.Add(item);
                if (savedData.ActiveConditions != null) foreach (var item in savedData.ActiveConditions) restoredState.activeConditions.Add(item);
                if (savedData.KnownSpells != null) foreach (var item in savedData.KnownSpells) restoredState.knownSpells.Add(item);

                if (savedData.BattleID != 0)
                {
                    int index = savedData.BattleID & 0xFFFF;
                    int generation = savedData.BattleID >> 16;

                    TurnManager.Instance.RealBattleState.unitStates[index] = restoredState;
                    TurnManager.Instance.RealBattleState.slotGenerations[index] = generation;
                    TurnManager.Instance.RealBattleState.MarkUnitDirty(savedData.BattleID);

                    if (!(restoredState.isDead || restoredState.IsEmpty))
                    {
                        var gridDynamicState = TurnManager.Instance.RealBattleState.GetDynamicState(restoredState.gridX, restoredState.gridY);
                        gridDynamicState.occupyingUnitID = restoredState.battleID;
                        TurnManager.Instance.RealBattleState.SetDynamicState(restoredState.gridX, restoredState.gridY, gridDynamicState);
                    }
                }

                Unit physicalUnit = null;

                if (recycleBin.ContainsKey(savedData.TemplateID) && recycleBin[savedData.TemplateID].Count > 0)
                {
                    physicalUnit = recycleBin[savedData.TemplateID].Dequeue();

                    physicalUnit.ResetForReuse();
                    Debug.Log($"<color=cyan>[捕兽夹1] {savedData.GlobalID} 从停尸房成功复活！</color>");
                }
                else
                {
                    physicalUnit = SpawnPhysicalUnit(savedData);

                    if (physicalUnit == null)
                    {
                        Debug.LogError($"<color=red>[致命捕兽夹2] SpawnPhysicalUnit 返回了 null！GlobalID: {savedData.GlobalID}, TemplateID: {savedData.TemplateID}</color>");
                    }
                    else
                    {
                        Debug.Log($"<color=green>[捕兽夹3] {savedData.GlobalID} 走实例化流程成功！</color>");
                    }
                }

                if (physicalUnit != null)
                {
                    physicalUnit.ForceOverwriteIDsFromSave(savedData.GlobalID, savedData.BattleID);

                    if (TurnManager.Instance.grid != null)
                    {
                        Node2D targetNode = new Node2D(GridPositionProcessor.CachedSharedData.StaticGrid[restoredState.gridY * GridPositionProcessor.CachedSharedData.SizeX + restoredState.gridX]);
                        if (targetNode != null)
                        {
                            physicalUnit.transform.position = targetNode.worldPosition + new Vector3(0, physicalUnit.Presentation.visualOffsetY, 0);
                            physicalUnit.SetLogicalNode(targetNode);
                        }
                    }
                    else
                    {
                        Debug.LogError($"<color=red>[致命捕兽夹4] 角色最终呈现为 null，未加入战斗列表！GlobalID: {savedData.GlobalID}</color>");
                    }

                    physicalUnit.gameObject.SetActive(true);

                    TurnManager.Instance.allUnitsInBattle.Add(physicalUnit);

                    if (restoredState.isDead)
                    {
                        physicalUnit.Presentation.PlayDeathAnimation();

                        Debug.Log($"<color=gray>[重水合]</color> {physicalUnit.unitName} 是一具尸体，已强制压回棺材。");
                    }
                }

                await Task.Yield();
            }

            foreach (var queue in recycleBin.Values)
            {
                while (queue.Count > 0)
                {
                    Unit leftOver = queue.Dequeue();
                    if (leftOver != null)
                    {
                        Destroy(leftOver.gameObject);
                    }
                }
            }
        }

        private Unit SpawnPhysicalUnit(SavedUnitData savedData)
        {
            Unit prefabUnit = UnitTemplateDatabase.GetPrefab(savedData.TemplateID);

            if (prefabUnit == null)
            {
                Debug.LogError($"[读档] 致命错误：模板库中找不到 ID 为 {savedData.TemplateID} 的预制体！");
                return null;
            }

            return Instantiate(prefabUnit);
        }

        private void RehydrateItemPool(List<ItemSeed> seeds)
        {
            Debug.Log($"<color=white>[读档流水线]</color> 准备恢复物品池，种子总数: {seeds.Count}");

            foreach (var seed in seeds)
            {
                Debug.Log($"<color=white>[物品重塑]</color> 尝试从种子复活 UUID: {seed.ItemID} (Template: {seed.TemplateID})");

                if (!RuntimeItemManager.TryGetItemData(seed.TemplateID, out ItemData itemData))
                {
                    Debug.LogError($"[读档报错] 模板库找不到 ID: {seed.TemplateID}");
                    continue;
                }

                ItemInstance loadedItem = new ItemInstance(itemData, seed.ItemID);

                FixedList32Bytes<int> affixIDs = new FixedList32Bytes<int>();
                foreach (int affixID in seed.AffixIDs)
                {
                    if (affixIDs.Length < affixIDs.Capacity)
                    {
                        affixIDs.Add(affixID);
                    }
                    else
                    {
                        Debug.LogWarning($"Item {seed.ItemID} has more affixes than the maximum supported. Some affixes will be ignored.");
                        break;
                    }
                }
                RuntimeItemManager.ApplyAffixes(seed.ItemID, affixIDs);
            }
        }

        private void RestoreCombatState(SavedGameData data, ref BattleState battleState)
        {
            if (data == null) return;

            battleState.initiativeSortedIDs.Clear();
            if (data.InitiativeSortedIDs != null)
            {
                foreach (var id in data.InitiativeSortedIDs)
                {
                    battleState.initiativeSortedIDs.Add(id);
                }
            }

            battleState.activeQueueIDs.Clear();
            if (data.ActiveQueueIDs != null)
            {
                foreach (var id in data.ActiveQueueIDs)
                {
                    battleState.activeQueueIDs.Add(id);
                }
            }

            battleState.waitStackIDs.Clear();
            if (data.WaitStackIDs != null)
            {
                foreach (var id in data.WaitStackIDs)
                {
                    battleState.waitStackIDs.Add(id);
                }
            }

            battleState.currentActiveBlockIDs.Clear();
            if (data.CurrentActiveBlockIDs != null)
            {
                foreach (var id in data.CurrentActiveBlockIDs)
                {
                    battleState.currentActiveBlockIDs.Add(id);
                }
            }

            battleState.unitsFinishedThisBlockIDs.Clear();
            if (data.UnitsFinishedThisBlockIDs != null)
            {
                foreach (var id in data.UnitsFinishedThisBlockIDs)
                {
                    battleState.unitsFinishedThisBlockIDs.Add(id);
                }
            }

            Debug.Log("<color=cyan>[存档系统]</color> 战斗回合序列已重水合完毕。");
        }

        private SceneData GetCurrentSceneData() => new SceneData(Scene.SampleLevel);
    }
}