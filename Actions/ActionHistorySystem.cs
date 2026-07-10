using System.Collections.Generic;
using UnityEngine;

public class ActionHistorySystem : MonoBehaviour
{
    public static ActionHistorySystem Instance { get; private set; }

    private Stack<MoveSnapshot> moveHistoryStack = new Stack<MoveSnapshot>();

    public bool HasHistory => moveHistoryStack.Count > 0;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        CombatEvent.OnUnitTookDamage += HandleUnitTookDamage;
        CombatEvent.OnUnitDied += HandleUnitDied;
    }

    private void OnDisable()
    {
        CombatEvent.OnUnitTookDamage -= HandleUnitTookDamage;
        CombatEvent.OnUnitDied -= HandleUnitDied;
    }

    public void PushMoveSnapshot(MoveSnapshot snapshot)
    {
        moveHistoryStack.Push(snapshot);
        Debug.Log($"[ActionHistory] 存入快照。当前栈大小: {moveHistoryStack.Count}");
    }

    public void ClearHistory()
    {
        if (moveHistoryStack.Count > 0)
        {
            Debug.Log("[ActionHistory] 历史记录已清除 (状态变化/Commit)");
            moveHistoryStack.Clear();
        }
    }

    public MoveSnapshot PopLastSnapshot()
    {
        if (moveHistoryStack.Count > 0)
        {
            return moveHistoryStack.Pop();
        }

        return default(MoveSnapshot);
    }

    public void TryUndoLastMove(Unit targetUnit)
    {
        if (moveHistoryStack.Count == 0)
        {
            Debug.Log("[ActionHistory] 没有可撤回的移动");
            return;
        }

        MoveSnapshot snapshot = moveHistoryStack.Pop();

        if (snapshot.triggeredOA)
        {
            Debug.LogWarning("[ActionHistory] 无法撤回：该次移动触发了借机攻击！");
            ClearHistory();
            return;
        }

        Unit realActor = snapshot.actor;

        if (realActor == null || realActor.GetStateRef().isDead || realActor.GetStateRef().currentHP <= 0)
        {
            Debug.LogWarning($"[ActionHistory] 撤回失败：单位 {realActor?.unitName} 已死亡或非法。");
            ClearHistory();
            return;
        }

        realActor.SetLogicalNode(snapshot.previousNode);

        Vector3 visualOffset = new Vector3(0, realActor.Presentation.visualOffsetY, 0);
        realActor.transform.position = snapshot.previousNode.worldPosition + visualOffset;

        realActor.currentMovePoints = snapshot.previousMovePoints;

        ref UnitState uState = ref TurnManager.Instance.RealBattleState.GetUnitState(realActor.battleID);
        if (!uState.IsEmpty)
        {
            uState.gridX = snapshot.previousNode.gridX;
            uState.gridY = snapshot.previousNode.gridY;
            uState.currentMovePoints = snapshot.previousMovePoints;

            TurnManager.Instance.SetNodeOccupant(uState.gridX, uState.gridY, realActor.battleID);
        }

        Debug.Log($"[ActionHistory] 撤回成功。回到: {snapshot.previousNode.gridX},{snapshot.previousNode.gridY} | MP恢复为: {snapshot.previousMovePoints}");
    }

    private void HandleUnitTookDamage(DamageEventContext context)
    {
        Debug.Log($"[ActionHistory] 检测到单位 {context.Target.unitName} 受伤，清空撤回历史。");
        ClearHistory();
    }

    private void HandleUnitDied(DeathEventContext context)
    {
        Debug.Log($"[ActionHistory] 检测到单位 {UnitRegistry.GetAvatarByBattleID(context.DeadUnitID).unitName} 死亡，清空撤回历史。");
        ClearHistory();
    }
}