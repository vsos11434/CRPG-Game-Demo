using System;

public static class AudioEvent
{
    public static event Action<BGMState> OnBGMPlayRequested;

    public static void TriggerBGMPlayRequested(BGMState state) => OnBGMPlayRequested?.Invoke(state);

    public static event Action OnBGMFadeOutRequested;

    public static void TriggerBGMFadeOutRequested() => OnBGMFadeOutRequested?.Invoke();
}