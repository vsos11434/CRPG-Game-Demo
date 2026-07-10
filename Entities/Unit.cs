using System;
using System.Collections.Generic;
using UnityEngine;

public class Unit : MonoBehaviour
{
    public UnitPresentation Presentation { get; private set; }

    [Obsolete]
    public Node2D CurrentLogicalNode { get; private set; }

    [Header("身份信息")]
    public string unitName;

    public UnitFaction faction = UnitFaction.PlayerParty;
    public UnitController controller = UnitController.Player;

    [Header("角色档案配置 (ScriptableObject)")]
    public CharacterTemplate templateSO;

    [Header("运行时的纯数据 (存档核心)")]
    public CharacterRuntimeData characterSheet;

    public UnitFactTree talentTree;
    public LevelCurveDefinition levelCurve;

    public int globalID { get; private set; }
    public int battleID = -1;

    public ActionID availableActionFlags;

    [Header("UI 布局")]
    public Dictionary<int, ActionID> actionLayoutMemory = new Dictionary<int, ActionID>();

    public bool hasCustomLayout = false;

    [Header("能力缓存")]
    private Dictionary<ActionID, BaseAction> actionCache = new Dictionary<ActionID, BaseAction>();

    [Header("初始法术")]
    public List<SpellDefinition> initialSpells = new List<SpellDefinition>();

    public IEnumerable<BaseAction> GetAllCachedActions() => actionCache.Values;

    public BaseAction GetAction(ActionID id)
    {
        if (actionCache.TryGetValue(id, out BaseAction action))
            return action;
        return null;
    }

    public ref UnitState GetStateRef()
    {
        if (TurnManager.Instance != null &&
    TurnManager.Instance.RealBattleState.IsAllocated &&
    this.battleID != -1)
        {
            return ref TurnManager.Instance.RealBattleState.GetUnitState(this.battleID);
        }

        return ref UnitRegistry.GetState(this.globalID);
    }

    public int maxActionPoints = 1;

    public int maxBonusActionPoints = 1;

    public int retaliationsPerRound = 1;

    public int maxMovePoints = 6;

    public int armorClass = 10;

    public bool isTurnActive { get => GetStateRef().isTurnActive; set => GetStateRef().isTurnActive = value; }
    public int initiative { get => GetStateRef().initiative; set => GetStateRef().initiative = value; }
    public int currentMovePoints { get => GetStateRef().currentMovePoints; set => GetStateRef().currentMovePoints = value; }
    public int actionPoints { get => GetStateRef().actionPoints; set => GetStateRef().actionPoints = value; }
    public int bonusActionPoints { get => GetStateRef().bonusActionPoints; set => GetStateRef().bonusActionPoints = value; }
    public bool hasWaitedThisTurn { get => GetStateRef().hasWaitedThisRound; set => GetStateRef().hasWaitedThisRound = value; }

    [Obsolete]
    public UnitMovement movement;

    [Obsolete]
    public CharacterStats stats;

    [Obsolete]
    public EquipmentSystem equipmentSystem;

    private void Awake()
    {
        Debug.Log($"<color=white>[Unit 生命周期]</color> {gameObject.name} Awake! 当前帧: {Time.frameCount}");

        if (templateSO != null && characterSheet.TemplateID == 0)
        {
            characterSheet = new CharacterRuntimeData(templateSO);
            Debug.Log($"<color=green>[数据构建]</color> {unitName} 成功从模板 {templateSO.name} 初始化了运行时数据。");
        }

        movement = GetComponent<UnitMovement>();
        stats = GetComponent<CharacterStats>();
        equipmentSystem = GetComponent<EquipmentSystem>();
        Presentation = GetComponent<UnitPresentation>();

        BaseAction[] allActions = GetComponents<BaseAction>();

        Debug.Log($"<color=white> {unitName} 本次共抓取到 {allActions.Length} 个 BaseAction 组件 </color>");

        foreach (var action in allActions)
        {
            if (action.actionID != ActionID.None)
            {
                if (actionCache.ContainsKey(action.actionID))
                {
                    Debug.LogError($"<color=red>【严重覆盖警告】{unitName} 身上的 {action.actionID} 坑位发生撞车！原本的 {actionCache[action.actionID].GetType().Name} 被后来的 {action.GetType().Name} 彻底抹杀了！</color>");
                }
                actionCache[action.actionID] = action;
            }
            else
            {
                Debug.LogWarning($"【策划填表警告】{unitName} 身上的 {action.GetType().Name} 没有配置 ActionID！");
            }
        }
    }

    private void Start()
    {
        EventManager.OnActionLayoutSwapRequested += HandleLayoutSwapRequested;
    }

    private void OnDestroy()
    {
        Debug.Log($"<color=orange>[Unit 生命周期]</color> {gameObject.name} 被销毁！准备注销 ID:{globalID}。IsLoadingGame 当前状态: {SaveSystem.SaveLoadManager.IsLoadingGame}。当前帧: {Time.frameCount}");
        EventManager.OnActionLayoutSwapRequested -= HandleLayoutSwapRequested;

        if (SaveSystem.SaveLoadManager.IsLoadingGame)
        {
            Debug.Log($"<color=green>  -> 拦截成功！</color> 正在读档，保留新户籍。");
            return;
        }

        Debug.Log($"<color=red>  -> 执行注销！</color> 户籍 {globalID} 被抹除！");
        UnitRegistry.Unregister(globalID);
    }

    public void GenerateRawState()
    {
        ref UnitState state = ref GetStateRef();

        state.faction = this.faction;
        state.controller = this.controller;
        state.baseStats.maxActionPoints = this.maxActionPoints;
        state.baseStats.maxBonusActionPoints = this.maxBonusActionPoints;
        state.baseStats.maxMovePoints = this.maxMovePoints;
        state.baseStats.RetaliationsPerRound = this.retaliationsPerRound;

        state.baseStats.strength = stats != null ? stats.Strength : 0;
        state.baseStats.dexterity = stats != null ? stats.Dexterity : 0;
        state.baseStats.constitution = stats != null ? stats.Constitution : 0;
        state.baseStats.spirit = stats != null ? stats.Spirit : 0;
        state.baseStats.charisma = stats != null ? stats.Charisma : 0;

        state.baseStats.armorClass = this.armorClass;
        state.baseStats.maxHP = stats != null ? stats.MaxHP : 0;
        state.currentHP = stats != null ? stats.currentHP : 0;

        state.availableActionFlags = this.availableActionFlags;

        InventorySystem inventory = GetComponent<InventorySystem>();
        if (inventory != null)
        {
            inventory.BakeToSandbox(ref TurnManager.Instance.RealBattleState, this.battleID, this.globalID);
        }

        state.knownSpells.Clear(); if (initialSpells != null && initialSpells.Count > 0)
        {
            foreach (var spellDef in initialSpells)
            {
                if (spellDef != null)
                {
                    state.knownSpells.Add(new SpellState(spellDef.spellID, 0));
                }
            }
        }
    }

    public void EnterGrid(Node2D initialNode)
    {
        if (initialNode == null)
        {
            Debug.LogError($"【错误】{unitName} 尝试进入地图，但 initialNode 为空！");
            return;
        }

        if (TurnManager.Instance != null && TurnManager.Instance.grid != null)
        {
            SetLogicalNode(initialNode);

            if (GetStateRef().faction != UnitFaction.PlayerParty)
            {
                ExplorationEnemyAI explorationEnemyAI = GetComponent<ExplorationEnemyAI>();
                if (explorationEnemyAI != null)
                {
                    explorationEnemyAI.SetAnchor(initialNode);
                }
                else
                {
                    Debug.LogWarning($"【系统】非玩家单位 {unitName} 缺少 ExplorationEnemyAI 组件。");
                }
            }
            Debug.Log($"<color=green>【系统】{unitName} 已进入战斗地图，初始位置设定在 ({initialNode.gridX}, {initialNode.gridY})。</color>");
        }
    }

    public void ForceRegisterIfNeeded()
    {
        if (globalID == 0)
        {
            globalID = UnitRegistry.Register(this);
            Debug.Log($"<color=yellow>【补票注册】隐藏单位 {unitName} 被抓取入场，强制分配 globalID: {globalID}</color>");
        }
    }

    [Obsolete]
    public Node2D GetCurrentLogicalNode()
    {
        if (TurnManager.Instance != null && TurnManager.Instance.RealBattleState.IsAllocated && this.battleID != -1)
        {
            return GridPositionProcessor.GetLogicalNode(GetStateRef().gridX, GetStateRef().gridY);
        }

        Debug.LogError($"[Unit] {gameObject.name} 无法获取逻辑节点，因为 TurnManager 或战斗状态尚未初始化！请检查调用时机。");

        return CurrentLogicalNode;
    }

    public Vector3 GetCurrentLogicalPosition()
    {
        return transform.position - new Vector3(0, Presentation.visualOffsetY, 0);
    }

    public void SetLogicalNode(Node2D node)
    {
        if (node == null)
        {
            Debug.LogError($"[Unit] {gameObject.name} 尝试设置一个空的 Node！");
            return;
        }

        if (TurnManager.Instance != null && TurnManager.Instance.RealBattleState.IsAllocated && this.battleID != -1)
        {
            GridPositionProcessor.UpdateLogicalPosition(
    ref TurnManager.Instance.RealBattleState, GetStateRef().battleID, node.gridX, node.gridY);
        }

        if (Presentation != null)
        {
            Presentation.SetSortingLayerByFloor(node.floorHeight);
        }

        CurrentLogicalNode = node;
    }

    private void HandleLayoutSwapRequested(Unit targetUnit, int slotAId, int slotBId)
    {
        if (targetUnit != this) return;

        ActionID actionA = actionLayoutMemory.TryGetValue(slotAId, out var a) ? a : ActionID.None;
        ActionID actionB = actionLayoutMemory.TryGetValue(slotBId, out var b) ? b : ActionID.None;

        actionLayoutMemory[slotAId] = actionB;
        actionLayoutMemory[slotBId] = actionA;

        Debug.Log($"【系统】{unitName} 的技能图纸已更新: 槽位 {slotAId} 和 {slotBId} 发生互换。");
    }

    [Obsolete]
    public void RequestLevelUp()
    {
        int currentPartyExp = GlobalStateRegistry.PartyRoster.PartyState.totalExperience;

        int levelsGained = UnitProgressionUtility.ProcessLevelUp(
    ref this.characterSheet,
    currentPartyExp,
    this.levelCurve
);

        if (levelsGained > 0)
        {
            Debug.Log($"<color=yellow>【表现层】{unitName} 连升 {levelsGained} 级！</color>");
        }
    }

    public void ForceOverwriteIDsFromSave(int savedGlobalID, int savedBattleID)
    {
        Debug.Log($"<color=magenta>[身份恢复]</color> {unitName} 正在重置 ID 为 Global:{savedGlobalID}, Battle:{savedBattleID}");

        if (this.globalID != 0)
        {
            UnitRegistry.Unregister(this.globalID);
        }

        this.globalID = savedGlobalID;
        this.battleID = savedBattleID;

        UnitRegistry.ForceRegisterWithSpecificID(this, savedGlobalID);

        InventorySystem inventory = GetComponent<InventorySystem>();
        if (inventory != null)
        {
            inventory.RestoreFromSandbox(this.battleID, this.globalID);
        }
    }

    public void ResetForReuse()
    {
        StopAllCoroutines();

        if (Presentation != null)
        {
            Presentation.StopAllCoroutines();
            Presentation.SetDefaultState(); Presentation.SetHitState(false);
            Presentation.SetWalkingState(false);
            Presentation.SetAirborneState(false);

            Presentation.SetCorpseSortingOrder(false);
            Presentation.SetPhysicsEnabled(true);
        }

        this.CurrentLogicalNode = null;

        ExplorationEnemyAI ai = GetComponent<ExplorationEnemyAI>();
        if (ai != null)
        {
            ai.StopAllCoroutines();
        }

        UnitMovement mv = GetComponent<UnitMovement>();
        if (mv != null)
        {
            mv.StopAllCoroutines();
        }
    }

    public void ClearIdentityForRecycle()
    {
        this.globalID = 0;
        this.battleID = -1;
    }
}