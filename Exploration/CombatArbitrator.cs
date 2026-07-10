using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public class CombatArbitrator : MonoBehaviour
{
    private void OnEnable()
    {
        ExplorationEvent.OnHostileIntentCreated += HandleHostileIntent;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnHostileIntentCreated -= HandleHostileIntent;
    }

    private void HandleHostileIntent(HostileIntentContext context)
    {
        int unitA = -1;
        int unitB = -1;

        if (context.IntentType == HostileIntentType.Spotted)
        {
            unitA = context.HostileIntent.VisionPayload.SourceBattleID;
            unitB = context.HostileIntent.VisionPayload.SpotterBattleID;
        }
        else if (context.IntentType == HostileIntentType.ActionProvoked)
        {
            unitA = context.HostileIntent.ActionPayload.SourceUnitID;

            unitB = TurnManager.Instance.RealBattleState.GetDynamicState(context.HostileIntent.ActionPayload.TargetGridPos.x, context.HostileIntent.ActionPayload.TargetGridPos.y).occupyingUnitID;
        }

        if (TurnManager.Instance.RealBattleState.IsInCombat(unitA) &&
    (unitB == -1 || TurnManager.Instance.RealBattleState.IsInCombat(unitB)))
        {
            return;
        }

        StartCoroutine(TriggerCombat(unitA, unitB, context));
    }

    private IEnumerator TriggerCombat(int unitA, int unitB, HostileIntentContext context)
    {
        Debug.Log($"<color=red>[进战仲裁]</color> 发生敌对行为！开始计算视线并集拉人...");

        List<Unit> unionList = GetUnionOfSightParticipants(unitA, unitB);

        bool isFirstBlood = TurnManager.Instance.currentState == GameState.Exploration;

        if (isFirstBlood)
        {
            TurnManager.Instance.currentState = GameState.Combat;
        }

        foreach (var unit in unionList)
        {
            TurnManager.Instance.AddUnitToOngoingCombat(unit);
        }

        if (isFirstBlood)
        {
            TurnManager.Instance.StartGlobalCombatEngine();
        }

        yield return null;
        yield return new WaitForSeconds(0.75f);

        switch (context.IntentType)
        {
            case HostileIntentType.Spotted:
                HandleSpotted(context.HostileIntent.VisionPayload);
                break;

            case HostileIntentType.ActionProvoked:
                HandleActionProvoked(context.HostileIntent.ActionPayload);
                break;
        }
    }

    private List<Unit> GetUnionOfSightParticipants(int idA, int idB)
    {
        List<Unit> caughtUnits = new List<Unit>();
        ref BattleState battleState = ref TurnManager.Instance.RealBattleState;
        ref readonly SharedGridData gridData = ref GridPositionProcessor.CachedSharedData;
        Unit avatarA = TurnManager.Instance.GetAvatarByBattleID(idA);
        Unit avatarB = TurnManager.Instance.GetAvatarByBattleID(idB);

        Queue<Unit> infectionQueue = new Queue<Unit>();
        HashSet<Unit> processedSet = new HashSet<Unit>();

        if (avatarA != null && !battleState.IsInCombat(idA))
        {
            infectionQueue.Enqueue(avatarA);
            processedSet.Add(avatarA);
            caughtUnits.Add(avatarA);
        }
        if (avatarB != null && !battleState.IsInCombat(idB))
        {
            infectionQueue.Enqueue(avatarB);
            processedSet.Add(avatarB);
            caughtUnits.Add(avatarB);
        }

        while (infectionQueue.Count > 0)
        {
            Unit currentCenter = infectionQueue.Dequeue();
            ref UnitState centerState = ref battleState.GetUnitState(currentCenter.battleID);
            Node2DStaticState centerNode = GridPositionProcessor.GetStaticState(in gridData, centerState.gridX, centerState.gridY);

            foreach (Unit unit in TurnManager.Instance.allUnitsInBattle)
            {
                if (unit.GetStateRef().isDead || unit.GetStateRef().isDead || battleState.IsInCombat(unit.battleID) || processedSet.Contains(unit))
                    continue;

                ref UnitState unitState = ref battleState.GetUnitState(unit.battleID);
                Node2DStaticState nodeU = GridPositionProcessor.GetStaticState(in gridData, unitState.gridX, unitState.gridY);

                if (PathfindingUtility.CheckLineOfSight(in gridData, nodeU, centerNode))
                {
                    Debug.Log($"<color=yellow>[进战链式反应]</color> {unit.unitName} 因为看到了事发者 {currentCenter.unitName}，被卷入战斗！");

                    infectionQueue.Enqueue(unit);
                    processedSet.Add(unit);
                    caughtUnits.Add(unit);
                }
            }
        }

        return caughtUnits;
    }

    private IEnumerator TriggerCombat(HostileIntentContext context)
    {
        Debug.Log($"<color=red>[进战仲裁]</color> 探索中断！发生敌对行为！");

        ExplorationEvent.TriggerExplorationHalted();

        InitiateGlobalCombat();

        yield return null;
        yield return new WaitForSeconds(0.75f);

        switch (context.IntentType)
        {
            case HostileIntentType.Spotted:
                HandleSpotted(context.HostileIntent.VisionPayload);
                break;

            case HostileIntentType.ActionProvoked:
                HandleActionProvoked(context.HostileIntent.ActionPayload);
                break;

            default:
                break;
        }
    }

    private void HandleSpotted(VisionPayload visionPayload)
    {
        Unit unit = UnitRegistry.GetAvatarByBattleID(visionPayload.SourceBattleID);
        Unit spotter = UnitRegistry.GetAvatarByBattleID(visionPayload.SpotterBattleID);

        if (unit == null || spotter == null)
        {
            Debug.LogError($"<color=yellow>[进战管线]</color> 仲裁员分析：视线事件的当事人居然有一方不存在？！这不应该发生！");
            return;
        }

        Debug.Log($"<color=yellow>[进战管线]</color> 仲裁员分析：" +
            $"{unit.unitName} " +
            $"被敌人 {spotter.unitName} 发现了！");
    }

    private void HandleActionProvoked(ActionPayload actionPayload)
    {
        Debug.Log($"<color=yellow>[进战管线]</color> 仲裁员分析：" +
            $"{UnitRegistry.GetAvatarByBattleID(actionPayload.SourceUnitID)?.unitName} " +
            $"发动了攻击！");

        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
            );

        FixedList32Bytes<float> chances = new FixedList32Bytes<float>();

        UnitActionPipeline.ProcessAction(ref TurnManager.Instance.RealBattleState, in actionPayload, in globalData, ref chances);

        Debug.Log($"<color=yellow>[进战管线]</color> 仲裁员分析：" +
            $"{UnitRegistry.GetAvatarByBattleID(actionPayload.SourceUnitID)?.unitName} " +
            $"攻击完毕！");
    }

    private void InitiateGlobalCombat()
    {
        TurnManager.Instance.StartGlobalCombatEngine();

        Debug.Log("<color=yellow>[进战管线]</color> 仲裁完毕！系统已切入战斗模式，等待 TurnManager 掷先攻...");
    }
}