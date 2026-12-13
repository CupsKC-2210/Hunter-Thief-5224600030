using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string MusicVolPref = "HT_MusicVolume";
    private const string SfxVolPref = "HT_SfxVolume";
    private const string MutePref = "HT_MuteAudio";

    [Header("Audio Sources")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    [Header("Background Music")]
    public AudioClip bgmMainMenu;
    public AudioClip bgmInGame;
    [Tooltip("Fallback BGM opsional jika bgmMainMenu / bgmInGame kosong")]
    public AudioClip bgmDungeon;

    [Header("Gameplay SFX")]
    public AudioClip sfxStep;
    public AudioClip sfxDash;
    public AudioClip sfxStealthKill;
    public AudioClip sfxEnemyAlert;
    public AudioClip sfxEnemyShoot;
    public AudioClip sfxBulletImpact;
    public AudioClip sfxPlayerHit;
    public AudioClip sfxDiamondPickup;

    [Header("State & UI SFX")]
    public AudioClip sfxWin;
    public AudioClip sfxLose;
    public AudioClip sfxUiClick;

    [Header("Mix Settings")]
    [Range(0f, 1f)]
    public float bgmVolumeMultiplier = 0.65f;
    public float bgmCrossfadeDuration = 0.5f;

    private float musicVolume = 0.8f;
    private float sfxVolume = 0.6f;
    private bool isMuted;
    private Coroutine crossfadeCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureAudioSources();
        ApplySavedSettings();
        PlayMusicForScene(SceneManager.GetActiveScene().name, immediate: true);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != this)
            return;

        ApplySavedSettings();
        PlayMusicForScene(scene.name, immediate: false);
    }

    private void EnsureAudioSources()
    {
        if (bgmSource == null)
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }
    }

    public void ApplySavedSettings()
    {
        musicVolume = PlayerPrefs.GetFloat(MusicVolPref, 0.8f);
        sfxVolume = PlayerPrefs.GetFloat(SfxVolPref, 0.6f);
        isMuted = PlayerPrefs.GetInt(MutePref, 0) == 1;
        UpdateSourceVolumes();
    }

    public void SetMusicVolume(float volume)
    {
        musicVolume = Mathf.Clamp01(volume);
        UpdateSourceVolumes();
    }

    public void SetSfxVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        UpdateSourceVolumes();
    }

    public void SetMuted(bool muted)
    {
        isMuted = muted;
        UpdateSourceVolumes();
    }

    private float TargetBgmVolume => isMuted ? 0f : musicVolume * bgmVolumeMultiplier;

    private void UpdateSourceVolumes()
    {
        AudioListener.pause = isMuted;
        AudioListener.volume = isMuted ? 0f : 1f;

        if (bgmSource != null)
        {
            bgmSource.volume = TargetBgmVolume;
            bgmSource.mute = isMuted;
        }

        if (sfxSource != null)
        {
            sfxSource.volume = isMuted ? 0f : sfxVolume;
            sfxSource.mute = isMuted;
        }
    }

    public void PlayMusicForScene(string sceneName, bool immediate = false)
    {
        bool isMainMenu = !string.IsNullOrEmpty(sceneName) && sceneName.ToLowerInvariant().Contains("mainmenu");
        AudioClip targetClip = isMainMenu
            ? (bgmMainMenu != null ? bgmMainMenu : bgmDungeon)
            : (bgmInGame != null ? bgmInGame : bgmDungeon);

        PlayBackgroundMusic(targetClip, immediate);
    }

    public void PlayBackgroundMusic()
    {
        PlayMusicForScene(SceneManager.GetActiveScene().name, immediate: true);
    }

    public void PlayBackgroundMusic(AudioClip clip, bool immediate = false)
    {
        if (bgmSource == null || clip == null)
            return;

        if (bgmSource.clip == clip && bgmSource.isPlaying)
            return;

        if (immediate || !bgmSource.isPlaying || bgmCrossfadeDuration <= 0.01f)
        {
            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
                crossfadeCoroutine = null;
            }

            bgmSource.clip = clip;
            bgmSource.loop = true;
            bgmSource.volume = TargetBgmVolume;
            bgmSource.Play();
            return;
        }

        if (crossfadeCoroutine != null)
            StopCoroutine(crossfadeCoroutine);
        crossfadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(clip));
    }

    private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip)
    {
        float halfDur = Mathf.Max(0.05f, bgmCrossfadeDuration * 0.5f);
        float startVol = bgmSource.volume;
        float t = 0f;

        while (t < halfDur)
        {
            t += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(startVol, 0f, t / halfDur);
            yield return null;
        }

        bgmSource.clip = nextClip;
        bgmSource.loop = true;
        bgmSource.Play();

        t = 0f;
        while (t < halfDur)
        {
            t += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(0f, TargetBgmVolume, t / halfDur);
            yield return null;
        }

        bgmSource.volume = TargetBgmVolume;
        crossfadeCoroutine = null;
    }

    public void PlayStep() => PlaySfxWithPitch(sfxStep, 0.92f, 1.08f, 0.6f);
    public void PlayDash() => PlaySfxWithPitch(sfxDash, 0.96f, 1.06f, 0.85f);
    public void PlayStealthKill() => PlaySfxWithPitch(sfxStealthKill, 0.95f, 1.05f, 0.95f);
    public void PlayEnemyAlert() => PlaySfxWithPitch(sfxEnemyAlert, 0.98f, 1.04f, 0.85f);
    public void PlayEnemyShoot() => PlaySfxWithPitch(sfxEnemyShoot, 0.92f, 1.08f, 0.85f);
    public void PlayBulletImpact() => PlaySfxWithPitch(sfxBulletImpact, 0.9f, 1.15f, 0.65f);
    public void PlayPlayerHit() => PlaySfxWithPitch(sfxPlayerHit, 0.93f, 1.05f, 0.9f);
    public void PlayDiamondPickup() => PlaySfx(sfxDiamondPickup, 0.95f);
    public void PlayWin() => PlaySfx(sfxWin, 0.95f);
    public void PlayLose() => PlaySfx(sfxLose, 0.95f);
    public void PlayUiClick() => PlaySfx(sfxUiClick, 0.8f);

    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null || sfxSource == null || isMuted || sfxVolume <= 0.001f)
            return;

        sfxSource.pitch = 1f;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
    }

    private void PlaySfxWithPitch(AudioClip clip, float minPitch, float maxPitch, float volumeScale = 1f)
    {
        if (clip == null || sfxSource == null || isMuted || sfxVolume <= 0.001f)
            return;

        sfxSource.pitch = Random.Range(minPitch, maxPitch);
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
    }
}
