#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class UIAndMenuBuilder
{
    private const string SetupKey = "HunterThief_UI_Audio_v12";

    private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
    private const string Level1ScenePath = "Assets/Scenes/In_Game_lvl_1.unity";
    private const string Level2ScenePath = "Assets/Scenes/In_Game_lvl_2.unity";

    private const string AudioDir = "Assets/Audio";

    private const string UIDir = "Assets/Asset/UI";
    private const string WinDir = "Assets/Asset/UI/Win Condition";
    private const string LoseDir = "Assets/Asset/UI/Lose Condition";
    private const string MainMenuBgDir = "Assets/Asset/UI/MainMenu/Background_Main Menu";
    private const string MainMenuSettingDir = "Assets/Asset/UI/MainMenu/MainMenuSetting_yang Baru";
    private const string MainMenuQuitDir = "Assets/Asset/UI/MainMenu/Quit_MainMenu";
    private const string FontDir = "Assets/Asset/UI/Fonts";

    static UIAndMenuBuilder()
    {
        EditorApplication.delayCall += OnDelayCall;
    }

    private static void OnDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (!EditorPrefs.GetBool(SetupKey, false) || NeedsAudioRepairOnly())
        {
            if (SyncAudioManagerAcrossAllScenes())
            {
                EditorPrefs.SetBool(SetupKey, true);
            }
        }
        else if (NeedsSpriteOrUIRepair())
        {
            if (BuildAllUIAndMenuInternal())
            {
                EditorPrefs.SetBool(SetupKey, true);
            }
        }
    }

    private static bool NeedsSpriteOrUIRepair()
    {
        if (Directory.Exists(UIDir))
        {
            string[] pngs = Directory.GetFiles(UIDir, "*.png", SearchOption.AllDirectories);
            foreach (string rawPath in pngs)
            {
                string assetPath = rawPath.Replace('\\', '/');
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null && (importer.spriteImportMode != SpriteImportMode.Single
                    || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || importer.filterMode != FilterMode.Bilinear))
                {
                    return true;
                }
            }
        }

        // Cek apakah scene aktif saat ini MainMenuScene tapi belum punya MainMenuPanel / QuitPanel
        Scene active = SceneManager.GetActiveScene();
        if (active.path == MainMenuScenePath)
        {
            if (GameObject.Find("MainMenuPanel") == null || GameObject.Find("QuitPanel") == null || GameObject.Find("SettingPanel") == null)
                return true;
        }

        GameObject hud = GameObject.Find("HUD_Canvas");
        if (hud != null)
        {
            Transform loseBadge = hud.transform.Find("LosePanel/LoseCard/BadgeFrame");
            Transform winBadge = hud.transform.Find("WinPanel/WinCard/BadgeFrame");
            if (loseBadge == null || winBadge == null)
                return true;

            Image loseBadgeImg = loseBadge.GetComponent<Image>();
            Image winBadgeImg = winBadge.GetComponent<Image>();
            if (loseBadgeImg == null || loseBadgeImg.sprite == null || winBadgeImg == null || winBadgeImg.sprite == null)
                return true;
        }

        AudioManager existingAudio = Object.FindFirstObjectByType<AudioManager>();
        if (existingAudio == null || existingAudio.bgmMainMenu == null || existingAudio.bgmInGame == null || existingAudio.sfxStep == null || existingAudio.sfxBulletImpact == null)
            return true;

        return false;
    }

    private static bool NeedsAudioRepairOnly()
    {
        AudioManager existingAudio = Object.FindFirstObjectByType<AudioManager>();
        return existingAudio == null
            || existingAudio.bgmMainMenu == null
            || existingAudio.bgmInGame == null
            || existingAudio.sfxBulletImpact == null
            || existingAudio.sfxStep == null
            || existingAudio.sfxUiClick == null;
    }

    [MenuItem("Tools/Hunter Thief/Sync AudioManager (BGM & SFX)")]
    public static bool SyncAudioManagerAcrossAllScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return false;

        string prevScenePath = SceneManager.GetActiveScene().path;
        string[] targetScenes = { MainMenuScenePath, Level1ScenePath, Level2ScenePath };

        foreach (string path in targetScenes)
        {
            if (!File.Exists(path))
                continue;

            Scene sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            EnsureAudioManagerInCurrentScene();
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
        }

        if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
            EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);

        Debug.Log("[UIAndMenuBuilder] AudioManager (bgmMainMenu, bgmInGame & seluruh SFX) berhasil disinkronkan ke semua scene!");
        return true;
    }

    [MenuItem("Tools/Hunter Thief/Setup UI (Win, Lose & Main Menu)")]
    public static void SetupUIAndMenuMenuItem()
    {
        if (BuildAllUIAndMenuInternal())
        {
            EditorPrefs.SetBool(SetupKey, true);
            EditorUtility.DisplayDialog("Hunter Thief", "MainMenuScene (MainMenuPanel, SettingPanel, QuitPanel), Win Panel, Lose Panel & seluruh setting sprite UI berhasil dibangun dan disimpan!", "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("Hunter Thief", "Gagal membangun UI. Periksa Console log.", "OK");
        }
    }

    [MenuItem("Tools/Hunter Thief/Scenes/Open Main Menu Scene")]
    public static void OpenMainMenuScene()
    {
        if (File.Exists(MainMenuScenePath))
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        }
    }

    [MenuItem("Tools/Hunter Thief/Scenes/Open Level 1")]
    public static void OpenLevel1Scene()
    {
        if (File.Exists(Level1ScenePath))
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(Level1ScenePath, OpenSceneMode.Single);
        }
    }

    [MenuItem("Tools/Hunter Thief/Scenes/Open Level 2")]
    public static void OpenLevel2Scene()
    {
        if (File.Exists(Level2ScenePath))
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
        }
    }

    public static bool BuildAllUIAndMenuInternal()
    {
        string originalScenePath = SceneManager.GetActiveScene().path;

        AssetDatabase.Refresh();
        FixAllUISpriteImportSettings();
        AssetDatabase.Refresh();

        if (!BuildMainMenuSceneInternal())
        {
            Debug.LogError("[UIAndMenuBuilder] Gagal membangun MainMenuScene.");
            return false;
        }

        if (File.Exists(Level1ScenePath))
            BuildWinLosePanelsInScene(Level1ScenePath, "In_Game_lvl_2");

        if (File.Exists(Level2ScenePath))
            BuildWinLosePanelsInScene(Level2ScenePath, "");

        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        Debug.Log("[UIAndMenuBuilder] Seluruh UI (MainMenuPanel, SettingPanel, QuitPanel, WinPanel, LosePanel) berhasil dibangun & disimpan!");
        return true;
    }

    private static void FixAllUISpriteImportSettings()
    {
        if (!Directory.Exists(UIDir))
            return;

        string[] pngFiles = Directory.GetFiles(UIDir, "*.png", SearchOption.AllDirectories);
        int fixedCount = 0;

        foreach (string rawPath in pngFiles)
        {
            string assetPath = rawPath.Replace('\\', '/');
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                continue;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }
            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (Mathf.Abs(importer.spritePixelsPerUnit - 100f) > 0.01f)
            {
                importer.spritePixelsPerUnit = 100f;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                fixedCount++;
            }
        }

        Debug.Log($"[UIAndMenuBuilder] Fixed TextureImporter settings on {fixedCount} UI sprites (Single, Bilinear, Uncompressed).");
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        if (File.Exists(MainMenuScenePath))
            scenes.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));
        if (File.Exists(Level1ScenePath))
            scenes.Add(new EditorBuildSettingsScene(Level1ScenePath, true));
        if (File.Exists(Level2ScenePath))
            scenes.Add(new EditorBuildSettingsScene(Level2ScenePath, true));

        foreach (var sc in EditorBuildSettings.scenes)
        {
            if (sc.path != MainMenuScenePath && sc.path != Level1ScenePath && sc.path != Level2ScenePath && !sc.path.Contains("SampleScene"))
            {
                if (File.Exists(sc.path))
                    scenes.Add(sc);
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[UIAndMenuBuilder] Build Settings diupdate: 0=MainMenuScene, 1=In_Game_lvl_1, 2=In_Game_lvl_2.");
    }

    // ==========================================
    // 1. MEMBANGUN MAIN MENU SCENE (MainMenuPanel, SettingPanel, QuitPanel)
    // ==========================================
    public static bool BuildMainMenuSceneInternal()
    {
        Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Font rockwell = LoadFont("RockwellBold.ttf");
        Font bahnschrift = LoadFont("Bahnschrift.ttf");

        // --- Load Asset MainMenuPanel ---
        Sprite dungeonBg = LoadSpriteExact(MainMenuBgDir + "/Main menu Background Dungeon.png");
        Sprite judulGameSprite = LoadSpriteExact(MainMenuBgDir + "/JUDUL GAME.png");
        if (judulGameSprite == null)
            judulGameSprite = LoadSpriteByPattern(MainMenuBgDir, "*JUDUL GAME*.png");
        Sprite mainMenuSubSprite = LoadSpriteExact(MainMenuBgDir + "/M A I N   M E N U.png");
        Sprite newGameBtnSprite = LoadSpriteExact(MainMenuBgDir + "/New Game button.png");
        Sprite settingBtnSprite = LoadSpriteExact(MainMenuBgDir + "/Setting button.png");
        Sprite quitBtnSprite = LoadSpriteExact(MainMenuBgDir + "/Quit button.png");
        Sprite pilihPetualanganSprite = LoadSpriteExact(MainMenuBgDir + "/Pilih petualanganmu.png");

        // --- Load Asset SettingPanel ---
        Sprite settingPanelBg = LoadSpriteExact(MainMenuSettingDir + "/Setting Panel.png");
        Sprite audioTabSprite = LoadSpriteExact(MainMenuSettingDir + "/Audio tab.png");
        Sprite displayTabSprite = LoadSpriteExact(MainMenuSettingDir + "/Display tab.png");
        Sprite controlsTabSprite = LoadSpriteExact(MainMenuSettingDir + "/Controls tab.png");
        Sprite audioTeksSprite = LoadSpriteExact(MainMenuSettingDir + "/Audio_Teks.png");
        Sprite sfxTeksSprite = LoadSpriteExact(MainMenuSettingDir + "/SFX_Teks.png");
        Sprite muteTeksSprite = LoadSpriteExact(MainMenuSettingDir + "/Mute_Audio_Teks.png");
        Sprite boxSoundSprite = LoadSpriteExact(MainMenuSettingDir + "/Box_Sound.png");
        Sprite isiDalamBoxSprite = LoadSpriteExact(MainMenuSettingDir + "/Isi_dalam_box.png");
        Sprite thumbInsetSprite = LoadSpriteExact(MainMenuSettingDir + "/Toggle Sound.png");
        Sprite switchWellSprite = LoadSpriteExact(MainMenuSettingDir + "/Switch well.png");
        Sprite boxToggleKnobSprite = LoadSpriteExact(MainMenuSettingDir + "/Box_In_toggle_mute.png");
        Sprite resetBtnSprite = LoadSpriteExact(MainMenuSettingDir + "/Reset audio button.png");
        Sprite saveBtnSprite = LoadSpriteExact(MainMenuSettingDir + "/Save settings button.png");
        Sprite backHintSprite = LoadSpriteExact(MainMenuSettingDir + "/Back key hint.png");
        Sprite backHintTextSprite = LoadSpriteExact(MainMenuSettingDir + "/Teks_back to main menu.png");

        // --- Load Asset QuitPanel ---
        Sprite quitStoneBg = LoadSpriteExact(MainMenuQuitDir + "/Quit stone panel.png");
        Sprite quitDiamondIcon = LoadSpriteByPattern(WinDir, "*diamond*.png");
        Sprite keluarTitleSprite = LoadSpriteExact(MainMenuQuitDir + "/Keluar dari game_.png");
        Sprite quitBodySprite = LoadSpriteExact(MainMenuQuitDir + "/Kamu akan kembali ke desktop._Pilih Cancel untuk tetap di main menu.png");
        Sprite cancelQuitBtnSprite = LoadSpriteExact(MainMenuQuitDir + "/Cancel quit button.png");
        Sprite confirmQuitBtnSprite = LoadSpriteExact(MainMenuQuitDir + "/Confirm quit button.png");
        Sprite konfirmasiFooterSprite = LoadSpriteExact(MainMenuQuitDir + "/KONFIRMASI KELUAR.png");

        // Camera
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.07f, 0.07f, 1f);
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camObj.transform.position = new Vector3(0f, 0f, -10f);
        camObj.AddComponent<AudioListener>();

        // EventSystem
        GameObject eventObj = new GameObject("EventSystem");
        eventObj.AddComponent<EventSystem>();
        eventObj.AddComponent<InputSystemUIInputModule>();

        // Canvas (Reference 1280 x 720 agar seluruh asset 1280x720, 760x548, 321x65 presisi 1:1!)
        GameObject canvasObj = new GameObject("Menu_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // MainMenuManager
        GameObject managerObj = new GameObject("MainMenuManager");
        MainMenuManager menuMgr = managerObj.AddComponent<MainMenuManager>();
        menuMgr.firstLevelSceneName = "In_Game_lvl_1";

        // Outer solid dark backdrop
        GameObject outerBg = CreateUIObject("OuterBackdrop", canvasObj.transform);
        StretchFull(outerBg.GetComponent<RectTransform>());
        Image outerBgImg = outerBg.AddComponent<Image>();
        outerBgImg.color = new Color(0.04f, 0.07f, 0.07f, 1f);

        // ==========================================
        // A. MAIN MENU PANEL (Sesuai Gambar 1)
        // ==========================================
        GameObject mainMenuPanel = CreateUIObject("MainMenuPanel", canvasObj.transform);
        StretchFull(mainMenuPanel.GetComponent<RectTransform>());

        // Background Dungeon 1280 x 720
        GameObject bgDungeonObj = CreateImageObject("MainMenuBackgroundDungeon", mainMenuPanel.transform, dungeonBg, new Vector2(1280, 720), Vector2.zero, preserveAspect: true);
        bgDungeonObj.GetComponent<Image>().raycastTarget = false;

        // Judul Game (380 x 52) di bawah diamond atas
        CreateImageObject("JudulGame", mainMenuPanel.transform, judulGameSprite, new Vector2(380, 52), new Vector2(0, 155), preserveAspect: true);

        // M A I N   M E N U (109 x 11)
        CreateImageObject("MainMenuLabel", mainMenuPanel.transform, mainMenuSubSprite, new Vector2(109, 11), new Vector2(0, 105), preserveAspect: true);

        // 3 Tombol Tengah (321 x 65)
        GameObject newGameBtnObj = CreateButton(mainMenuPanel.transform, "NewGameButton", newGameBtnSprite, new Vector2(321, 65), new Vector2(0, 15));
        GameObject settingBtnObj = CreateButton(mainMenuPanel.transform, "SettingButton", settingBtnSprite, new Vector2(321, 65), new Vector2(0, -65));
        GameObject quitBtnObj = CreateButton(mainMenuPanel.transform, "QuitButton", quitBtnSprite, new Vector2(321, 65), new Vector2(0, -145));

        // Pilih petualanganmu. (154 x 16)
        CreateImageObject("PilihPetualanganmu", mainMenuPanel.transform, pilihPetualanganSprite, new Vector2(154, 16), new Vector2(0, -225), preserveAspect: true);

        menuMgr.mainMenuPanel = mainMenuPanel;
        menuMgr.newGameButton = newGameBtnObj.GetComponent<Button>();
        menuMgr.settingButton = settingBtnObj.GetComponent<Button>();
        menuMgr.quitButton = quitBtnObj.GetComponent<Button>();

        SetPersistentButtonListener(menuMgr.newGameButton, menuMgr.OnNewGameClicked);
        SetPersistentButtonListener(menuMgr.settingButton, menuMgr.OnSettingsClicked);
        SetPersistentButtonListener(menuMgr.quitButton, menuMgr.OnQuitClicked);

        // ==========================================
        // B. QUIT PANEL (Sesuai Gambar 2)
        // ==========================================
        GameObject quitPanel = CreateUIObject("QuitPanel", canvasObj.transform);
        StretchFull(quitPanel.GetComponent<RectTransform>());
        Image quitDimOverlay = quitPanel.AddComponent<Image>();
        quitDimOverlay.color = new Color(0f, 0f, 0f, 0.72f);

        // Quit Stone Panel (762 x 550)
        GameObject quitCard = CreateImageObject("QuitStonePanel", quitPanel.transform, quitStoneBg, new Vector2(762, 550), Vector2.zero, preserveAspect: true);

        // Diamond icon di atas
        CreateImageObject("DiamondIcon", quitCard.transform, quitDiamondIcon, new Vector2(54, 54), new Vector2(0, 165), preserveAspect: true);

        // "KELUAR DARI GAME?" (337 x 25)
        CreateImageObject("KeluarDariGameTitle", quitCard.transform, keluarTitleSprite, new Vector2(337, 25), new Vector2(0, 75), preserveAspect: true);

        // "Kamu akan kembali ke desktop. Pilih Cancel untuk tetap di main menu." (322 x 40)
        CreateImageObject("QuitBodyText", quitCard.transform, quitBodySprite, new Vector2(322, 40), new Vector2(0, 10), preserveAspect: true);

        // Tombol Cancel & Quit (321 x 65) bersebelahan
        GameObject cancelQuitBtnObj = CreateButton(quitCard.transform, "CancelButton", cancelQuitBtnSprite, new Vector2(321, 65), new Vector2(-172, -100));
        GameObject confirmQuitBtnObj = CreateButton(quitCard.transform, "ConfirmQuitButton", confirmQuitBtnSprite, new Vector2(321, 65), new Vector2(172, -100));

        // Footer "KONFIRMASI KELUAR" (124 x 9)
        CreateImageObject("KonfirmasiKeluarFooter", quitCard.transform, konfirmasiFooterSprite, new Vector2(124, 9), new Vector2(0, -185), preserveAspect: true);

        quitPanel.SetActive(false);
        menuMgr.quitPanel = quitPanel;
        menuMgr.cancelQuitButton = cancelQuitBtnObj.GetComponent<Button>();
        menuMgr.confirmQuitButton = confirmQuitBtnObj.GetComponent<Button>();

        SetPersistentButtonListener(menuMgr.cancelQuitButton, menuMgr.CloseQuitPanel);
        SetPersistentButtonListener(menuMgr.confirmQuitButton, menuMgr.ConfirmQuitGame);

        // ==========================================
        // C. SETTING PANEL (Sesuai Gambar 3)
        // ==========================================
        GameObject settingPanel = CreateUIObject("SettingPanel", canvasObj.transform);
        StretchFull(settingPanel.GetComponent<RectTransform>());
        Image settingDimOverlay = settingPanel.AddComponent<Image>();
        settingDimOverlay.color = new Color(0f, 0f, 0f, 0.72f);

        // Setting Card (760 x 548) agak naik ke Y=+25 agar Esc hint muat di bawahnya
        GameObject settingCard = CreateImageObject("SettingCard", settingPanel.transform, settingPanelBg, new Vector2(760, 548), new Vector2(0, 25), preserveAspect: true);

        // Tombol Close [X] di pojok kanan atas SettingCard
        GameObject closeXObj = CreateUIObject("CloseButton", settingCard.transform);
        RectTransform closeXRt = closeXObj.GetComponent<RectTransform>();
        closeXRt.sizeDelta = new Vector2(40, 40);
        closeXRt.anchoredPosition = new Vector2(315, 212);
        Image closeXImg = closeXObj.AddComponent<Image>();
        closeXImg.color = new Color(0.11f, 0.16f, 0.17f, 1f);
        Outline closeXOutline = closeXObj.AddComponent<Outline>();
        closeXOutline.effectColor = new Color(0.75f, 0.65f, 0.45f, 0.9f);
        closeXOutline.effectDistance = new Vector2(1.5f, -1.5f);
        Button closeXBtn = closeXObj.AddComponent<Button>();
        closeXBtn.targetGraphic = closeXImg;
        CreateText(closeXObj.transform, "XLabel", "✕", bahnschrift, 22, FontStyle.Bold, new Color(0.95f, 0.93f, 0.85f, 1f), Vector2.zero, new Vector2(40, 40));

        // 3 Tab Buttons (160 x 48)
        GameObject audioTabObj = CreateButton(settingCard.transform, "AudioTabButton", audioTabSprite, new Vector2(160, 48), new Vector2(-185, 140));
        GameObject displayTabObj = CreateButton(settingCard.transform, "DisplayTabButton", displayTabSprite, new Vector2(160, 48), new Vector2(-25, 140));
        GameObject controlsTabObj = CreateButton(settingCard.transform, "ControlsTabButton", controlsTabSprite, new Vector2(160, 48), new Vector2(135, 140));

        // Divider garis bawah tab
        GameObject tabDivider = CreateUIObject("TabDividerLine", settingCard.transform);
        RectTransform tabDivRt = tabDivider.GetComponent<RectTransform>();
        tabDivRt.sizeDelta = new Vector2(640, 1.5f);
        tabDivRt.anchoredPosition = new Vector2(0, 116);
        tabDivider.AddComponent<Image>().color = new Color(0.35f, 0.40f, 0.36f, 0.55f);

        // Garis emas penanda tab aktif
        GameObject tabIndicator = CreateUIObject("ActiveTabIndicator", settingCard.transform);
        RectTransform tabIndRt = tabIndicator.GetComponent<RectTransform>();
        tabIndRt.sizeDelta = new Vector2(160, 2.5f);
        tabIndRt.anchoredPosition = new Vector2(-185, 117);
        tabIndicator.AddComponent<Image>().color = new Color(0.83f, 0.74f, 0.54f, 1f);

        // --- TAB 1: AUDIO CONTENT ---
        GameObject audioContent = CreateUIObject("AudioTabContent", settingCard.transform);
        StretchFull(audioContent.GetComponent<RectTransform>());

        // Baris 1: Music Audio Slider
        CreateImageObject("AudioLabelImg", audioContent.transform, audioTeksSprite, new Vector2(47, 14), new Vector2(-258, 74), preserveAspect: true);
        Text musicPctText = CreateText(audioContent.transform, "MusicPercentText", "80%", bahnschrift, 16, FontStyle.Normal, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(35, 74), new Vector2(60, 25), TextAnchor.MiddleRight);
        Slider musicSlider = CreateStyledAudioSlider("MusicSlider", audioContent.transform, new Vector2(-110, 44), boxSoundSprite, isiDalamBoxSprite, thumbInsetSprite, 0.8f);
        CreateText(audioContent.transform, "MusicRightTitle", "MUSIK LATAR", bahnschrift, 12, FontStyle.Bold, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(215, 74), new Vector2(220, 22), TextAnchor.MiddleLeft);
        CreateText(audioContent.transform, "MusicRightDesc", "Atur volume musik\ndi menu dan permainan.", bahnschrift, 12, FontStyle.Normal, new Color(0.65f, 0.70f, 0.66f, 1f), new Vector2(215, 42), new Vector2(220, 38), TextAnchor.MiddleLeft);

        // Baris 2: SFX Slider
        CreateImageObject("SfxLabelImg", audioContent.transform, sfxTeksSprite, new Vector2(32, 13), new Vector2(-266, -10), preserveAspect: true);
        Text sfxPctText = CreateText(audioContent.transform, "SfxPercentText", "60%", bahnschrift, 16, FontStyle.Normal, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(35, -10), new Vector2(60, 25), TextAnchor.MiddleRight);
        Slider sfxSlider = CreateStyledAudioSlider("SfxSlider", audioContent.transform, new Vector2(-110, -40), boxSoundSprite, isiDalamBoxSprite, thumbInsetSprite, 0.6f);
        CreateText(audioContent.transform, "SfxRightTitle", "EFEK SUARA", bahnschrift, 12, FontStyle.Bold, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(215, -10), new Vector2(220, 22), TextAnchor.MiddleLeft);
        CreateText(audioContent.transform, "SfxRightDesc", "Langkah, tembakan,\ndan interaksi objek.", bahnschrift, 12, FontStyle.Normal, new Color(0.65f, 0.70f, 0.66f, 1f), new Vector2(215, -42), new Vector2(220, 38), TextAnchor.MiddleLeft);

        // Baris 3: Mute Audio Toggle
        CreateImageObject("MuteLabelImg", audioContent.transform, muteTeksSprite, new Vector2(88, 13), new Vector2(-238, -100), preserveAspect: true);
        GameObject muteSwitchObj = CreateButton(audioContent.transform, "MuteToggleSwitch", switchWellSprite, new Vector2(66, 28), new Vector2(25, -100));
        GameObject muteKnobObj = CreateImageObject("Knob", muteSwitchObj.transform, boxToggleKnobSprite, new Vector2(24, 20), new Vector2(-17, 0), preserveAspect: true);

        // --- TAB 2: DISPLAY CONTENT ---
        GameObject displayContent = CreateUIObject("DisplayTabContent", settingCard.transform);
        StretchFull(displayContent.GetComponent<RectTransform>());

        CreateText(displayContent.transform, "FullscreenLabel", "Layar Penuh (Fullscreen)", bahnschrift, 16, FontStyle.Normal, new Color(0.85f, 0.88f, 0.85f, 1f), new Vector2(-170, 50), new Vector2(240, 30), TextAnchor.MiddleLeft);
        GameObject fsSwitchObj = CreateButton(displayContent.transform, "FullscreenToggleSwitch", switchWellSprite, new Vector2(66, 28), new Vector2(20, 50));
        GameObject fsKnobObj = CreateImageObject("Knob", fsSwitchObj.transform, boxToggleKnobSprite, new Vector2(24, 20), new Vector2(17, 0), preserveAspect: true);
        CreateText(displayContent.transform, "FsRightTitle", "MODE LAYAR", bahnschrift, 12, FontStyle.Bold, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(215, 58), new Vector2(220, 22), TextAnchor.MiddleLeft);
        CreateText(displayContent.transform, "FsRightDesc", "Beralih antara layar penuh\ndan tampilan jendela.", bahnschrift, 12, FontStyle.Normal, new Color(0.65f, 0.70f, 0.66f, 1f), new Vector2(215, 28), new Vector2(220, 38), TextAnchor.MiddleLeft);

        CreateText(displayContent.transform, "ResLabel", "Resolusi Saat Ini", bahnschrift, 16, FontStyle.Normal, new Color(0.85f, 0.88f, 0.85f, 1f), new Vector2(-170, -25), new Vector2(240, 30), TextAnchor.MiddleLeft);
        Text resValueText = CreateText(displayContent.transform, "ResolutionValueText", "1280 × 720", bahnschrift, 16, FontStyle.Bold, new Color(0.83f, 0.74f, 0.54f, 1f), new Vector2(20, -25), new Vector2(160, 30), TextAnchor.MiddleLeft);
        displayContent.SetActive(false);

        // --- TAB 3: CONTROLS CONTENT ---
        GameObject controlsContent = CreateUIObject("ControlsTabContent", settingCard.transform);
        StretchFull(controlsContent.GetComponent<RectTransform>());
        string controlsGuide = "• Klik Kiri (Lantai / Ruang Kosong) : Berjalan hingga maksimal 3 kotak.\n\n"
                             + "• Klik Kiri (Pada Musuh) : Dash teleport instan & bunuh (jarak maksimal 2 kotak).\n\n"
                             + "• Senter Penjaga : Hindari kerucut cahaya agar musuh tidak menembak.\n\n"
                             + "• Tombol R : Restart level  |  Tombol N : Level berikutnya  |  Tombol Esc : Menu Utama";
        CreateText(controlsContent.transform, "ControlsGuideText", controlsGuide, bahnschrift, 14, FontStyle.Normal, new Color(0.88f, 0.90f, 0.86f, 1f), new Vector2(0, 10), new Vector2(610, 175), TextAnchor.MiddleLeft);
        controlsContent.SetActive(false);

        // Divider garis bawah konten
        GameObject bottomDivider = CreateUIObject("BottomDividerLine", settingCard.transform);
        RectTransform botDivRt = bottomDivider.GetComponent<RectTransform>();
        botDivRt.sizeDelta = new Vector2(640, 1.5f);
        botDivRt.anchoredPosition = new Vector2(0, -142);
        bottomDivider.AddComponent<Image>().color = new Color(0.35f, 0.40f, 0.36f, 0.55f);

        // Tombol Reset & Simpan (321 x 65)
        GameObject resetBtnObj = CreateButton(settingCard.transform, "ResetButton", resetBtnSprite, new Vector2(321, 65), new Vector2(-168, -194));
        GameObject saveBtnObj = CreateButton(settingCard.transform, "SaveButton", saveBtnSprite, new Vector2(321, 65), new Vector2(168, -194));
        Text statusFeedbackText = CreateText(settingCard.transform, "SettingsStatusText", "", bahnschrift, 12, FontStyle.Bold, new Color(0.43f, 0.91f, 0.82f, 1f), new Vector2(0, -242), new Vector2(400, 24));

        // Esc Back Hint tepat di bawah SettingCard
        CreateImageObject("EscKeyHint", settingPanel.transform, backHintSprite, new Vector2(52, 42), new Vector2(-85, -295), preserveAspect: true);
        CreateImageObject("EscKeyLabel", settingPanel.transform, backHintTextSprite, new Vector2(146, 11), new Vector2(26, -295), preserveAspect: true);

        settingPanel.SetActive(false);

        // Wiring MainMenuManager references
        menuMgr.settingsPanel = settingPanel;
        menuMgr.closeSettingsButton = closeXBtn;
        menuMgr.audioTabButton = audioTabObj.GetComponent<Button>();
        menuMgr.displayTabButton = displayTabObj.GetComponent<Button>();
        menuMgr.controlsTabButton = controlsTabObj.GetComponent<Button>();
        menuMgr.audioTabContent = audioContent;
        menuMgr.displayTabContent = displayContent;
        menuMgr.controlsTabContent = controlsContent;
        menuMgr.activeTabIndicator = tabIndRt;
        menuMgr.musicSlider = musicSlider;
        menuMgr.musicPercentText = musicPctText;
        menuMgr.sfxSlider = sfxSlider;
        menuMgr.sfxPercentText = sfxPctText;
        menuMgr.muteToggleButton = muteSwitchObj.GetComponent<Button>();
        menuMgr.muteSwitchKnob = muteKnobObj.GetComponent<RectTransform>();
        menuMgr.fullscreenToggleButton = fsSwitchObj.GetComponent<Button>();
        menuMgr.fullscreenSwitchKnob = fsKnobObj.GetComponent<RectTransform>();
        menuMgr.displayResolutionText = resValueText;
        menuMgr.resetSettingsButton = resetBtnObj.GetComponent<Button>();
        menuMgr.saveSettingsButton = saveBtnObj.GetComponent<Button>();
        menuMgr.settingsStatusText = statusFeedbackText;

        SetPersistentButtonListener(menuMgr.closeSettingsButton, menuMgr.CloseSettings);
        SetPersistentButtonListener(menuMgr.audioTabButton, menuMgr.SelectAudioTab);
        SetPersistentButtonListener(menuMgr.displayTabButton, menuMgr.SelectDisplayTab);
        SetPersistentButtonListener(menuMgr.controlsTabButton, menuMgr.SelectControlsTab);
        SetPersistentButtonListener(menuMgr.muteToggleButton, menuMgr.ToggleMuteAudio);
        SetPersistentButtonListener(menuMgr.fullscreenToggleButton, menuMgr.ToggleFullscreen);
        SetPersistentButtonListener(menuMgr.resetSettingsButton, menuMgr.ResetSettingsToDefault);
        SetPersistentButtonListener(menuMgr.saveSettingsButton, menuMgr.SaveSettings);
        SetPersistentSliderListener(menuMgr.musicSlider, menuMgr.OnMusicVolumeChanged);
        SetPersistentSliderListener(menuMgr.sfxSlider, menuMgr.OnSfxVolumeChanged);

        EnsureAudioManagerInCurrentScene();

        EditorUtility.SetDirty(menuMgr);
        EditorSceneManager.MarkSceneDirty(menuScene);
        bool saved = EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);
        Debug.Log("[UIAndMenuBuilder] MainMenuScene (MainMenuPanel, SettingPanel, QuitPanel) berhasil disimpan: " + saved);
        return saved;
    }

    private static Slider CreateStyledAudioSlider(string name, Transform parent, Vector2 pos, Sprite trackSprite, Sprite fillSprite, Sprite thumbSprite, float defaultVal)
    {
        GameObject sliderObj = CreateUIObject(name, parent);
        RectTransform sliderRt = sliderObj.GetComponent<RectTransform>();
        sliderRt.sizeDelta = new Vector2(344, 26);
        sliderRt.anchoredPosition = pos;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = defaultVal;

        // Track background (Box_Sound 344 x 26)
        GameObject bgObj = CreateImageObject("Background", sliderObj.transform, trackSprite, new Vector2(344, 26), Vector2.zero, preserveAspect: true);
        StretchFull(bgObj.GetComponent<RectTransform>());

        // Fill Area (Isi_dalam_box 340 x 4 diletakkan tepat di track groove atas Box_Sound Y=+7)
        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.sizeDelta = new Vector2(-4f, 4f);
        fillAreaRt.anchoredPosition = new Vector2(0f, 7f);

        GameObject fill = CreateUIObject("Fill", fillArea.transform);
        RectTransform fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = Vector2.zero;
        Image fillImg = fill.AddComponent<Image>();
        fillImg.sprite = fillSprite;
        fillImg.type = Image.Type.Simple;
        fillImg.color = Color.white;
        slider.fillRect = fillRt;

        // Handle Slide Area (Toggle Sound 16 x 28)
        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.sizeDelta = new Vector2(-16f, 0f);
        handleAreaRt.anchoredPosition = new Vector2(0f, 7f);

        GameObject handle = CreateUIObject("Handle", handleArea.transform);
        RectTransform handleRt = handle.GetComponent<RectTransform>();
        handleRt.sizeDelta = new Vector2(16, 28);
        Image handleImg = handle.AddComponent<Image>();
        handleImg.sprite = thumbSprite;
        handleImg.preserveAspect = true;
        handleImg.color = Color.white;

        slider.targetGraphic = handleImg;
        slider.handleRect = handleRt;

        return slider;
    }

    // ==========================================
    // 2. MEMBANGUN WIN & LOSE PANEL DI IN-GAME SCENE
    // ==========================================
    public static bool BuildWinLosePanelsInScene(string scenePath, string nextLevelName)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        DestroyRootObjectsStartingWith("Group 7");
        DestroyRootObjectsStartingWith("Group 6");
        DestroyRootObjectsStartingWith("Guard helmet");
        DestroyRootObjectsStartingWith("Goal diamond");

        Font rockwell = LoadFont("RockwellBold.ttf");
        Font bahnschrift = LoadFont("Bahnschrift.ttf");

        Sprite winPanelBg = LoadSpriteByPattern(WinDir, "*Win*panel*.png");
        Sprite winBadge = LoadSpriteByPattern(WinDir, "*Group*7*.png");
        Sprite winDiamondIcon = LoadSpriteByPattern(WinDir, "*diamond*.png");
        Sprite winStatusFrame = LoadSpriteByPattern(WinDir, "*status*frame*.png");
        Sprite winNextLevelBtn = LoadSpriteByPattern(WinDir, "*Next*Level*.png");
        Sprite winRestartBtn = LoadSpriteByPattern(WinDir, "*Restart*.png");
        Sprite winMainMenuBtn = LoadSpriteByPattern(WinDir, "*Main*Menu*.png");

        Sprite losePanelBg = LoadSpriteByPattern(LoseDir, "*Lose*panel*.png");
        Sprite loseBadge = LoadSpriteByPattern(LoseDir, "*Group*7*.png");
        Sprite loseHelmetIcon = LoadSpriteByPattern(LoseDir, "*helmet*.png");
        Sprite loseAlertIcon = LoadSpriteByPattern(LoseDir, "*Group*6*.png");
        Sprite loseStatusFrame = LoadSpriteByPattern(LoseDir, "*status*frame*.png");
        Sprite loseRestartBtn = LoadSpriteByPattern(LoseDir, "*Restart*.png");
        Sprite loseMainMenuBtn = LoadSpriteByPattern(LoseDir, "*Main*Menu*.png");

        GameObject canvasObj = GameObject.Find("HUD_Canvas");
        if (canvasObj == null)
        {
            Debug.LogError($"[UIAndMenuBuilder] HUD_Canvas tidak ditemukan di scene {scenePath}");
            return false;
        }

        Transform oldEndPanel = canvasObj.transform.Find("EndPanel");
        if (oldEndPanel != null)
            oldEndPanel.gameObject.SetActive(false);

        Transform existingWin = canvasObj.transform.Find("WinPanel");
        if (existingWin != null) Object.DestroyImmediate(existingWin.gameObject);

        Transform existingLose = canvasObj.transform.Find("LosePanel");
        if (existingLose != null) Object.DestroyImmediate(existingLose.gameObject);

        // --- 1. WIN PANEL ---
        GameObject winPanelObj = CreateUIObject("WinPanel", canvasObj.transform);
        StretchFull(winPanelObj.GetComponent<RectTransform>());
        Image winOverlay = winPanelObj.AddComponent<Image>();
        winOverlay.color = new Color(0f, 0f, 0f, 0.75f);

        GameObject winCard = CreateImageObject("WinCard", winPanelObj.transform, winPanelBg, new Vector2(576, 624), Vector2.zero, preserveAspect: true);

        CreateText(winCard.transform, "HeaderSubtitle", "MISI SELESAI", bahnschrift, 14, FontStyle.Bold, new Color(0.62f, 0.67f, 0.63f, 1f), new Vector2(0, 235), new Vector2(400, 30));

        GameObject winBadgeObj = CreateImageObject("BadgeFrame", winCard.transform, winBadge, new Vector2(412, 124), new Vector2(0, 160), preserveAspect: true);
        CreateImageObject("DiamondIcon", winBadgeObj.transform, winDiamondIcon, new Vector2(84, 84), Vector2.zero, preserveAspect: true);

        CreateText(winCard.transform, "TitleText", "MISI BERHASIL!", rockwell, 38, FontStyle.Bold, new Color(0.96f, 0.94f, 0.86f, 1f), new Vector2(0, 75), new Vector2(500, 50));
        Text winSubText = CreateText(winCard.transform, "SubtitleText", "Semua Diamond berhasil dicuri!", bahnschrift, 16, FontStyle.Bold, new Color(0.93f, 0.91f, 0.82f, 1f), new Vector2(0, 35), new Vector2(500, 30));
        CreateText(winCard.transform, "DescText", "Jalur aman. Lanjutkan ke target berikutnya.", bahnschrift, 13, FontStyle.Normal, new Color(0.56f, 0.62f, 0.57f, 1f), new Vector2(0, 10), new Vector2(500, 25));

        GameObject winStatusBox = CreateImageObject("StatusFrame", winCard.transform, winStatusFrame, new Vector2(448, 42), new Vector2(0, -45), preserveAspect: false);
        CreateText(winStatusBox.transform, "Label", "DIAMOND TERKUMPUL", bahnschrift, 12, FontStyle.Bold, new Color(0.49f, 0.55f, 0.51f, 1f), new Vector2(-115, 0), new Vector2(190, 30), TextAnchor.MiddleLeft);
        Text winDiamondCountText = CreateText(winStatusBox.transform, "Value", "2 / 2", bahnschrift, 18, FontStyle.Bold, new Color(0.43f, 0.91f, 0.82f, 1f), new Vector2(165, 0), new Vector2(90, 30), TextAnchor.MiddleRight);

        GameObject nextBtnObj = CreateButton(winCard.transform, "NextLevelButton", winNextLevelBtn, new Vector2(448, 69), new Vector2(0, -115));
        GameObject winRestartBtnObj = CreateButton(winCard.transform, "RestartButton", winRestartBtn, new Vector2(216, 61), new Vector2(-116, -185));
        GameObject winMenuBtnObj = CreateButton(winCard.transform, "MainMenuButton", winMainMenuBtn, new Vector2(216, 61), new Vector2(116, -185));

        CreateText(winCard.transform, "FooterText", "Tetap senyap. Jangan tinggalkan jejak.", bahnschrift, 11, FontStyle.Normal, new Color(0.38f, 0.44f, 0.40f, 1f), new Vector2(0, -245), new Vector2(500, 24));

        // --- 2. LOSE PANEL ---
        GameObject losePanelObj = CreateUIObject("LosePanel", canvasObj.transform);
        StretchFull(losePanelObj.GetComponent<RectTransform>());
        Image loseOverlay = losePanelObj.AddComponent<Image>();
        loseOverlay.color = new Color(0f, 0f, 0f, 0.75f);

        GameObject loseCard = CreateImageObject("LoseCard", losePanelObj.transform, losePanelBg, new Vector2(576, 624), Vector2.zero, preserveAspect: true);

        CreateText(loseCard.transform, "HeaderSubtitle", "MISI TERHENTI", bahnschrift, 14, FontStyle.Bold, new Color(0.83f, 0.58f, 0.50f, 1f), new Vector2(0, 235), new Vector2(400, 30));

        GameObject loseBadgeObj = CreateImageObject("BadgeFrame", loseCard.transform, loseBadge, new Vector2(412, 124), new Vector2(0, 160), preserveAspect: true);
        GameObject loseHelmetObj = CreateImageObject("HelmetIcon", loseBadgeObj.transform, loseHelmetIcon, new Vector2(82, 77), Vector2.zero, preserveAspect: true);
        if (loseAlertIcon != null)
            CreateImageObject("AlertBadge", loseHelmetObj.transform, loseAlertIcon, new Vector2(26, 26), new Vector2(30, -24), preserveAspect: true);

        CreateText(loseCard.transform, "TitleText", "TERTANGKAP!", rockwell, 38, FontStyle.Bold, new Color(0.96f, 0.94f, 0.86f, 1f), new Vector2(0, 75), new Vector2(500, 50));
        CreateText(loseCard.transform, "SubtitleText", "HP kamu habis.", bahnschrift, 16, FontStyle.Bold, new Color(0.93f, 0.91f, 0.82f, 1f), new Vector2(0, 35), new Vector2(500, 30));
        CreateText(loseCard.transform, "DescText", "Penjaga menemukanmu. Susun strategi baru.", bahnschrift, 13, FontStyle.Normal, new Color(0.56f, 0.62f, 0.57f, 1f), new Vector2(0, 10), new Vector2(500, 25));

        GameObject loseStatusBox = CreateImageObject("StatusFrame", loseCard.transform, loseStatusFrame, new Vector2(448, 42), new Vector2(0, -45), preserveAspect: false);
        CreateText(loseStatusBox.transform, "Label", "STATUS MISI", bahnschrift, 12, FontStyle.Bold, new Color(0.56f, 0.49f, 0.48f, 1f), new Vector2(-145, 0), new Vector2(130, 30), TextAnchor.MiddleLeft);
        Text loseStatusValueText = CreateText(loseStatusBox.transform, "Value", "HP HABIS", bahnschrift, 16, FontStyle.Bold, new Color(0.88f, 0.46f, 0.38f, 1f), new Vector2(145, 0), new Vector2(130, 30), TextAnchor.MiddleRight);

        GameObject loseRestartBtnObj = CreateButton(loseCard.transform, "RestartButton", loseRestartBtn, new Vector2(448, 69), new Vector2(0, -115));
        GameObject loseMenuBtnObj = CreateButton(loseCard.transform, "MainMenuButton", loseMainMenuBtn, new Vector2(448, 61), new Vector2(0, -185));

        CreateText(loseCard.transform, "FooterText", "Coba rute lain. Tetap dalam bayangan.", bahnschrift, 11, FontStyle.Normal, new Color(0.38f, 0.44f, 0.40f, 1f), new Vector2(0, -245), new Vector2(500, 24));

        winPanelObj.SetActive(false);
        losePanelObj.SetActive(false);

        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        if (gm != null)
        {
            gm.nextLevelSceneName = nextLevelName;
            gm.winPanel = winPanelObj;
            gm.losePanel = losePanelObj;
            gm.winDiamondCountText = winDiamondCountText;
            gm.winSubtitleText = winSubText;
            gm.winNextLevelButton = nextBtnObj.GetComponent<Button>();
            gm.winRestartButton = winRestartBtnObj.GetComponent<Button>();
            gm.winMainMenuButton = winMenuBtnObj.GetComponent<Button>();
            gm.loseStatusText = loseStatusValueText;
            gm.loseRestartButton = loseRestartBtnObj.GetComponent<Button>();
            gm.loseMainMenuButton = loseMenuBtnObj.GetComponent<Button>();

            SetPersistentButtonListener(gm.winNextLevelButton, gm.LoadNextLevel);
            SetPersistentButtonListener(gm.winRestartButton, gm.RestartLevel);
            SetPersistentButtonListener(gm.winMainMenuButton, gm.LoadMainMenu);
            SetPersistentButtonListener(gm.loseRestartButton, gm.RestartLevel);
            SetPersistentButtonListener(gm.loseMainMenuButton, gm.LoadMainMenu);

            EditorUtility.SetDirty(gm);
        }

        EnsureAudioManagerInCurrentScene();

        EditorUtility.SetDirty(canvasObj);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[UIAndMenuBuilder] Win & Lose panels sukses dipasang di {scenePath}: Saved={saved}");
        return saved;
    }

    // ==========================================
    // HELPER METHODS
    // ==========================================
    private static void EnsureAudioManagerInCurrentScene()
    {
        AudioManager am = Object.FindFirstObjectByType<AudioManager>();
        if (am == null)
        {
            GameObject amObj = new GameObject("AudioManager");
            am = amObj.AddComponent<AudioManager>();
        }

        am.bgmMainMenu = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/bgm_mainmenu.wav");
        am.bgmInGame = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/bgm_ingame.wav");
        am.bgmDungeon = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/bgm_dungeon.wav");
        am.sfxStep = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_step.wav");
        am.sfxDash = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_dash.wav");
        am.sfxStealthKill = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_stealth_kill.wav");
        am.sfxEnemyAlert = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_enemy_alert.wav");
        am.sfxEnemyShoot = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_enemy_shoot.wav");
        am.sfxBulletImpact = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_bullet_impact.wav");
        am.sfxPlayerHit = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_player_hit.wav");
        am.sfxDiamondPickup = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_diamond_pickup.wav");
        am.sfxWin = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_win.wav");
        am.sfxLose = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_lose.wav");
        am.sfxUiClick = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_ui_click.wav");

        EditorUtility.SetDirty(am);
    }
    private static void SetPersistentButtonListener(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        while (btn.onClick.GetPersistentEventCount() > 0)
        {
            UnityEventTools.RemovePersistentListener(btn.onClick, 0);
        }
        UnityEventTools.AddPersistentListener(btn.onClick, action);
        EditorUtility.SetDirty(btn);
    }

    private static void SetPersistentSliderListener(Slider slider, UnityEngine.Events.UnityAction<float> action)
    {
        if (slider == null) return;
        while (slider.onValueChanged.GetPersistentEventCount() > 0)
        {
            UnityEventTools.RemovePersistentListener(slider.onValueChanged, 0);
        }
        UnityEventTools.AddPersistentListener(slider.onValueChanged, action);
        EditorUtility.SetDirty(slider);
    }
    private static void DestroyRootObjectsStartingWith(string prefix)
    {
        Scene s = SceneManager.GetActiveScene();
        GameObject[] roots = s.GetRootGameObjects();
        foreach (GameObject go in roots)
        {
            if (go.name.StartsWith(prefix))
                Object.DestroyImmediate(go);
        }
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI") != -1 ? LayerMask.NameToLayer("UI") : 5;
        go.AddComponent<RectTransform>();
        return go;
    }

    private static GameObject CreateImageObject(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 pos, bool preserveAspect)
    {
        GameObject go = CreateUIObject(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = preserveAspect;
        img.color = Color.white;
        img.raycastTarget = false;
        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
    }

    private static Text CreateText(Transform parent, string name, string content, Font font, int size, FontStyle style, Color color, Vector2 pos, Vector2 sizeDelta, TextAnchor align = TextAnchor.MiddleCenter)
    {
        GameObject go = CreateUIObject(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = sizeDelta;
        rt.anchoredPosition = pos;

        Text txt = go.AddComponent<Text>();
        txt.text = content;
        txt.font = font != null ? font : (Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf"));
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = align;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private static GameObject CreateButton(Transform parent, string name, Sprite sprite, Vector2 size, Vector2 pos)
    {
        GameObject go = CreateUIObject(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = Color.white;
        img.raycastTarget = true;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        btn.colors = cb;

        return go;
    }

    private static Font LoadFont(string fileName)
    {
        Font f = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + fileName);
        if (f == null && Directory.Exists(FontDir))
        {
            string[] found = Directory.GetFiles(FontDir, "*" + Path.GetFileNameWithoutExtension(fileName) + "*.*");
            if (found.Length > 0)
                f = AssetDatabase.LoadAssetAtPath<Font>(found[0].Replace('\\', '/'));
        }
        if (f == null)
        {
            f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        return f;
    }

    private static Sprite LoadSpriteExact(string assetPath)
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (s == null)
            Debug.LogWarning("[UIAndMenuBuilder] Sprite tidak ditemukan di path: " + assetPath);
        return s;
    }

    private static Sprite LoadSpriteByPattern(string dir, string pattern)
    {
        if (!Directory.Exists(dir)) return null;
        string[] files = Directory.GetFiles(dir, pattern);
        if (files.Length > 0)
        {
            string path = files[0].Replace('\\', '/');
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }
}
#endif
