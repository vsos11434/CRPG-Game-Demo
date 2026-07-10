using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BGMState
{
    MainMenu,
    Exploration,
    Combat
}

[System.Serializable]
public class BGMPool
{
    public BGMState state;
    public AudioClip[] clips;
}

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("BGM 配置")]
    public AudioSource bgmSource;

    public float fadeDuration = 0.5f; public float maxVolume = 1.0f;

    [Header("音乐池")]
    public List<BGMPool> bgmPools = new List<BGMPool>();

    private BGMState currentBGMState;
    private Coroutine fadeCoroutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        CombatEvent.OnCombatStarted += HandleCombatStarted;
        CombatEvent.OnCombatEnded += HandleCombatEnded;

        AudioEvent.OnBGMPlayRequested += PlayRandomBGM;
        AudioEvent.OnBGMFadeOutRequested += HandleBGMFadeOut;
    }

    private void OnDisable()
    {
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
        CombatEvent.OnCombatEnded -= HandleCombatEnded;

        AudioEvent.OnBGMPlayRequested -= PlayRandomBGM;
        AudioEvent.OnBGMFadeOutRequested -= HandleBGMFadeOut;
    }

    private IEnumerator FadeOutOnly()
    {
        if (bgmSource.isPlaying)
        {
            float startVolume = bgmSource.volume;
            while (bgmSource.volume > 0)
            {
                bgmSource.volume -= startVolume * Time.deltaTime / fadeDuration;
                yield return null;
            }
            bgmSource.Stop();
            currentBGMState = default;
        }
    }

    private void HandleBGMFadeOut()
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeOutOnly());
    }

    private void HandleCombatStarted()
    {
        PlayRandomBGM(BGMState.Combat);
    }

    private void HandleCombatEnded()
    {
        PlayRandomBGM(BGMState.Exploration);
    }

    public void PlayMainMenuMusic()
    {
        PlayRandomBGM(BGMState.MainMenu);
    }

    private void PlayRandomBGM(BGMState targetState)
    {
        if (targetState == currentBGMState && bgmSource.isPlaying) return;
        BGMPool pool = bgmPools.Find(p => p.state == targetState);
        if (pool == null || pool.clips.Length == 0)
        {
            Debug.LogWarning($"[AudioManager] 没有找到对应 {targetState} 的音乐池或池子为空！");
            return;
        }

        AudioClip randomClip = pool.clips[Dice.Roll(1, pool.clips.Length) - 1];
        currentBGMState = targetState;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }
        fadeCoroutine = StartCoroutine(CrossfadeBGM(randomClip));
    }

    private IEnumerator CrossfadeBGM(AudioClip nextClip)
    {
        if (bgmSource.isPlaying)
        {
            float startVolume = bgmSource.volume;
            while (bgmSource.volume > 0)
            {
                bgmSource.volume -= startVolume * Time.deltaTime / fadeDuration;
                yield return null;
            }
            bgmSource.Stop();
        }

        bgmSource.clip = nextClip;
        bgmSource.volume = 0f;
        bgmSource.Play();

        while (bgmSource.volume < maxVolume)
        {
            bgmSource.volume += maxVolume * Time.deltaTime / fadeDuration;
            yield return null;
        }

        bgmSource.volume = maxVolume;
    }
}