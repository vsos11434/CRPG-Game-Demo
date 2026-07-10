using UnityEngine;

public static class ActionGatewayService
{
    public static void TrySelectActionByID(IActionContext context, ActionID targetID)
    {
        if (context.CurrentState == null || !context.CurrentState.CanAcceptActionIntent()) return;

        if (targetID == ActionID.Move)
        {
            context.SetSelectedAction(null);
            return;
        }

        Unit unit = context.SelectedUnit;
        if (unit == null)
        {
            Debug.LogError("<color=orange>[Debug网关探针]</color> 致命拦截：SelectedUnit 为 null！请检查在探索模式下，系统是否真正选中了某个角色（而不是因为脱战导致焦点丢失）。");
            return;
        }

        BaseAction action = unit.GetAction(targetID);

        if (action != null)
        {
            ActionPayload defaultPayload = new ActionPayload(unit);

            ProcessActionIntent(context, action, defaultPayload);
        }
        else
        {
            Debug.LogWarning($"[单位缺少能力] 该单位没有配置 ID 为 {targetID} 的技能。");
        }
    }

    public static void ProcessActionIntent(IActionContext context, BaseAction action, ActionPayload payload)
    {
        if (action == null)
        {
            action = context.SelectedAction;

            if (action == null)
            {
                Debug.LogError($"<color=red>[网关致命异常]</color> 拦截到孤儿操作意图！" +
               $"UI层未传递 Action，且状态机当前也没有 SelectedAction。 " +
               $"传入的 ItemUUID: {payload.ItemUUID}。操作已被强制丢弃！");
                return;
            }
            else
            {
                Debug.LogWarning($"<color=orange>[网关补齐通报]</color> 收到了来自 UI (或快捷键) 的意图，但未指定 Action。" +
                 $"已自动将包裹 (ItemUUID: {payload.ItemUUID}) 缝合到当前技能: " +
                 $"<color=yellow>{action.actionID}</color>。如果这不是预期行为，请检查 UI 的 Click 事件回调！");
            }
        }

        if (context.CurrentState == null || !context.CurrentState.CanAcceptActionIntent())
        {
            Debug.LogWarning("系统繁忙，拦截非法输入！");
            return;
        }

        if (action.actionID == ActionID.Move)
        {
            context.SetSelectedAction(null);
            return;
        }

        if (context.CurrentState is BaseUnitActionState baseState && baseState.IsWaitingForToggleOff(action, payload))
        {
            context.SetSelectedAction(null);
            return;
        }

        ref BattleState battleState = ref context.battleState;

        if (battleState.IsInCombat(context.SelectedUnit.battleID) && battleState.currentTurnUnitID != context.SelectedUnit.battleID)
        {
            Debug.LogWarning($"[网关拦截] {context.SelectedUnit.unitName} 在战斗中但未轮到其回合，无权行动！");
            context.SetSelectedAction(null);
            return;
        }

        Debug.Log($"Check: context={context}, action={action}, payload={payload}");

        if (battleState.IsInCombat(context.SelectedUnit.battleID) && !action.HasEnoughResources(ref battleState, payload))
        {
            Debug.LogWarning($"资源或状态不足，拒绝进入 {ActionPresentationRegistry.Instance.GetData(action.actionID).actionName} 的瞄准状态！");
            return;
        }

        if (!action.IsPayloadComplete(ref battleState, payload))
        {
            context.SetSelectedAction(null); context.TransitionToState(new WaitingForSelectionUnitActionState(context, action));

            EventManager.TriggerItemSelectionStarted(action, action.GeneratePossiblePayloads());
            return;
        }

        context.CurrentPayload = payload;
        context.SetSelectedAction(action);
    }
}