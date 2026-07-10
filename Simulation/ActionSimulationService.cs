using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class ActionSimulationService : MonoBehaviour
{
    public static ActionSimulationService Instance { get; private set; }

    [Header("防抖与表现设置")]
    [Tooltip("鼠标停留多久后才开始底层管线运算？(秒，建议 0.1 ~ 0.15)")]
    public float calculationDelay = 0.15f;

    [Tooltip("鼠标改变目标时，旧数字多久后消失？(秒，设为0即瞬间消失)")]
    public float clearDelay = 0.0f;

    private float _calcTimer = 0f;
    private bool _isPendingCalc = false;

    private float _clearTimer = 0f;
    private bool _isPendingClear = false;

    private BaseAction _pendingAction;
    private ActionPayload _pendingPayload;

    private int2 _lastHoveredPos = new int2(-1, -1);

    private Dictionary<int, float> _probabilityMap = new Dictionary<int, float>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        EventManager.OnActionHoverChanged += HandleActionHoverChanged;
        EventManager.OnActionProbabilityCleared += HandleProbabilityCleared;
    }

    private void OnDisable()
    {
        EventManager.OnActionHoverChanged -= HandleActionHoverChanged;
        EventManager.OnActionProbabilityCleared -= HandleProbabilityCleared;
    }

    private void Update()
    {
        if (_isPendingClear)
        {
            _clearTimer -= Time.deltaTime;
            if (_clearTimer <= 0f)
            {
                _isPendingClear = false;
                EventManager.TriggerActionProbabilityCleared();
            }
        }

        if (_isPendingCalc)
        {
            _calcTimer -= Time.deltaTime;
            if (_calcTimer <= 0f)
            {
                _isPendingCalc = false;
                ExecuteSimulation();
            }
        }
    }

    private void HandleActionHoverChanged(BaseAction action, ActionPayload payload)
    {
        int2 newTargetPos = payload.TargetGridPos;

        if (newTargetPos.Equals(_lastHoveredPos) && _pendingAction == action) return;

        _lastHoveredPos = newTargetPos;
        _pendingAction = action;
        _pendingPayload = payload;

        _calcTimer = calculationDelay;
        _isPendingCalc = true;

        _clearTimer = clearDelay;
        _isPendingClear = true;
    }

    private void HandleProbabilityCleared()
    {
        _isPendingClear = false; _lastHoveredPos = new int2(-1, -1);
        _probabilityMap.Clear();
    }

    private void ExecuteSimulation()
    {
        if (UnitActionSystem.Instance != null && UnitActionSystem.Instance.SelectedAction != _pendingAction)
        {
            return;
        }

        if (_pendingAction == null || TurnManager.Instance == null) return;

        ref BattleState realState = ref TurnManager.Instance.RealBattleState;
        if (!realState.IsAllocated) return;

        _isPendingClear = false;

        BattleState sandboxState = realState.Clone(true, Allocator.TempJob);
        sandboxState.isSimulation = true;
        GlobalData globalData = new GlobalData(
    in GridPositionProcessor.CachedSharedData,
    in RuntimeItemManager.ItemDB,
    in SurfaceRegistry.SurfaceLookup, in UnitFactRegistry.GlobalFactDataMap, in SpellRegistry.BakedSpellData);

        FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
        _probabilityMap.Clear();

        try
        {
            UnitActionPipeline.ProcessAction(ref sandboxState, in _pendingPayload, in globalData, ref chances);

            if (chances.Length == 0)
            {
                EventManager.TriggerActionProbabilityCleared();
                return;
            }

            Debug.Log($"<color=#FFFF00>[探针3: 预测服务]</color> 沙盒管线计算完毕！管线返回的概率数组长度为: {chances.Length}");

            if (chances.Length == 0) return;
            MapChancesToTargets(ref sandboxState, in globalData, ref chances);

            Debug.Log($"<color=#FFA500>[探针4: 预测服务]</color> 目标映射完毕！字典中合法目标的数量为: {_probabilityMap.Count}");

            if (_probabilityMap.Count > 0)
            {
                EventManager.TriggerActionProbabilityEvaluated(_probabilityMap);
            }
            else
            {
                EventManager.TriggerActionProbabilityCleared();
            }
        }
        finally
        {
            sandboxState.Dispose();
        }
    }

    private void MapChancesToTargets(ref BattleState sandboxState, in GlobalData globalData, ref FixedList32Bytes<float> chances)
    {
        ActionID actionID = _pendingPayload.ActionID;
        int targetX = _pendingPayload.TargetGridPos.x;
        int targetY = _pendingPayload.TargetGridPos.y;

        if (actionID == ActionID.MainHandAttack || actionID == ActionID.Push || actionID == ActionID.Help)
        {
            int defenderID = sandboxState.GetDynamicState(targetX, targetY).occupyingUnitID;
            if (sandboxState.IsValidBattleID(defenderID))
            {
                _probabilityMap.Add(defenderID, chances[0]);
            }
        }
        else if (actionID == ActionID.Throw)
        {
            if (RuntimeItemManager.TryGetThrow(in globalData.ItemDB, _pendingPayload.ItemUUID, out ThrowComponent throwComp))
            {
                FixedList512Bytes<int> affectedIDs = PathfindingUtility.GetUnitIDsInCombatRange(
    ref sandboxState, targetX, targetY, throwComp.ThrowMinRange, throwComp.ThrowAoeRadius,
    in globalData.GridData, false, true, throwComp.ThrowAoePattern, -1);

                for (int i = 0; i < math.min(affectedIDs.Length, chances.Length); i++)
                {
                    _probabilityMap.Add(affectedIDs[i], chances[i]);
                }
            }
        }
        else if (actionID == ActionID.SpellCast)
        {
            if (globalData.BakedSpellData.TryGetValue(_pendingPayload.ItemUUID, out SpellData spell))
            {
                FixedList512Bytes<int> affectedIDs = PathfindingUtility.GetUnitIDsInCombatRange(
                    ref sandboxState, targetX, targetY, spell.EffectMinRange, spell.EffectMaxRange,
                    in globalData.GridData, false, true, spell.EffectPattern, -1);

                for (int i = 0; i < math.min(affectedIDs.Length, chances.Length); i++)
                {
                    _probabilityMap.Add(affectedIDs[i], chances[i]);
                }
            }
        }
    }
}