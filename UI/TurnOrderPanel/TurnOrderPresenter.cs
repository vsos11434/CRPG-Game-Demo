using System.Collections.Generic;
using UIGuild;
using Unity.Collections;
using UnityEngine;
using static CombatEvent;

[UIRoute(UIContext.Combat, autoOpen: true)]
public class TurnOrderPresenter : MonoBehaviour, IUIContract
{
    [Header("=== 泛UI契约配置 ===")]
    [field: SerializeField] public UILayer UILayer { get; set; }

    [field: SerializeField] public bool IsEscapable { get; set; } = false; [field: SerializeField] public Transform Transform { get; set; }
    [field: SerializeField] public GameObject GameObject { get; set; }
    [field: SerializeField] public UIContext ValidContexts { get; set; }

    [Header("=== 前线部队引用 ===")]
    [SerializeField] private TurnOrderPanel turnOrderPanel;

    [SerializeField] private CanvasGroup canvasGroup;

    private List<PortraitUIData> uiDataBuffer = new List<PortraitUIData>();

    private void Awake()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        Close();
    }

    private void OnEnable()
    {
        CombatEvent.OnCombatStarted += HandleTurnOrderChanged;
        CombatEvent.OnRoundStarted += HandleRoundStarted;

        CombatEvent.OnTurnStarted += HandleTurnStateChanged;
        CombatEvent.OnTurnEnded += HandleTurnStateChanged;

        CombatEvent.OnActiveUnitSwitched += HandleFocusSwitched;

        CombatEvent.OnUnitTookDamage += HandleUnitHealthChanged;
        CombatEvent.OnUnitDied += HandleUnitDeath;

        CombatEvent.OnUnitHealed += HandleUnitHealed;
        CombatEvent.OnUnitRevived += HandleUnitRevived;

        CombatEvent.OnTurnOrderPortraitClicked += HandlePortraitClicked;

        CombatEvent.OnCombatEnded += HandleTurnOrderChanged;
        CombatEvent.OnAddUnitToOngoingCombat += HandleAddUnitToOngoingCombat;
    }

    private void OnDisable()
    {
        CombatEvent.OnCombatStarted -= HandleTurnOrderChanged;
        CombatEvent.OnRoundStarted -= HandleRoundStarted;
        CombatEvent.OnTurnStarted -= HandleTurnStateChanged;
        CombatEvent.OnTurnEnded -= HandleTurnStateChanged;
        CombatEvent.OnActiveUnitSwitched -= HandleFocusSwitched;
        CombatEvent.OnUnitTookDamage -= HandleUnitHealthChanged;
        CombatEvent.OnUnitDied -= HandleUnitDeath;
        CombatEvent.OnUnitHealed -= HandleUnitHealed;
        CombatEvent.OnUnitRevived -= HandleUnitRevived;
        CombatEvent.OnTurnOrderPortraitClicked -= HandlePortraitClicked;
        CombatEvent.OnCombatEnded -= HandleTurnOrderChanged;
        CombatEvent.OnAddUnitToOngoingCombat -= HandleAddUnitToOngoingCombat;
    }

    public void Open()
    {
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        Refresh();
    }

    public void Close()
    {
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }

    public void Refresh()
    {
        RefreshTurnOrderUI();
    }

    private void HandleTurnOrderChanged() => RefreshTurnOrderUI();

    private void HandleRoundStarted(int round) => RefreshTurnOrderUI();

    private void HandleTurnStateChanged(Unit u) => RefreshTurnOrderUI();

    private void HandleFocusSwitched(ActiveUnitSwitchContext ctx) => RefreshTurnOrderUI();

    private void HandleUnitHealthChanged(DamageEventContext ctx) => RefreshTurnOrderUI();

    private void HandleUnitDeath(DeathEventContext ctx) => RefreshTurnOrderUI();

    private void HandleUnitHealed(HealEventContext ctx) => RefreshTurnOrderUI();

    private void HandleUnitRevived(ReviveEventContext ctx) => RefreshTurnOrderUI();

    private void HandleAddUnitToOngoingCombat(int battleID) => RefreshTurnOrderUI();

    [ContextMenu("Force Refresh UI")]
    public void RefreshTurnOrderUI()
    {
        if (TurnManager.Instance == null || TurnManager.Instance.currentState != GameState.Combat) return;

        ref BattleState state = ref TurnManager.Instance.RealBattleState;
        if (!state.IsAllocated) return;

        uiDataBuffer.Clear();

        List<PortraitUIData> activeDelayedList = new List<PortraitUIData>();

        for (int i = 0; i < state.initiativeSortedIDs.Length; i++)
        {
            int battleID = state.initiativeSortedIDs[i];
            if (!state.IsValidBattleID(battleID)) continue;

            ref UnitState uState = ref state.GetUnitState(battleID);

            if (uState.IsEmpty) continue;

            PortraitUIData mainData = BuildDataForUnit(battleID, ref state);
            mainData.uiKey = battleID;

            if (uState.hasWaitedThisRound)
            {
                mainData.isTurnFinished = true; mainData.isChosen = false; mainData.isActiveBlock = false;
            }

            uiDataBuffer.Add(mainData);

            if (uState.hasWaitedThisRound && state.waitStackIDs.IndexOf(battleID) == -1)
            {
                PortraitUIData cloneData = BuildDataForUnit(battleID, ref state);
                cloneData.uiKey = -battleID;
                bool inCurrentBlock = state.currentActiveBlockIDs.IndexOf(battleID) != -1;
                bool finishedInBlock = state.unitsFinishedThisBlockIDs.IndexOf(battleID) != -1;
                cloneData.isTurnFinished = finishedInBlock;

                activeDelayedList.Add(cloneData);
            }
        }

        bool hasWaiters = activeDelayedList.Count > 0 || state.waitStackIDs.Length > 0;
        if (hasWaiters)
        {
            uiDataBuffer.Add(new PortraitUIData { uiKey = -999999, isWaitStackSymbol = true });

            uiDataBuffer.AddRange(activeDelayedList);

            for (int i = 0; i < state.waitStackIDs.Length; i++)
            {
                int waitID = state.waitStackIDs[i];
                if (!state.IsValidBattleID(waitID)) continue;

                ref UnitState uState = ref state.GetUnitState(waitID);
                if (uState.IsEmpty) continue;

                PortraitUIData cloneData = BuildDataForUnit(waitID, ref state);

                cloneData.uiKey = -waitID;

                cloneData.isTurnFinished = false;
                uiDataBuffer.Add(cloneData);
            }
        }

        turnOrderPanel.RefreshSequence(uiDataBuffer);
    }

    private PortraitUIData BuildDataForUnit(int battleID, ref BattleState battleState)
    {
        PortraitUIData data = new PortraitUIData();
        data.battleID = battleID;
        data.isWaitStackSymbol = false;

        Unit avatar = UnitRegistry.GetAvatarByBattleID(battleID);
        if (avatar != null && avatar.Presentation != null)
        {
            data.portraitSprite = avatar.Presentation.turnOrderPortrait;
            data.factionColor = avatar.Presentation.factionColor;

            float maxHp = StatQueryPipeline.GetStat(ref battleState, in UnitFactRegistry.GlobalFactDataMap, battleID, StatQueryPhase.MaxHP, in RuntimeItemManager.ItemDB);
            data.hpRatio = maxHp > 0 ? (battleState.GetUnitState(battleID).currentHP / maxHp) : 0f;
        }

        ref UnitState uState = ref battleState.GetUnitState(battleID);
        data.isDead = uState.isDead;

        if (data.isDead)
        {
            data.isChosen = false;

            bool isDeadInCurrentBlock = battleState.currentActiveBlockIDs.IndexOf(battleID) != -1;
            bool isDeadFinishedInBlock = battleState.unitsFinishedThisBlockIDs.IndexOf(battleID) != -1;
            data.isActiveBlock = isDeadInCurrentBlock && !isDeadFinishedInBlock;

            data.isTurnFinished = false; return data;
        }

        data.isChosen = (battleState.currentTurnUnitID == battleID);

        bool inCurrentBlock = battleState.currentActiveBlockIDs.IndexOf(battleID) != -1;
        bool finishedInBlock = battleState.unitsFinishedThisBlockIDs.IndexOf(battleID) != -1;
        data.isActiveBlock = inCurrentBlock && !finishedInBlock;

        bool inActiveQueue = battleState.activeQueueIDs.IndexOf(battleID) != -1;
        bool inWaitStack = battleState.waitStackIDs.IndexOf(battleID) != -1;

        if (inCurrentBlock)
        {
            data.isTurnFinished = finishedInBlock;
        }
        else
        {
            data.isTurnFinished = !inActiveQueue || inWaitStack;
        }

        return data;
    }

    private void HandlePortraitClicked(int battleID)
    {
        if (TurnManager.Instance == null || TurnManager.Instance.currentState != GameState.Combat) return;

        Unit targetUnit = TurnManager.Instance.GetAvatarByBattleID(battleID);
        if (targetUnit == null) return;

        EventManager.TriggerCameraFocusRequested(targetUnit.GetStateRef().battleID);

        Unit prevUnit = TurnManager.Instance.currentUnit;

        if (TurnLifecycleProcessor.TryManualSwitchFocus(ref TurnManager.Instance.RealBattleState, battleID))
        {
            CombatEvent.TriggerActiveUnitSwitched(new ActiveUnitSwitchContext
            {
                PrevUnit = prevUnit,
                CurrentUnit = targetUnit
            });
            Debug.Log($"<color=yellow>[行动条交互]</color> 玩家通过行动条点击，强制将焦点切换至: {targetUnit.unitName}");
        }
    }
}