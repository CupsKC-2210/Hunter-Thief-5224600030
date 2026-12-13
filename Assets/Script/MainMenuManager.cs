using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    private const string MusicVolPref = "HT_MusicVolume";
    private const string SfxVolPref = "HT_SfxVolume";
    private const string MutePref = "HT_MuteAudio";
    private const string FullscreenPref = "HT_Fullscreen";

    [Header("Scene Settings")]
    [Tooltip("Nama scene level pertama saat New Game diklik")]
    public string firstLevelSceneName = "In_Game_lvl_1";

    [Header("Main Panels")]
    public GameObject mainMenuPanel;
    public GameObject settingsPanel;
    public GameObject quitPanel;

    [Header("Main Menu Buttons")]
    public Button newGameButton;
    public Button settingButton;
    public Button quitButton;

    [Header("Settings Buttons & Tabs")]
    public Button closeSettingsButton;
    public Button audioTabButton;
    public Button displayTabButton;
    public Button controlsTabButton;
    public Button resetSettingsButton;
    public Button saveSettingsButton;

    [Header("Settings Tabs")]
    public GameObject audioTabContent;
    public GameObject displayTabContent;
    public GameObject controlsTabContent;
    public RectTransform activeTabIndicator;
    public float audioTabX = -185f;
    public float displayTabX = -25f;
    public float controlsTabX = 135f;

    [Header("Audio Settings UI")]
    public Slider musicSlider;
    public Text musicPercentText;
    public Slider sfxSlider;
    public Text sfxPercentText;
    public Button muteToggleButton;
    public RectTransform muteSwitchKnob;
    public float muteKnobOffX = -17f;
    public float muteKnobOnX = 17f;

    [Header("Display Settings UI")]
    public Button fullscreenToggleButton;
    public RectTransform fullscreenSwitchKnob;
    public Text displayResolutionText;

    [Header("Quit Confirmation Buttons")]
    public Button cancelQuitButton;
    public Button confirmQuitButton;

    [Header("Feedback Text")]
    public Text settingsStatusText;

    private bool isMuted;
    private bool isFullscreen;
    private bool isInitialized;

    private void Awake()
    {
        SetupButtonListeners();
    }

    private void Start()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (quitPanel != null) quitPanel.SetActive(false);

        LoadSavedSettings();
        SelectAudioTab();
        isInitialized = true;
    }

    private void SetupButtonListeners()
    {
        BindButton(newGameButton, OnNewGameClicked);
        BindButton(settingButton, OnSettingsClicked);
        BindButton(quitButton, OnQuitClicked);

        BindButton(closeSettingsButton, CloseSettings);
        BindButton(audioTabButton, SelectAudioTab);
        BindButton(displayTabButton, SelectDisplayTab);
        BindButton(controlsTabButton, SelectControlsTab);
        BindButton(muteToggleButton, ToggleMuteAudio);
        BindButton(fullscreenToggleButton, ToggleFullscreen);
        BindButton(resetSettingsButton, ResetSettingsToDefault);
        BindButton(saveSettingsButton, SaveSettings);

        BindButton(cancelQuitButton, CloseQuitPanel);
        BindButton(confirmQuitButton, ConfirmQuitGame);
    }

    private static void BindButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        if (btn.onClick.GetPersistentEventCount() > 0)
        {
            // Event sudah dikonfigurasi langsung di Unity Inspector melalui OnClick()
            return;
        }
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettings();
            }
            else if (quitPanel != null && quitPanel.activeSelf)
            {
                CloseQuitPanel();
            }
        }
    }

    // --- MAIN MENU ACTIONS ---
    public void OnNewGameClicked()
    {
        AudioManager.Instance?.PlayUiClick();
        SceneManager.LoadScene(firstLevelSceneName);
    }

    public void OnSettingsClicked()
    {
        AudioManager.Instance?.PlayUiClick();
        if (settingsPanel != null)
        {
            isInitialized = false;
            LoadSavedSettings();
            SelectAudioTab();
            isInitialized = true;
            settingsPanel.SetActive(true);
        }
        if (quitPanel != null) quitPanel.SetActive(false);
    }

    public void CloseSettings()
    {
        AudioManager.Instance?.PlayUiClick();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (settingsStatusText != null) settingsStatusText.text = "";
    }

    public void OnQuitClicked()
    {
        AudioManager.Instance?.PlayUiClick();
        if (quitPanel != null)
            quitPanel.SetActive(true);
        else
            ConfirmQuitGame();

        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    public void CloseQuitPanel()
    {
        AudioManager.Instance?.PlayUiClick();
        if (quitPanel != null) quitPanel.SetActive(false);
    }

    public void ConfirmQuitGame()
    {
        AudioManager.Instance?.PlayUiClick();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // --- SETTINGS TABS ---
    public void SelectAudioTab()
    {
        if (isInitialized) AudioManager.Instance?.PlayUiClick();
        if (audioTabContent != null) audioTabContent.SetActive(true);
        if (displayTabContent != null) displayTabContent.SetActive(false);
        if (controlsTabContent != null) controlsTabContent.SetActive(false);
        MoveTabIndicator(audioTabX);
    }

    public void SelectDisplayTab()
    {
        if (isInitialized) AudioManager.Instance?.PlayUiClick();
        if (audioTabContent != null) audioTabContent.SetActive(false);
        if (displayTabContent != null) displayTabContent.SetActive(true);
        if (controlsTabContent != null) controlsTabContent.SetActive(false);
        MoveTabIndicator(displayTabX);

        if (displayResolutionText != null)
            displayResolutionText.text = $"{Screen.width} × {Screen.height}";
    }

    public void SelectControlsTab()
    {
        if (isInitialized) AudioManager.Instance?.PlayUiClick();
        if (audioTabContent != null) audioTabContent.SetActive(false);
        if (displayTabContent != null) displayTabContent.SetActive(false);
        if (controlsTabContent != null) controlsTabContent.SetActive(true);
        MoveTabIndicator(controlsTabX);
    }

    private void MoveTabIndicator(float targetX)
    {
        if (activeTabIndicator == null) return;
        Vector2 pos = activeTabIndicator.anchoredPosition;
        pos.x = targetX;
        activeTabIndicator.anchoredPosition = pos;
    }

    // --- AUDIO & DISPLAY CONTROLS ---
    public void OnMusicVolumeChanged(float val)
    {
        if (musicPercentText != null)
            musicPercentText.text = Mathf.RoundToInt(val * 100f) + "%";

        ApplyAudioState();
    }

    public void OnSfxVolumeChanged(float val)
    {
        if (sfxPercentText != null)
            sfxPercentText.text = Mathf.RoundToInt(val * 100f) + "%";

        ApplyAudioState();
    }

    public void ToggleMuteAudio()
    {
        isMuted = !isMuted;
        UpdateSwitchKnob(muteSwitchKnob, isMuted);
        ApplyAudioState();
        AudioManager.Instance?.PlayUiClick();
    }

    public void ToggleFullscreen()
    {
        AudioManager.Instance?.PlayUiClick();
        isFullscreen = !isFullscreen;
        Screen.fullScreen = isFullscreen;
        UpdateSwitchKnob(fullscreenSwitchKnob, isFullscreen);
    }

    public void ResetSettingsToDefault()
    {
        AudioManager.Instance?.PlayUiClick();
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(0.8f);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(0.6f);
        isMuted = false;
        isFullscreen = true;

        UpdateSwitchKnob(muteSwitchKnob, isMuted);
        UpdateSwitchKnob(fullscreenSwitchKnob, isFullscreen);
        OnMusicVolumeChanged(0.8f);
        OnSfxVolumeChanged(0.6f);

        if (settingsStatusText != null)
            settingsStatusText.text = "Pengaturan direset ke default.";
    }

    public void SaveSettings()
    {
        AudioManager.Instance?.PlayUiClick();
        float music = musicSlider != null ? musicSlider.value : 0.8f;
        float sfx = sfxSlider != null ? sfxSlider.value : 0.6f;

        PlayerPrefs.SetFloat(MusicVolPref, music);
        PlayerPrefs.SetFloat(SfxVolPref, sfx);
        PlayerPrefs.SetInt(MutePref, isMuted ? 1 : 0);
        PlayerPrefs.SetInt(FullscreenPref, isFullscreen ? 1 : 0);
        PlayerPrefs.Save();

        ApplyAudioState();
        Screen.fullScreen = isFullscreen;

        if (settingsStatusText != null)
            settingsStatusText.text = "Pengaturan tersimpan!";
    }

    private void LoadSavedSettings()
    {
        float music = PlayerPrefs.GetFloat(MusicVolPref, 0.8f);
        float sfx = PlayerPrefs.GetFloat(SfxVolPref, 0.6f);
        isMuted = PlayerPrefs.GetInt(MutePref, 0) == 1;
        isFullscreen = PlayerPrefs.GetInt(FullscreenPref, Screen.fullScreen ? 1 : 0) == 1;

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(music);
            if (musicSlider.onValueChanged.GetPersistentEventCount() == 0)
            {
                musicSlider.onValueChanged.RemoveAllListeners();
                musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            }
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(sfx);
            if (sfxSlider.onValueChanged.GetPersistentEventCount() == 0)
            {
                sfxSlider.onValueChanged.RemoveAllListeners();
                sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
            }
        }

        if (musicPercentText != null)
            musicPercentText.text = Mathf.RoundToInt(music * 100f) + "%";
        if (sfxPercentText != null)
            sfxPercentText.text = Mathf.RoundToInt(sfx * 100f) + "%";

        UpdateSwitchKnob(muteSwitchKnob, isMuted);
        UpdateSwitchKnob(fullscreenSwitchKnob, isFullscreen);
        ApplyAudioState();
    }

    private void ApplyAudioState()
    {
        float music = musicSlider != null ? musicSlider.value : 0.8f;
        float sfx = sfxSlider != null ? sfxSlider.value : 0.6f;
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetMuted(isMuted);
            AudioManager.Instance.SetMusicVolume(music);
            AudioManager.Instance.SetSfxVolume(sfx);
        }
        else
        {
            AudioListener.pause = isMuted;
            AudioListener.volume = isMuted ? 0f : Mathf.Max(music, sfx);
        }
    }

    private void UpdateSwitchKnob(RectTransform knob, bool stateOn)
    {
        if (knob == null) return;
        Vector2 pos = knob.anchoredPosition;
        pos.x = stateOn ? muteKnobOnX : muteKnobOffX;
        knob.anchoredPosition = pos;
    }
}
