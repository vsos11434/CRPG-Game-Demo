using DG.Tweening;
using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TransitionManager : MonoBehaviour
{
    [Header("UI 引用")]
    public CanvasGroup transitionCanvasGroup;

    public TextMeshProUGUI progressText;

    [Header("动画设置")]
    public float fadeDuration = 1.0f; public float fakeLoadingSpeed = 1.5f;

    private float targetManualProgress = 0f;
    private float currentManualProgress = 0f;
    private bool isManualMode = false;
    public bool IsVisualProgressFinished => currentManualProgress >= 0.99f;

    public void StartTransition(string sceneName, Action onBlackScreen = null)
    {
        AudioEvent.TriggerBGMFadeOutRequested();
        DontDestroyOnLoad(gameObject);

        progressText.alpha = 0f;
        transitionCanvasGroup.alpha = 0f;

        StartCoroutine(LoadSceneCoroutine(sceneName, onBlackScreen));
    }

    private IEnumerator LoadSceneCoroutine(string sceneName, Action onBlackScreen)
    {
        yield return transitionCanvasGroup.DOFade(1f, fadeDuration).WaitForCompletion();

        progressText.text = "0%";
        yield return progressText.DOFade(1f, 0.3f).WaitForCompletion();

        if (onBlackScreen != null)
        {
            yield return null; onBlackScreen.Invoke(); yield return null;
        }

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        asyncLoad.allowSceneActivation = false;

        float displayProgress = 0f;
        float targetProgress = 0f;

        while (displayProgress < 1.0f)
        {
            targetProgress = Mathf.Clamp01(asyncLoad.progress / 0.9f);

            float safeDeltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.033f);

            displayProgress = Mathf.MoveTowards(displayProgress, targetProgress, safeDeltaTime * fakeLoadingSpeed);

            progressText.text = (displayProgress * 100).ToString("F0") + "%";
            yield return null;
        }

        progressText.text = "100%";

        asyncLoad.allowSceneActivation = true;

        yield return new WaitUntil(() => asyncLoad.isDone);

        progressText.DOFade(0f, fadeDuration);

        transitionCanvasGroup.DOFade(0f, fadeDuration)
            .SetEase(Ease.InOutSine)
            .OnComplete(() =>
            {
                Destroy(gameObject);
            });
    }

    public async Task FadeToBlackAsync()
    {
        AudioEvent.TriggerBGMFadeOutRequested();
        DontDestroyOnLoad(gameObject);
        isManualMode = true;
        targetManualProgress = 0f;
        currentManualProgress = 0f;

        progressText.alpha = 0f;
        transitionCanvasGroup.alpha = 0f;

        await transitionCanvasGroup.DOFade(1f, fadeDuration).AsyncWaitForCompletion();

        progressText.text = "0%";
        await progressText.DOFade(1f, 0.3f).AsyncWaitForCompletion();

        StartCoroutine(ManualProgressLoop());
    }

    public void UpdateProgress(float targetProgress)
    {
        targetManualProgress = Mathf.Clamp01(targetProgress);
    }

    private IEnumerator ManualProgressLoop()
    {
        while (isManualMode)
        {
            float safeDeltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            currentManualProgress = Mathf.MoveTowards(currentManualProgress, targetManualProgress, safeDeltaTime * fakeLoadingSpeed);
            progressText.text = (currentManualProgress * 100).ToString("F0") + "%";

            if (currentManualProgress >= 1f) break;
            yield return null;
        }
    }

    public async Task RevealSceneAsync()
    {
        isManualMode = false;
        progressText.text = "100%";

        await Task.Delay(200); await progressText.DOFade(0f, 0.3f).AsyncWaitForCompletion();

        await Task.Delay(300);

        await transitionCanvasGroup.DOFade(0f, fadeDuration).SetEase(Ease.InOutSine).AsyncWaitForCompletion();
        Destroy(gameObject);
    }
}