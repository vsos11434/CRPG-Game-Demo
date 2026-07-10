using System.Collections;
using System.Linq;
using UnityEngine;

public class ExplorationHeartbeatManager : MonoBehaviour
{
    [Header("CRPG 节拍设置")]
    [Tooltip("一轮探索回合的时间 (通常为 6 秒)")]
    public float tickInterval = 6.0f;

    [Header("宏观概率控制参数")]
    [Tooltip("低位警戒线：期望同时移动的最少人数 (x)")]
    public float lowThreshold = 1.0f;

    [Tooltip("高位警戒线：期望同时移动的最多人数 (n)")]
    public float highThreshold = 3.0f;

    [Tooltip("针对低位风险的严格度权重 (Wy)")]
    public float weightLow = 1.64f; [Tooltip("针对高位风险的严格度权重 (Wm)")]
    public float weightHigh = 1.28f;

    /*
        p = (x * Wm + n * Wy) / (N * (Wm + Wy))

        p：每隔一段时间，地图上的每个敌人独立拥有的决定是否要走动的概率。
        N：决定时场上敌人的总数。
        x：低位警戒线（我希望同时决定移动的敌人数量不低于这个值）
        n：高位警戒线（我希望同时决定移动的敌人数量不高于这个值）。
        Wy：针对低位风险的严格度权重。它对应数量小于 x 的可能性
        Wm：针对高位风险的严格度权重。它对应数量大于 n 的可能性

        举例：
        如果要求概率为 10% (比较宽松)：权重可选 1.28
        如果要求概率为 5% (常用标准)：权重可选 1.64
        如果要求概率为 1% (非常严格)：权重可选 2.33
        如果要求概率为 0.1% (极其严苛)：权重可选 3.09

        通过  Dice.Roll(1, 100p)/100 < p 判断可以近似地模拟这个根据p判断是否要走动的过程
    */

    private Coroutine heartbeatRoutine;
    private bool isPumping = false;

    private void OnEnable()
    {
        CombatEvent.OnCombatStarted += StopHeartbeat;
        CombatEvent.OnCombatEnded += StartHeartbeat;

        CombatEvent.OnRoundStarted += HandleRoundStartedInCombat;

        EventManager.OnGameLoadCompleted += HandleGameLoaded;
    }

    private void OnDisable()
    {
        CombatEvent.OnCombatStarted -= StopHeartbeat;
        CombatEvent.OnCombatEnded -= StartHeartbeat;
        CombatEvent.OnRoundStarted -= HandleRoundStartedInCombat;
        EventManager.OnGameLoadCompleted -= HandleGameLoaded;
    }

    private void Start()
    {
        StartHeartbeat();
    }

    private void HandleGameLoaded(GameState restoredState)
    {
        if (restoredState == GameState.Exploration)
        {
            StartHeartbeat();
        }
        else
        {
            StopHeartbeat();
        }
    }

    private void HandleRoundStartedInCombat(int roundIndex)
    {
        Debug.Log($"<color=white>[探索心脏]</color> 场内进入第 {roundIndex} 轮，触发一次场外时间流动！");
        HandleEnemyRoaming();
    }

    private void StartHeartbeat()
    {
        if (isPumping) return;

        heartbeatRoutine = StartCoroutine(HeartbeatRoutine());
    }

    private void StopHeartbeat()
    {
        if (heartbeatRoutine != null) StopCoroutine(heartbeatRoutine);
        isPumping = false;
        Debug.Log("<color=grey>[探索心脏]</color> 战斗/事件触发，心跳已挂起。");
    }

    private IEnumerator HeartbeatRoutine()
    {
        isPumping = true;

        while (true)
        {
            yield return new WaitForSeconds(tickInterval);

            if (TurnManager.Instance == null || TurnManager.Instance.currentState != GameState.Exploration) { continue; }

            HandleEnemyRoaming();
        }
    }

    public void HandleEnemyRoaming()
    {
        int N = GetActiveEnemyCount();

        if (N <= 0) return;

        float p = CalculateRoamingProbability(N);

        Debug.Log($"<color=white>[探索心脏]</color> 滴答！当前敌人总数: {N}, 算出漫游概率: {(p * 100):F1}%");

        ExplorationEvent.TriggerExplorationTick(p);
    }

    private int GetActiveEnemyCount()
    {
        if (TurnManager.Instance == null || TurnManager.Instance.allUnitsInBattle == null) return 0;

        return TurnManager.Instance.allUnitsInBattle.Count(u =>
            u != null &&
            TurnManager.Instance != null &&
            TurnManager.Instance.RealBattleState.IsValidBattleID(u.battleID) &&
            !u.GetStateRef().isDead &&
            u.controller != UnitController.Player &&
            u.controller != UnitController.AllyAI);
    }

    private float CalculateRoamingProbability(int N)
    {
        float numerator = (lowThreshold * weightHigh) + (highThreshold * weightLow);
        float denominator = N * (weightHigh + weightLow);

        if (denominator <= 0f) return 0f;

        float p = numerator / denominator;

        return Mathf.Clamp01(p);
    }
}