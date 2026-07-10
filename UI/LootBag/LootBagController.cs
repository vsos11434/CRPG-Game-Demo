using UnityEngine;

public class LootBagController : MonoBehaviour
{
    public LootBagState BoundState { get; private set; }

    private bool isOpen = false;

    public void BindData(LootBagState state)
    {
        BoundState = state;
    }

    private void OnEnable()
    {
        ExplorationEvent.OnInteract_MidPriority += HandleInteractIntended;

        ExplorationEvent.OnExplorationNodeReached += HandleExplorationNodeReached;

        EventManager.OnAllUICloseRequested += HandleAllUIClose;
        ExplorationEvent.OnExplorationLeaderChanged += HandleAllUIClose;
    }

    private void OnDisable()
    {
        ExplorationEvent.OnInteract_MidPriority -= HandleInteractIntended;
        ExplorationEvent.OnExplorationNodeReached -= HandleExplorationNodeReached;
        EventManager.OnAllUICloseRequested -= HandleAllUIClose;
        ExplorationEvent.OnExplorationLeaderChanged -= HandleAllUIClose;
    }

    private void HandleInteractIntended(EventManager.InputIntentEventArgs args)
    {
        Debug.Log($"<color=cyan>[LootBag Controller 侦听]</color> 收到交互按键！当前袋子绑定的数据是否为空？ {BoundState == null}");

        if (BoundState == null)
        {
            Debug.LogError("[LootBag] 致命错误：BoundState 为空！ViewSystem 实例化我的时候，忘记调用 BindData 了！");
            return;
        }

        if (TurnManager.Instance.currentState != GameState.Exploration)
        {
            Debug.LogWarning($"[LootBag] 拦截：当前游戏状态不是 Exploration，而是 {TurnManager.Instance.currentState}");
            return;
        }

        int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
        if (leaderID == -1)
        {
            Debug.LogWarning("[LootBag] 拦截：找不到当前领队的 GlobalID！");
            return;
        }

        Unit leaderUnit = UnitRegistry.GetAvatar(leaderID);
        if (leaderUnit == null)
        {
            Debug.LogWarning($"[LootBag] 拦截：拿到了领队 ID {leaderID}，但在 Registry 里找不到对应的 Unit！");
            return;
        }

        int leaderX = leaderUnit.GetStateRef().gridX;
        int leaderY = leaderUnit.GetStateRef().gridY;
        int leaderFlatIndex = GridPositionProcessor.GetFlatIndex(leaderX, leaderY);

        int bagX = BoundState.GridPosition % GridPositionProcessor.GridSizeX;
        int bagY = BoundState.GridPosition / GridPositionProcessor.GridSizeX;

        Debug.Log($"<color=yellow>[LootBag 坐标比对]</color> 领队逻辑坐标:({leaderX}, {leaderY}) Index:{leaderFlatIndex} | 袋子逻辑坐标:({bagX}, {bagY}) Index:{BoundState.GridPosition}");

        if (leaderFlatIndex == BoundState.GridPosition)
        {
            Debug.Log("<color=green>[LootBag 验证通过]</color> 坐标完美吻合！准备发射 TriggerLootBagOpenRequested！");
            args.Handled = true;
            isOpen = true;
            ExplorationEvent.TriggerLootBagOpenRequested(BoundState);
        }
        else
        {
            Debug.LogWarning($"<color=red>[LootBag 坐标脱节]</color> 队长和袋子不在同一个格子上，交互被拒绝！");
        }
    }

    private void HandleExplorationNodeReached(int unitGlobalID, Node2D node)
    {
        if (!isOpen) return;

        if (unitGlobalID != GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID) return;

        int currentFlatIndex = GridPositionProcessor.GetFlatIndex(node.gridX, node.gridY);

        if (currentFlatIndex != BoundState.GridPosition)
        {
            isOpen = false;

            EventManager.TriggerAllUICloseRequested();
        }
    }

    private void HandleAllUIClose()
    {
        isOpen = false;
    }

    private void HandleAllUIClose(int oldLeaderID, int newLeaderID)
    {
        isOpen = false;
    }

    public void PlayDepleteAnimationAndDestroy()
    {
        Destroy(gameObject);
    }
}