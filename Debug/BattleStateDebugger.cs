using System.Text;
using Unity.Collections;
using UnityEngine;

public class BattleStateDebugger : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12))
        {
            DumpRealBattleState();
        }
    }

    [ContextMenu("Dump RealBattleState")]
    public void DumpRealBattleState()
    {
        if (TurnManager.Instance == null)
        {
            Debug.LogWarning("TurnManager.Instance 尚未初始化！");
            return;
        }

        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        if (!state.IsAllocated)
        {
            Debug.Log("[BattleState Dump] 当前物理沙盘 (RealBattleState) 尚未分配内存 (IsAllocated = false)。");
            return;
        }

        StringBuilder sb = new StringBuilder();

        sb.Append($"[BattleState Dump] Sim:{state.isSimulation} | ");
        sb.Append($"Grid:{state.gridSizeX}x{state.gridSizeY} | ");
        sb.Append($"Round:{state.currentRoundIndex} | ");
        sb.Append($"CurrentTurnUnitID:{state.currentTurnUnitID} | ");
        sb.Append($"DmgDepth:{state.damagePipelineDepth} | ");
        sb.Append($"HealDepth:{state.healPipelineDepth} | ");

        sb.Append($"StatDirtyMask:{state.globalStatDirtyMask:X} | ");
        sb.Append($"UnitDirtyMask:{state.globalUnitStateDirtyMask:X} | ");
        sb.Append($"UnfinishedMask:{state.unfinishedUnitsThisRoundMask:X} | ");

        sb.Append($"InitQ:[{FormatFixedList(state.initiativeSortedIDs)}] | ");
        sb.Append($"ActiveQ:[{FormatFixedList(state.activeQueueIDs)}] | ");
        sb.Append($"WaitQ:[{FormatFixedList(state.waitStackIDs)}] | ");
        sb.Append($"ActiveBlock:[{FormatFixedList(state.currentActiveBlockIDs)}] | ");
        sb.Append($"FinishedInBlock:[{FormatFixedList(state.unitsFinishedThisBlockIDs)}] | ");

        sb.Append("ValidUnits:[");
        int validUnitCount = 0;
        for (int i = 0; i < state.unitStates.Length; i++)
        {
            UnitState u = state.unitStates[i];
            if (!u.IsEmpty)
            {
                validUnitCount++;
                sb.Append($"{{ID:{u.battleID}, {(u.isDead ? "Dead" : "Alive")}, {u.faction}, {u.controller}, HP:{u.currentHP}, AP:{u.actionPoints}/{u.bonusActionPoints}, Move:{u.currentMovePoints}, Init:{u.initiative}, Pos:({u.gridX},{u.gridY}), Active:{u.isTurnActive}}} ");
            }
        }
        if (validUnitCount == 0) sb.Append("None");
        sb.Append("] | ");

        sb.Append($"DynamicGridsCount:{state.dynamicGridStates.Count()}");

        Debug.Log(sb.ToString());
    }

    private string FormatFixedList<T>(FixedList512Bytes<T> list) where T : unmanaged
    {
        if (list.Length == 0) return "";

        StringBuilder temp = new StringBuilder();
        for (int i = 0; i < list.Length; i++)
        {
            temp.Append(list[i].ToString());
            if (i < list.Length - 1) temp.Append(",");
        }
        return temp.ToString();
    }
}