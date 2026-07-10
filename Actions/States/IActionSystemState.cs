public interface IActionSystemState
{
    bool ShowHoverGrid { get; }

    void Enter();

    void Exit();

    void HandleUpdate();

    void HandleConfirm(EventManager.InputIntentEventArgs args); void HandleCancel(EventManager.InputIntentEventArgs args);

    void HandleActionIntent(BaseAction action, ActionPayload payload);

    bool CanAcceptActionIntent();
}