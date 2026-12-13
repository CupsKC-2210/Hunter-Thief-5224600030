using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public enum GameState
    {
        Playing,
        Won,
        GameOver
    }

    [Serializable]
    public class EnemySpawnEntry
    {
        [Tooltip("Nama enemy saat di-spawn (opsional)")]
        public string enemyName;

        [Tooltip("Jenis enemy jika Custom Prefab dikosongkan")]
        public EnemyController.EnemyType enemyType = EnemyController.EnemyType.Pistol;

        [Tooltip("Prefab khusus opsional (jika kosong, otomatis pakai Pistol/Rifle Prefab)")]
        public GameObject customPrefab;

        [Tooltip("Titik spawn (jika kosong, otomatis spawn di patrolWaypoints[0])")]
        public Transform spawnPoint;

        [Tooltip("Titik rute patroli enemy")]
        public Transform[] patrolWaypoints;

        public bool loopPatrol = true;
    }

    public static GameManager Instance { get; private set; }

    [Header("State & Objectives")]
    public GameState currentState = GameState.Playing;
    public int totalDiamonds;
    public int collectedDiamonds;

    [Header("Level Progression")]
    [Tooltip("Nama scene level berikutnya (jika kosong otomatis memuat Build Index berikutnya jika tersedia)")]
    public string nextLevelSceneName = "";

    [Tooltip("Tombol Next Level opsional pada EndPanel")]
    public GameObject nextLevelButton;

    [Header("Enemy Prefabs & Spawner")]
    [Tooltip("Prefab default untuk Enemy Pistol")]
    public GameObject pistolEnemyPrefab;

    [Tooltip("Prefab default untuk Enemy Rifle")]
    public GameObject rifleEnemyPrefab;

    [Tooltip("Parent container di Hierarchy untuk menampung Enemy yang di-spawn saat Play")]
    public Transform spawnedEnemiesContainer;

    [Tooltip("Daftar Enemy yang akan di-spawn otomatis saat level dimulai")]
    public List<EnemySpawnEntry> enemySpawns = new List<EnemySpawnEntry>();

    [Header("UI References")]
    public Text hpText;
    public Text objectiveText;
    public Text statusText;
    public GameObject endPanel;
    public Text endTitleText;
    public Text endSubtitleText;

    [Header("Custom Condition Panels")]
    [Tooltip("Panel Win kustom sesuai desain")]
    public GameObject winPanel;
    [Tooltip("Panel Lose kustom sesuai desain")]
    public GameObject losePanel;

    [Header("Win Panel References")]
    public Text winDiamondCountText;
    public Text winSubtitleText;
    public Button winNextLevelButton;
    public Button winRestartButton;
    public Button winMainMenuButton;

    [Header("Lose Panel References")]
    public Text loseStatusText;
    public Button loseRestartButton;
    public Button loseMainMenuButton;

    private Coroutine statusCoroutine;
    private readonly List<EnemyController> spawnedEnemies = new List<EnemyController>();

    public bool IsGameActive => currentState == GameState.Playing;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        currentState = GameState.Playing;
        collectedDiamonds = 0;

        if (endPanel != null)
            endPanel.SetActive(false);
        if (winPanel != null)
            winPanel.SetActive(false);
        if (losePanel != null)
            losePanel.SetActive(false);

        SetupButtonListeners();
        ApplySavedAudioSettings();
        SpawnAllEnemies();
    }

    private void ApplySavedAudioSettings()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ApplySavedSettings();
            return;
        }

        float music = PlayerPrefs.GetFloat("HT_MusicVolume", 0.8f);
        float sfx = PlayerPrefs.GetFloat("HT_SfxVolume", 0.6f);
        bool isMuted = PlayerPrefs.GetInt("HT_MuteAudio", 0) == 1;
        AudioListener.pause = isMuted;
        AudioListener.volume = isMuted ? 0f : Mathf.Max(music, sfx);
    }

    private void SetupButtonListeners()
    {
        BindButton(winNextLevelButton, LoadNextLevel);
        BindButton(winRestartButton, RestartLevel);
        BindButton(winMainMenuButton, LoadMainMenu);
        BindButton(loseRestartButton, RestartLevel);
        BindButton(loseMainMenuButton, LoadMainMenu);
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

    private void Start()
    {
        totalDiamonds = UnityEngine.Object.FindObjectsByType<DiamondGoal>(FindObjectsSortMode.None).Length;
        UpdateObjectiveUI();

        if (statusText != null)
            statusText.text = $"Klik kiri lantai (max 3 kotak) | Hindari senter atau serang dari belakang | Kumpulkan {totalDiamonds} Diamond!";
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (currentState == GameState.Playing)
        {
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartLevel();
            }
        }
        else if (currentState == GameState.Won)
        {
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartLevel();
            }
            else if (HasNextLevel() && Keyboard.current.nKey.wasPressedThisFrame)
            {
                LoadNextLevel();
            }
            else if (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                LoadMainMenu();
            }
        }
        else if (currentState == GameState.GameOver)
        {
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartLevel();
            }
            else if (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                LoadMainMenu();
            }
        }
    }

    public void SpawnAllEnemies()
    {
        if (enemySpawns == null || enemySpawns.Count == 0)
            return;

        if (spawnedEnemiesContainer == null)
        {
            GameObject containerObj = new GameObject("Enemies");
            spawnedEnemiesContainer = containerObj.transform;
        }

        for (int i = 0; i < enemySpawns.Count; i++)
        {
            EnemySpawnEntry entry = enemySpawns[i];
            if (entry == null)
                continue;

            GameObject prefab = entry.customPrefab != null
                ? entry.customPrefab
                : (entry.enemyType == EnemyController.EnemyType.Rifle ? rifleEnemyPrefab : pistolEnemyPrefab);

            if (prefab == null)
            {
                Debug.LogWarning($"[GameManager] Prefab belum dipasang untuk enemy index {i} ({entry.enemyType}).", this);
                continue;
            }

            Vector3 spawnPos = Vector3.zero;
            if (entry.spawnPoint != null)
                spawnPos = entry.spawnPoint.position;
            else if (entry.patrolWaypoints != null && entry.patrolWaypoints.Length > 0 && entry.patrolWaypoints[0] != null)
                spawnPos = entry.patrolWaypoints[0].position;

            GameObject enemyObj = Instantiate(prefab, spawnPos, Quaternion.identity, spawnedEnemiesContainer);
            if (!string.IsNullOrEmpty(entry.enemyName))
                enemyObj.name = entry.enemyName;

            EnemyController controller = enemyObj.GetComponent<EnemyController>();
            if (controller != null)
            {
                controller.patrolWaypoints = entry.patrolWaypoints;
                controller.loopPatrol = entry.loopPatrol;
                spawnedEnemies.Add(controller);
            }
        }
    }

    public void UpdateHP(int current, int max)
    {
        if (hpText != null)
            hpText.text = $"HP: {current} / {max}";
    }

    public void CollectDiamond()
    {
        if (currentState != GameState.Playing)
            return;

        collectedDiamonds++;
        UpdateObjectiveUI();

        if (totalDiamonds > 0 && collectedDiamonds >= totalDiamonds)
        {
            TriggerWin();
        }
        else
        {
            AudioManager.Instance?.PlayDiamondPickup();
            int remaining = Mathf.Max(0, totalDiamonds - collectedDiamonds);
            ShowStatusMessage($"Diamond diambil! Sisa {remaining} Diamond lagi.", 2.0f);
        }
    }

    private void UpdateObjectiveUI()
    {
        if (objectiveText != null)
            objectiveText.text = $"Diamond: {collectedDiamonds} / {totalDiamonds}";
    }

    public void ShowStatusMessage(string message, float duration = 2f)
    {
        if (statusText == null)
            return;

        if (statusCoroutine != null)
            StopCoroutine(statusCoroutine);

        statusCoroutine = StartCoroutine(StatusMessageRoutine(message, duration));
    }

    private IEnumerator StatusMessageRoutine(string message, float duration)
    {
        statusText.text = message;
        yield return new WaitForSeconds(duration);
        if (statusText != null && currentState == GameState.Playing)
            statusText.text = "";
    }

    public void TriggerWin()
    {
        if (currentState != GameState.Playing)
            return;

        currentState = GameState.Won;
        AudioManager.Instance?.PlayWin();
        bool hasNext = HasNextLevel();

        if (winPanel != null)
        {
            winPanel.SetActive(true);
            if (winDiamondCountText != null)
                winDiamondCountText.text = $"{collectedDiamonds} / {totalDiamonds}";
            if (winSubtitleText != null)
                winSubtitleText.text = $"Semua Diamond ({collectedDiamonds}/{totalDiamonds}) berhasil dicuri!";
            if (winNextLevelButton != null)
                winNextLevelButton.gameObject.SetActive(hasNext);
        }
        if (losePanel != null)
            losePanel.SetActive(false);

        // Fallback untuk panel lama jika winPanel belum terpasang
        if (endPanel != null && winPanel == null)
            endPanel.SetActive(true);
        if (nextLevelButton != null)
            nextLevelButton.SetActive(hasNext);
        if (endTitleText != null)
        {
            endTitleText.text = "MISI BERHASIL!";
            endTitleText.color = new Color(0.2f, 0.95f, 0.85f, 1f);
        }
        if (endSubtitleText != null)
        {
            string hint = hasNext
                ? "Tekan N untuk Level Berikutnya atau R untuk Restart."
                : "Tekan R atau klik Restart untuk bermain lagi.";
            endSubtitleText.text = $"Semua Diamond ({collectedDiamonds}/{totalDiamonds}) berhasil dicuri!\n{hint}";
        }
    }

    public void TriggerGameOver()
    {
        if (currentState != GameState.Playing)
            return;

        currentState = GameState.GameOver;
        AudioManager.Instance?.PlayLose();

        if (losePanel != null)
        {
            losePanel.SetActive(true);
            if (loseStatusText != null)
                loseStatusText.text = "HP HABIS";
        }
        if (winPanel != null)
            winPanel.SetActive(false);

        // Fallback untuk panel lama jika losePanel belum terpasang
        if (endPanel != null && losePanel == null)
            endPanel.SetActive(true);
        if (nextLevelButton != null)
            nextLevelButton.SetActive(false);
        if (endTitleText != null)
        {
            endTitleText.text = "TERTANGKAP!";
            endTitleText.color = new Color(1f, 0.3f, 0.3f, 1f);
        }
        if (endSubtitleText != null)
            endSubtitleText.text = "HP kamu habis!\nTekan R atau klik Restart untuk mencoba lagi.";
    }

    public bool HasNextLevel()
    {
        if (!string.IsNullOrEmpty(nextLevelSceneName))
            return true;

        int nextIdx = SceneManager.GetActiveScene().buildIndex + 1;
        return nextIdx > 0 && nextIdx < SceneManager.sceneCountInBuildSettings;
    }

    public void LoadNextLevel()
    {
        AudioManager.Instance?.PlayUiClick();
        if (!string.IsNullOrEmpty(nextLevelSceneName))
        {
            SceneManager.LoadScene(nextLevelSceneName);
            return;
        }

        int nextIdx = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextIdx > 0 && nextIdx < SceneManager.sceneCountInBuildSettings)
            SceneManager.LoadScene(nextIdx);
    }

    public void RestartLevel()
    {
        AudioManager.Instance?.PlayUiClick();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void LoadMainMenu()
    {
        AudioManager.Instance?.PlayUiClick();
        SceneManager.LoadScene("MainMenuScene");
    }
}
