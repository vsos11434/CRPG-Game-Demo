using TMPro;
using UIGuild;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

[UIRoute(UIContext.Global, autoOpen: false)]
public class UISettingsPanel : MonoBehaviour, IUIContract
{
    [Header("UI 引用")]
    public TMP_Dropdown languageDropdown;

    public Slider masterSlider;
    public Slider bgmSlider;
    public Slider sfxSlider;
    public Slider voiceSlider;
    public Button closeButton;

    [Header("数据依赖")]
    public AudioMixer mainMixer;

    private SettingsModel _model;

    public UILayer UILayer { get; set; } = UILayer.SystemMenu; public bool IsEscapable => true; public Transform Transform => transform;
    public GameObject GameObject => gameObject;

    private void Awake()
    {
        _model = new SettingsModel(mainMixer);

        languageDropdown.onValueChanged.AddListener(OnLanguageChanged);

        masterSlider.onValueChanged.AddListener(val => _model.SetVolume("MasterVolume", val));
        bgmSlider.onValueChanged.AddListener(val => _model.SetVolume("BGMVolume", val));
        sfxSlider.onValueChanged.AddListener(val => _model.SetVolume("SFXVolume", val));
        voiceSlider.onValueChanged.AddListener(val => _model.SetVolume("VoiceVolume", val));

        closeButton.onClick.AddListener(() => UIManager.Instance.Hide<UISettingsPanel>());
    }

    public void Open()
    {
        gameObject.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        PlayerPrefs.Save(); gameObject.SetActive(false);
    }

    public void Refresh()
    {
        languageDropdown.value = (int)LocalizationManager.Instance.CurrentLanguage;

        masterSlider.SetValueWithoutNotify(_model.GetVolume("MasterVolume"));
        bgmSlider.SetValueWithoutNotify(_model.GetVolume("BGMVolume"));
        sfxSlider.SetValueWithoutNotify(_model.GetVolume("SFXVolume"));
        voiceSlider.SetValueWithoutNotify(_model.GetVolume("VoiceVolume"));
    }

    public bool TryInterceptCancel()
    {
        return false;
    }

    private void OnLanguageChanged(int index)
    {
        LocalizationManager.Instance.ChangeLanguage((SupportedLanguage)index);
    }
}