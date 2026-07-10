public interface IActionContext
{
    ref BattleState battleState { get; }

    BaseAction SelectedAction { get; }
    Unit SelectedUnit { get; }
    ActionPayload CurrentPayload { get; set; }

    IActionSystemState CurrentState { get; }

    ActionHistorySystem History { get; }

    Node2D GetHoveredNode();

    void TransitionToState(IActionSystemState newState);

    void SetSelectedAction(BaseAction action);
}