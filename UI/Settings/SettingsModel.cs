using UnityEngine;
using UnityEngine.Audio;

public class SettingsModel
{
    private AudioMixer _audioMixer;

    public SettingsModel(AudioMixer mixer)
    {
        _audioMixer = mixer;
    }

    public void SetVolume(string paramName, float value)
    {
        float db = Mathf.Log10(Mathf.Clamp(value, 0.0001f, 1f)) * 20f;
        _audioMixer.SetFloat(paramName, db);

        PlayerPrefs.SetFloat(paramName, value);
    }

    public float GetVolume(string paramName)
    {
        return PlayerPrefs.GetFloat(paramName, 1f);
    }
}