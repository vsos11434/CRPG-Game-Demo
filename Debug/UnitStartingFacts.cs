using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Unit))]
public class UnitStartingFacts : MonoBehaviour
{
    [System.Serializable]
    public struct StartingFact
    {
        [Tooltip("要添加的状态蓝图 (ScriptableObject)")]
        public UnitFactDefinition factDefinition;

        [Tooltip("填入大于 0 的数字来覆盖默认持续时间，填 -1 则使用蓝图默认时间")]
        public int customDuration;
    }

    [Header("初始状态列表")]
    public List<StartingFact> startingFacts = new List<StartingFact>();

    private Unit unit;

    private void Awake()
    {
        unit = GetComponent<Unit>();

        for (int i = 0; i < startingFacts.Count; i++)
        {
            if (startingFacts[i].customDuration == 0)
            {
                var fact = startingFacts[i];
                fact.customDuration = -1;
                startingFacts[i] = fact;
            }
        }
    }

    private IEnumerator Start()
    {
        while (TurnManager.Instance == null ||
unit.battleID == -1)
        {
            yield return null;
        }

        ApplyStartingFacts();
    }

    public void ApplyStartingFacts()
    {
        if (startingFacts == null || startingFacts.Count == 0) return;

        foreach (var fact in startingFacts)
        {
            if (fact.factDefinition != null)
            {
                int unitFactID = fact.factDefinition.unitFactID;
                UnitFactProcessor.AddCondition(ref TurnManager.Instance.RealBattleState, unit.GetStateRef().battleID, unitFactID, fact.customDuration);
                Debug.Log($"【系统】已为 {unit.unitName} 附加初始状态: {fact.factDefinition.unitFactNameKey}");
            }
        }
    }
}