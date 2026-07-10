using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static Constants.EquipmentConfig;

public class MainHandAttackAction : BaseAction
{
    protected override void Awake()
    {
        base.Awake();
        actionID = ActionID.MainHandAttack;
    }

    public override bool HasOptionalItemPayload
    {
        get
        {
            if (unit == null) return false;

            ref UnitState unitState = ref unit.GetStateRef();
            if (unitState.IsEmpty) return false;

            int weaponUUID = unitState.equipmentUUIDs[MainHand];

            return CombatItemProcessor.IsRangedWeapon(weaponUUID, in RuntimeItemManager.ItemDB);
        }
    }

    public override List<ActionPayload> GeneratePossiblePayloads()
    {
        List<ActionPayload> payloads = new List<ActionPayload>();

        payloads.Add(new ActionPayload(unit));

        if (!HasOptionalItemPayload)
        {
            Debug.Log($"<color=yellow>[弹药扫描]</color> {unit.unitName} 没拿远程武器，跳过扫描。");
            return payloads;
        }

        ref UnitState unitState = ref unit.GetStateRef();
        if (unitState.IsEmpty) return payloads;

        Debug.Log($"<color=cyan>[弹药扫描]</color> 开始扫描 {unit.unitName} 的背包，总容量: {unitState.backpackSlots.Length}");

        int validItemsCount = 0;
        int arrowFoundCount = 0;

        for (int i = 0; i < unitState.backpackSlots.Length; i++)
        {
            InventorySlotState slot = unitState.backpackSlots[i];

            if (!slot.IsEmpty)
            {
                validItemsCount++;
                int currentUUID = slot.itemUUID;

                ItemInstance itemInst = RuntimeItemManager.GetItem(currentUUID);
                string itemName = itemInst != null ? itemInst.ItemName : "未知物品";

                Debug.Log($"<color=white>[背包探针]</color> 槽位 {i} 发现物品: {itemName} (UUID: {currentUUID})");

                if (RuntimeItemManager.TryGetArrow(in RuntimeItemManager.ItemDB, currentUUID, out ArrowComponent arrowComp))
                {
                    Debug.Log($"<color=green>  -> 成功捕获弹药！类型: {arrowComp.ArrowType}</color>");
                    payloads.Add(new ActionPayload(unit.battleID, new Unity.Mathematics.int2(-1, -1), new Unity.Mathematics.int2(unitState.gridX, unitState.gridY), currentUUID));
                    arrowFoundCount++;
                }
                else
                {
                    Debug.Log($"<color=orange>  -> 鉴定失败: 该物品在底层沙盘中没有 ArrowComponent 记录。</color>");

                    if (itemInst != null && itemInst.data != null && itemInst.data.GetLogic<ArrowLogic>() != null)
                    {
                        Debug.LogError($"<color=red>【致命异常】{itemName} 明明配了 ArrowLogic，但沙盘里却没有 ArrowComponent！\n是不是 ArrowEffectRegistry 找不到对应的函数指针，导致 ItemInstance 初始化时烘焙失败了？请检查控制台更早的日志！</color>");
                    }
                }
            }
        }

        Debug.Log($"<color=cyan>[扫描总结]</color> 共检查 {validItemsCount} 个非空物品，提取到 {arrowFoundCount} 种可用弹药。");
        return payloads;
    }

    public override ActionResourceType GetActionResourceType()
    {
        return ActionResourceType.Action;
    }

    public override List<Node2D> GetValidActionNodesAtPosition(ref BattleState battleState, Node2D unitNode, ActionPayload payload)
    {
        List<Node2D> validNodes = new List<Node2D>();

        int battleID = payload.SourceUnitID;
        ref readonly UnitState unitState = ref battleState.GetUnitStateReadOnly(battleID);

        if (unitState.equipmentUUIDs.Length <= MainHand) return validNodes;

        int weaponUUID = unitState.equipmentUUIDs[MainHand];

        int maxRange = 1;
        int minRange = 1;
        bool isMelee = true;
        if (RuntimeItemManager.TryGetEquip(in RuntimeItemManager.ItemDB, weaponUUID, out EquipComponent weapon))
        {
            minRange = weapon.AttackMinRange;
            maxRange = weapon.AttackMaxRange;
            isMelee = weapon.IsMelee;
        }

        RangePattern pattern = isMelee ? RangePattern.Cross : RangePattern.Diamond;
        bool shouldCrossFloor = !isMelee;

        int2 currentMovePos = new int2(unitNode.gridX, unitNode.gridY);

        Node2DStaticState startState = GridPositionProcessor.GetStaticState(in GridPositionProcessor.CachedSharedData, currentMovePos.x, currentMovePos.y);

        NativeList<int2> validNodesNative = new NativeList<int2>(Allocator.Temp);

        try
        {
            PathfindingUtility.GetNodesInCombatRange(
    in GridPositionProcessor.CachedSharedData,
    startState,
    maxRange,
    ref validNodesNative,
    minRange,
    shouldCrossFloor,
    true,
    pattern);

            for (int j = 0; j < validNodesNative.Length; j++)
            {
                int2 targetPos = validNodesNative[j];
                Node2DDynamicState dynState = battleState.GetDynamicState(targetPos.x, targetPos.y);

                if (battleState.IsValidBattleID(dynState.occupyingUnitID))
                {
                    ref readonly UnitState targetUnit = ref battleState.GetUnitStateReadOnly(dynState.occupyingUnitID);

                    if (!UnitFactionUtility.AreAllies(in targetUnit, in unitState))
                    {
                        validNodes.Add(GridPositionProcessor.GetLogicalNode(targetPos.x, targetPos.y));
                    }
                }
            }

            return validNodes;
        }
        finally
        {
            if (validNodesNative.IsCreated)
                validNodesNative.Dispose();
        }
    }

    public override void TakeAction(ref BattleState battleState, ActionPayload payload, Action onActionComplete)
    {
        FixedList32Bytes<float> chances = new FixedList32Bytes<float>();
        GlobalData globalData = new GlobalData(
            in GridPositionProcessor.CachedSharedData,
            in RuntimeItemManager.ItemDB,
            in SurfaceRegistry.SurfaceLookup,
            in UnitFactRegistry.GlobalFactDataMap,
            in SpellRegistry.BakedSpellData
        );

        payload.ActionID = ActionID.MainHandAttack;

        UnitActionPipeline.ProcessAction(ref battleState, in payload, in globalData, ref chances);

        onActionComplete?.Invoke();
        return;
    }

    public override int GetActionPointCost()
    {
        return 1;
    }

    public override bool HasEnoughResources(ref BattleState battleState, ActionPayload payload)
    {
        if (!battleState.IsValidBattleID(payload.SourceUnitID)) { return false; }

        ref UnitState sourceState = ref battleState.GetUnitState(payload.SourceUnitID);
        if (sourceState.IsEmpty) return false;

        return sourceState.actionPoints >= GetActionPointCost();
    }

    public override string GetVisualStateKey()
    {
        if (unit == null) return "Default";

        ref UnitState unitState = ref unit.GetStateRef();
        if (unitState.IsEmpty) return "Default";

        int weaponUUID = unitState.equipmentUUIDs[MainHand];
        if (!RuntimeItemManager.TryGetEquip(in RuntimeItemManager.ItemDB, weaponUUID, out EquipComponent weapon))
        {
            return "Default";
        }

        if (((weapon.SupportedAttackSources & DamageSourceFlags.Melee) != 0) &&
            weapon.WeaponType == WeaponType.Sword)
        {
            return "Sword";
        }
        else if ((weapon.SupportedAttackSources & DamageSourceFlags.RangedWeapon) != 0)
        {
            return "Ranged";
        }
        else if (((weapon.SupportedAttackSources & DamageSourceFlags.Melee) != 0) &&
            weapon.WeaponType == WeaponType.Spear)
        {
            return "Spear";
        }

        return "Default";
    }
}