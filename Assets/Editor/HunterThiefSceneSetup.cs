#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

[InitializeOnLoad]
public static class HunterThiefSceneSetup
{
    private const string TilemapUpgradePrefKey = "HunterThief_TilemapUpgrade_v3";
    private const string BalancePrefKey = "HunterThief_BalanceTuning_v5";
    private const string EnemyPrefabsPrefKey = "HunterThief_EnemyPrefabs_v6";
    private const string Level2SetupPrefKey = "HunterThief_Level2Setup_v8";

    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    private const string Level1ScenePath = "Assets/Scenes/In_Game_lvl_1.unity";
    private const string Level2ScenePath = "Assets/Scenes/In_Game_lvl_2.unity";
    private const string URP2DTemplatePath = "Assets/Settings/Scenes/URP2DSceneTemplate.unity";

    private const string PlaceholderDir = "Assets/Asset/Placeholder";
    private const string TileDir = "Assets/Asset/Placeholder/TileMap Placeholder";
    private const string Group4AtlasPath = PlaceholderDir + "/Group 4 (1).png";

    private static string PlayerSpritePath => FindFirstPng("Assets/Asset/Player", "*.png");
    private static string EnemyPistolSpritePath => FindFirstPng("Assets/Asset/Enemy", "*Pistol*.png");
    private static string EnemyRifleSpritePath => FindFirstPng("Assets/Asset/Enemy", "*Senapan*.png", "*Rifle*.png");

    private static string FindFirstPng(string dir, params string[] patterns)
    {
        if (!System.IO.Directory.Exists(dir))
            return null;
        foreach (string pattern in patterns)
        {
            string[] files = System.IO.Directory.GetFiles(dir, pattern);
            if (files != null && files.Length > 0)
                return files[0].Replace('\\', '/');
        }
        return null;
    }

    private const string PistolBulletPrefabPath = "Assets/Prefabs/Bullet_Pistol.prefab";
    private const string RifleBulletPrefabPath = "Assets/Prefabs/Bullet_Rifle.prefab";
    private const string PistolEnemyPrefabPath = "Assets/Prefabs/Enemy_Pistol.prefab";
    private const string RifleEnemyPrefabPath = "Assets/Prefabs/Enemy_Rifle.prefab";

    static HunterThiefSceneSetup()
    {
        EditorApplication.delayCall += TryAutoSetupOnce;
    }

    private static void TryAutoSetupOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (!EditorPrefs.GetBool(Level2SetupPrefKey, false))
        {
            if (SetupLevel1RenameAndBuildLevel2Internal())
            {
                EditorPrefs.SetBool(TilemapUpgradePrefKey, true);
                EditorPrefs.SetBool(BalancePrefKey, true);
                EditorPrefs.SetBool(EnemyPrefabsPrefKey, true);
                EditorPrefs.SetBool(Level2SetupPrefKey, true);
            }
            return;
        }
    }

    [MenuItem("Tools/Hunter Thief/Setup Level 1 Rename & Build Level 2")]
    public static void SetupLevel1RenameAndBuildLevel2()
    {
        if (SetupLevel1RenameAndBuildLevel2Internal())
        {
            EditorPrefs.SetBool(Level2SetupPrefKey, true);
        }
    }

    [MenuItem("Tools/Hunter Thief/Build Level 2 (In_Game_lvl_2)")]
    public static void BuildLevel2Scene()
    {
        if (BuildLevel2SceneInternal())
        {
            UpdateBuildSettingsScenes();
        }
    }

    private static bool SetupLevel1RenameAndBuildLevel2Internal()
    {
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.Refresh();

        // 1. Rename SampleScene.unity -> In_Game_lvl_1.unity tanpa mengubah isi Level 1
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SampleScenePath) != null
            && AssetDatabase.LoadAssetAtPath<SceneAsset>(Level1ScenePath) == null)
        {
            string err = AssetDatabase.RenameAsset(SampleScenePath, "In_Game_lvl_1");
            if (!string.IsNullOrEmpty(err))
            {
                Debug.LogError("[HunterThiefSceneSetup] Gagal rename SampleScene ke In_Game_lvl_1: " + err);
                return false;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HunterThiefSceneSetup] SampleScene berhasil di-rename menjadi In_Game_lvl_1.unity!");
        }

        // 2. Bangun scene Level 2 (In_Game_lvl_2.unity)
        if (!BuildLevel2SceneInternal())
            return false;

        // 3. Daftarkan In_Game_lvl_1 & In_Game_lvl_2 ke Build Settings
        UpdateBuildSettingsScenes();
        return true;
    }

    private static void UpdateBuildSettingsScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Level1ScenePath) != null)
            scenes.Add(new EditorBuildSettingsScene(Level1ScenePath, true));
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Level2ScenePath) != null)
            scenes.Add(new EditorBuildSettingsScene(Level2ScenePath, true));

        // Pertahankan scene lain yang mungkin sudah ditambahkan user (selain SampleScene lama)
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path == SampleScenePath || existing.path == Level1ScenePath || existing.path == Level2ScenePath)
                continue;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(existing.path) != null)
                scenes.Add(existing);
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static bool BuildLevel2SceneInternal()
    {
        AssetDatabase.Refresh();

        EnsureCharacterImportSettings(PlayerSpritePath, 175f);
        EnsureCharacterImportSettings(EnemyPistolSpritePath, 175f);
        EnsureCharacterImportSettings(EnemyRifleSpritePath, 175f);
        EnsureSpriteImportSettings(PlaceholderDir + "/SolidSquare.png", 64f);
        EnsureSpriteImportSettings(PlaceholderDir + "/AlertIcon.png", 128f);
        AssetDatabase.Refresh();

        Sprite playerSprite = LoadFirstSprite(PlayerSpritePath);
        Sprite enemyPistolSprite = LoadFirstSprite(EnemyPistolSpritePath);
        Sprite enemyRifleSprite = LoadFirstSprite(EnemyRifleSpritePath);

        Dictionary<string, Sprite> group4Sprites = LoadAtlasSpritesByName(Group4AtlasPath);
        Sprite diamondSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_21");
        Sprite pistolBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_22");
        Sprite rifleBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_23");

        Sprite solidSquare = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderDir + "/SolidSquare.png");
        Sprite alertSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderDir + "/AlertIcon.png");

        TileBase[] brick9 = new TileBase[9];
        brick9[0] = LoadTile("Group 4 (1)_0.asset");
        brick9[1] = LoadTile("Group 4 (1)_1.asset");
        brick9[2] = LoadTile("Group 4 (1)_2.asset");
        brick9[3] = LoadTile("Group 4 (1)_8.asset");
        brick9[4] = LoadTile("Group 4 (1)_9.asset");
        brick9[5] = LoadTile("Group 4 (1)_10.asset");
        brick9[6] = LoadTile("Group 4 (1)_16.asset");
        brick9[7] = LoadTile("Group 4 (1)_17.asset");
        brick9[8] = LoadTile("Group 4 (1)_18.asset");

        TileBase doorTopTile = LoadTile("Group 4 (1)_3.asset");
        TileBase[] stoneFloor =
        {
            LoadTile("Group 4 (1)_4.asset"),
            LoadTile("Group 4 (1)_5.asset"),
            LoadTile("Group 4 (1)_12.asset"),
            LoadTile("Group 4 (1)_13.asset")
        };
        TileBase[] woodFloor =
        {
            LoadTile("Group 4 (1)_6.asset"),
            LoadTile("Group 4 (1)_7.asset"),
            LoadTile("Group 4 (1)_14.asset"),
            LoadTile("Group 4 (1)_15.asset")
        };
        TileBase crateTile = LoadTile("Group 4 (1)_19.asset");
        TileBase crateDamagedTile = LoadTile("Group 4 (1)_20.asset");
        TileBase longBoxLeftTile = LoadTile("Group 4 Box Persegi Panjang kiri.asset");
        TileBase longBoxRightTile = LoadTile("Group 4 Box Persegi Panjang kanan.asset");

        if (playerSprite == null || brick9[4] == null || crateTile == null)
        {
            Debug.LogError("[HunterThiefSceneSetup] Asset sprite/tile belum lengkap untuk membangun Level 2.");
            return false;
        }

        int obstacleLayerIdx = EnsureLayer("Obstacle", 6);
        int enemyLayerIdx = EnsureLayer("Enemy", 7);
        int floorLayerIdx = EnsureLayer("Floor", 8);
        int playerLayerIdx = EnsureLayer("Player", 9);

        LayerMask obstacleMask = 1 << obstacleLayerIdx;
        LayerMask enemyMask = 1 << enemyLayerIdx;
        LayerMask floorMask = 1 << floorLayerIdx;
        LayerMask playerMask = 1 << playerLayerIdx;

        // Pakai Prefab Enemy yang sudah ada (jangan menimpa perubahan user seperti maxHP Rifle!)
        GameObject pistolEnemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PistolEnemyPrefabPath);
        GameObject rifleEnemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RifleEnemyPrefabPath);
        if (pistolEnemyPrefab == null || rifleEnemyPrefab == null)
        {
            GameObject pistolBulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PistolBulletPrefabPath)
                ?? CreateOrUpdateBulletPrefab(PistolBulletPrefabPath, "Bullet_Pistol", pistolBulletSprite, 0.65f, obstacleMask);
            GameObject rifleBulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RifleBulletPrefabPath)
                ?? CreateOrUpdateBulletPrefab(RifleBulletPrefabPath, "Bullet_Rifle", rifleBulletSprite, 0.72f, obstacleMask);

            if (pistolEnemyPrefab == null)
                pistolEnemyPrefab = CreateOrUpdateEnemyPrefab(PistolEnemyPrefabPath, "Enemy_Pistol", EnemyController.EnemyType.Pistol, enemyPistolSprite, alertSprite, pistolBulletPrefab, obstacleMask, playerMask, enemyLayerIdx);
            if (rifleEnemyPrefab == null)
                rifleEnemyPrefab = CreateOrUpdateEnemyPrefab(RifleEnemyPrefabPath, "Enemy_Rifle", EnemyController.EnemyType.Rifle, enemyRifleSprite, alertSprite, rifleBulletPrefab, obstacleMask, playerMask, enemyLayerIdx);
        }

        // Buat / buka scene baru dari URP2DSceneTemplate agar Main Camera & Global Light 2D siap pakai
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Level2ScenePath) != null)
            AssetDatabase.DeleteAsset(Level2ScenePath);

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(URP2DTemplatePath) != null)
        {
            AssetDatabase.CopyAsset(URP2DTemplatePath, Level2ScenePath);
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
        }
        else
        {
            Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(newScene, Level2ScenePath);
        }

        // 1. ENVIRONMENT LEVEL 2 (Map lebih lebar: 20x22, X: -10..+9, Y: -11..+10)
        GameObject environmentRoot = new GameObject("Environment");
        Grid grid = environmentRoot.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 0f);
        grid.cellLayout = GridLayout.CellLayout.Rectangle;

        Tilemap floorMap = CreateTilemapLayer("FloorTilemap", environmentRoot.transform, -5, floorLayerIdx, isTriggerCollider: true);
        Tilemap wallMap = CreateTilemapLayer("WallTilemap", environmentRoot.transform, 1, obstacleLayerIdx, isTriggerCollider: false);
        Tilemap boxMap = CreateTilemapLayer("BoxTilemap", environmentRoot.transform, 2, obstacleLayerIdx, isTriggerCollider: false);
        Tilemap doorMap = CreateTilemapLayer("DoorTilemap", environmentRoot.transform, 2, obstacleLayerIdx, isTriggerCollider: false);

        // Floor: Sayap kiri Wood Plank (X: -9..-4), tengah & kanan Stone Concrete (X: -3..+8),
        // ditambah karpet kayu VIP di area brankas Rifle atas (X: -2..+2, Y: 6..9)
        for (int x = -9; x <= 8; x++)
        {
            for (int y = -10; y <= 9; y++)
            {
                int px = Mathf.Abs(x) & 1;
                int py = Mathf.Abs(y) & 1;
                int idx = (py == 1 ? 0 : 2) + px;

                bool isWoodZone = x <= -4 || (x >= -2 && x <= 2 && y >= 6 && y <= 9);
                TileBase tile = isWoodZone ? woodFloor[idx] : stoneFloor[idx];
                floorMap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        // Wall Cells (Perimeter + Sekat Ruangan + 4 Pilar Cover 2x2 bergaya Level 1)
        HashSet<Vector2Int> wallCells = new HashSet<Vector2Int>();

        for (int x = -10; x <= 9; x++)
        {
            wallCells.Add(new Vector2Int(x, 10));
            if (x == 0)
                doorMap.SetTile(new Vector3Int(0, -11, 0), doorTopTile);
            else
                wallCells.Add(new Vector2Int(x, -11));
        }

        for (int y = -10; y <= 9; y++)
        {
            wallCells.Add(new Vector2Int(-10, y));
            wallCells.Add(new Vector2Int(9, y));
        }

        // Tembok L kiri-bawah (jalur menyelinap kiri di X=-9..-8)
        for (int y = -7; y <= -4; y++)
            wallCells.Add(new Vector2Int(-4, y));
        for (int x = -7; x <= -5; x++)
            wallCells.Add(new Vector2Int(x, -7));

        // Tembok L kanan-bawah (jalur menyelinap kanan di X=+7..+8)
        for (int y = -7; y <= -4; y++)
            wallCells.Add(new Vector2Int(3, y));
        for (int x = 4; x <= 6; x++)
            wallCells.Add(new Vector2Int(x, -7));

        // Sekat ruangan atas kiri & kanan (pintu samping di Y=5 agar bisa flanking Rifle!)
        for (int y = 1; y <= 4; y++)
        {
            wallCells.Add(new Vector2Int(-4, y));
            wallCells.Add(new Vector2Int(4, y));
        }
        for (int y = 6; y <= 9; y++)
        {
            wallCells.Add(new Vector2Int(-4, y));
            wallCells.Add(new Vector2Int(4, y));
        }

        // 4 Pilar Cover 2x2 untuk membantu Player sembunyi & ambush (mengikuti gaya Level 1!)
        AddWallPillar2x2(wallCells, -1, -5); // Pilar Atrium Bawah-Tengah
        AddWallPillar2x2(wallCells, -7, 0);  // Pilar Sayap Kayu Kiri
        AddWallPillar2x2(wallCells, 5, -2);  // Pilar Sayap Kanan
        AddWallPillar2x2(wallCells, -1, 2);  // Pilar Tengah sebelum Ruangan Rifle

        PaintWallTilesWithAutoEdge(wallMap, wallCells, brick9);

        // Box Cover 1x1 & 2x1
        // Area pintu masuk
        PaintLongBox2x1(boxMap, -9, -10, longBoxLeftTile, longBoxRightTile);
        PaintLongBox2x1(boxMap, 7, -10, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(-3, -9, 0), crateTile);
        boxMap.SetTile(new Vector3Int(3, -9, 0), crateDamagedTile);

        // Area tengah bawah
        boxMap.SetTile(new Vector3Int(-3, -2, 0), crateTile);
        boxMap.SetTile(new Vector3Int(2, -2, 0), crateDamagedTile);

        // Sayap kayu kiri
        PaintLongBox2x1(boxMap, -9, -4, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(-9, 3, 0), crateTile);
        PaintLongBox2x1(boxMap, -7, 5, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(-5, 8, 0), crateDamagedTile);

        // Sayap kanan
        PaintLongBox2x1(boxMap, 7, -5, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(8, 0, 0), crateTile);
        PaintLongBox2x1(boxMap, 6, 4, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(8, 7, 0), crateDamagedTile);

        // Ruangan atas Rifle (cover kotak untuk menyelinap)
        boxMap.SetTile(new Vector3Int(-2, 6, 0), crateTile);
        boxMap.SetTile(new Vector3Int(2, 6, 0), crateTile);
        boxMap.SetTile(new Vector3Int(-3, 9, 0), crateDamagedTile);
        boxMap.SetTile(new Vector3Int(3, 9, 0), crateDamagedTile);

        floorMap.RefreshAllTiles();
        wallMap.RefreshAllTiles();
        boxMap.RefreshAllTiles();
        doorMap.RefreshAllTiles();

        EditorUtility.SetDirty(floorMap);
        EditorUtility.SetDirty(wallMap);
        EditorUtility.SetDirty(boxMap);
        EditorUtility.SetDirty(doorMap);
        EditorUtility.SetDirty(floorMap.gameObject);
        EditorUtility.SetDirty(wallMap.gameObject);
        EditorUtility.SetDirty(boxMap.gameObject);
        EditorUtility.SetDirty(doorMap.gameObject);
        EditorUtility.SetDirty(environmentRoot);

        // 2. OBJECTIVES (3 Diamond di posisi menantang)
        GameObject objectivesRoot = new GameObject("Objectives");
        objectivesRoot.transform.SetParent(environmentRoot.transform);
        CreateDiamond("Goal_Diamond_1", objectivesRoot.transform, diamondSprite, CellCenter(-8, 8)); // Brankas Kayu Kiri Atas
        CreateDiamond("Goal_Diamond_2", objectivesRoot.transform, diamondSprite, CellCenter(7, 6));  // Sayap Kanan Atas
        CreateDiamond("Goal_Diamond_3", objectivesRoot.transform, diamondSprite, CellCenter(0, 8));  // Brankas Utama (dijaga Rifle)

        // 3. PLAYER (Spawn depan pintu masuk dengan tuning yang sama seperti Level 1)
        GameObject playerObj = new GameObject("Player");
        playerObj.tag = "Player";
        playerObj.layer = playerLayerIdx;
        playerObj.transform.position = CellCenter(0, -10);
        playerObj.transform.localScale = Vector3.one;

        SpriteRenderer playerSr = playerObj.AddComponent<SpriteRenderer>();
        playerSr.sprite = playerSprite;
        playerSr.color = Color.white;
        playerSr.sortingOrder = 5;

        Rigidbody2D playerRb = playerObj.AddComponent<Rigidbody2D>();
        playerRb.bodyType = RigidbodyType2D.Kinematic;
        playerRb.gravityScale = 0f;
        playerRb.freezeRotation = true;

        CircleCollider2D playerCol = playerObj.AddComponent<CircleCollider2D>();
        playerCol.radius = 0.36f;

        PlayerCombat playerCombat = playerObj.AddComponent<PlayerCombat>();
        playerCombat.bodyRenderer = playerSr;
        playerCombat.normalColor = Color.white;
        playerCombat.attackRange = 1f;

        PlayerMovement playerMovement = playerObj.AddComponent<PlayerMovement>();
        playerMovement.moveSpeed = 5f;
        playerMovement.maxStepsPerMove = 3;
        playerMovement.dashMaxBlocks = 2;
        playerMovement.dashDirectRange = 2.6f;
        playerMovement.obstacleLayer = obstacleMask;
        playerMovement.enemyLayer = enemyMask;
        playerMovement.floorLayer = floorMask;
        playerMovement.tileHighlightSprite = solidSquare;
        playerMovement.gridOrigin = Vector2.zero;

        // 4. PATROL WAYPOINTS (4 Enemy: 3 Pistol + 1 Rifle via GameManager Prefab Spawner)
        GameObject waypointsRoot = new GameObject("PatrolWaypoints");
        GameObject enemiesContainer = new GameObject("Enemies");

        // Enemy Pistol 1: mengelilingi pilar 2x2 atrium bawah-tengah
        GameObject p1Folder = new GameObject("Enemy_Pistol_1_WPs");
        p1Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] pistol1Wps = CreateWaypoints(
            p1Folder.transform, "E_Pistol1_WP",
            CellCenter(-2, -6), CellCenter(1, -6), CellCenter(1, -3), CellCenter(-2, -3)
        );

        // Enemy Pistol 2: menjaga sayap kayu kiri & Diamond 1
        GameObject p2Folder = new GameObject("Enemy_Pistol_2_WPs");
        p2Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] pistol2Wps = CreateWaypoints(
            p2Folder.transform, "E_Pistol2_WP",
            CellCenter(-8, 2), CellCenter(-5, 2), CellCenter(-5, 6), CellCenter(-8, 6)
        );

        // Enemy Pistol 3: mengelilingi pilar 2x2 sayap kanan & menjaga akses Diamond 2
        GameObject p3Folder = new GameObject("Enemy_Pistol_3_WPs");
        p3Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] pistol3Wps = CreateWaypoints(
            p3Folder.transform, "E_Pistol3_WP",
            CellCenter(4, -3), CellCenter(7, -3), CellCenter(7, 0), CellCenter(4, 0)
        );

        // Enemy Rifle 1 (hanya 1!): menjaga brankas tengah-atas & Diamond 3
        GameObject r1Folder = new GameObject("Enemy_Rifle_1_WPs");
        r1Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] rifle1Wps = CreateWaypoints(
            r1Folder.transform, "E_Rifle1_WP",
            CellCenter(-3, 5), CellCenter(3, 5), CellCenter(3, 7), CellCenter(-3, 7)
        );

        // 5. MAIN CAMERA FOLLOW (Bounds disesuaikan untuk map 20x22)
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0.5f, -5.5f, -10f);
            cam.orthographic = true;
            cam.orthographicSize = 6.2f;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);

            CameraFollow camFollow = cam.GetComponent<CameraFollow>();
            if (camFollow == null)
                camFollow = cam.gameObject.AddComponent<CameraFollow>();
            camFollow.target = playerObj.transform;
            camFollow.smoothSpeed = 6f;
            camFollow.clampToBounds = true;
            camFollow.minBounds = new Vector2(-6.0f, -6.0f);
            camFollow.maxBounds = new Vector2(6.0f, 6.0f);
        }

        // 6. UI HUD & GAME MANAGER
        GameManager gm = CreateHUDAndGameManager("Diamond: 0 / 3");
        gm.pistolEnemyPrefab = pistolEnemyPrefab;
        gm.rifleEnemyPrefab = rifleEnemyPrefab;
        gm.spawnedEnemiesContainer = enemiesContainer.transform;
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Pistol_1",
            enemyType = EnemyController.EnemyType.Pistol,
            patrolWaypoints = pistol1Wps,
            loopPatrol = true
        });
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Pistol_2",
            enemyType = EnemyController.EnemyType.Pistol,
            patrolWaypoints = pistol2Wps,
            loopPatrol = true
        });
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Pistol_3",
            enemyType = EnemyController.EnemyType.Pistol,
            patrolWaypoints = pistol3Wps,
            loopPatrol = true
        });
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Rifle_1",
            enemyType = EnemyController.EnemyType.Rifle,
            patrolWaypoints = rifle1Wps,
            loopPatrol = true
        });

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene, Level2ScenePath);
        Debug.Log("[HunterThiefSceneSetup] Level 2 (In_Game_lvl_2.unity) berhasil dibuat: Map 20x22, 3 Diamond, 3 Pistol + 1 Rifle!");
        return true;
    }

    private static void AddWallPillar2x2(HashSet<Vector2Int> wallCells, int bottomLeftX, int bottomLeftY)
    {
        wallCells.Add(new Vector2Int(bottomLeftX, bottomLeftY));
        wallCells.Add(new Vector2Int(bottomLeftX + 1, bottomLeftY));
        wallCells.Add(new Vector2Int(bottomLeftX, bottomLeftY + 1));
        wallCells.Add(new Vector2Int(bottomLeftX + 1, bottomLeftY + 1));
    }

    [MenuItem("Tools/Hunter Thief/Convert Enemies To Prefabs & GameManager")]
    public static void ConvertEnemiesMenuItem()
    {
        ConvertSceneEnemiesToPrefabsAndGameManager();
    }

    private static bool ConvertSceneEnemiesToPrefabsAndGameManager()
    {
        AssetDatabase.Refresh();
        EnsureCharacterImportSettings(EnemyPistolSpritePath, 175f);
        EnsureCharacterImportSettings(EnemyRifleSpritePath, 175f);
        EnsureSpriteImportSettings(PlaceholderDir + "/AlertIcon.png", 128f);
        AssetDatabase.Refresh();

        Sprite enemyPistolSprite = LoadFirstSprite(EnemyPistolSpritePath);
        Sprite enemyRifleSprite = LoadFirstSprite(EnemyRifleSpritePath);
        Sprite alertSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderDir + "/AlertIcon.png");

        Dictionary<string, Sprite> group4Sprites = LoadAtlasSpritesByName(Group4AtlasPath);
        Sprite pistolBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_22");
        Sprite rifleBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_23");

        int obstacleLayerIdx = EnsureLayer("Obstacle", 6);
        int enemyLayerIdx = EnsureLayer("Enemy", 7);
        int playerLayerIdx = EnsureLayer("Player", 9);

        LayerMask obstacleMask = 1 << obstacleLayerIdx;
        LayerMask playerMask = 1 << playerLayerIdx;

        GameObject pistolBulletPrefab = CreateOrUpdateBulletPrefab(PistolBulletPrefabPath, "Bullet_Pistol", pistolBulletSprite, 0.65f, obstacleMask);
        GameObject rifleBulletPrefab = CreateOrUpdateBulletPrefab(RifleBulletPrefabPath, "Bullet_Rifle", rifleBulletSprite, 0.72f, obstacleMask);

        GameObject pistolPrefab = CreateOrUpdateEnemyPrefab(
            PistolEnemyPrefabPath,
            "Enemy_Pistol",
            EnemyController.EnemyType.Pistol,
            enemyPistolSprite,
            alertSprite,
            pistolBulletPrefab,
            obstacleMask,
            playerMask,
            enemyLayerIdx
        );
        GameObject riflePrefab = CreateOrUpdateEnemyPrefab(
            RifleEnemyPrefabPath,
            "Enemy_Rifle",
            EnemyController.EnemyType.Rifle,
            enemyRifleSprite,
            alertSprite,
            rifleBulletPrefab,
            obstacleMask,
            playerMask,
            enemyLayerIdx
        );

        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        if (gm == null)
            return false;

        Undo.RecordObject(gm, "Setup Enemy Prefabs & Spawner in GameManager");
        gm.pistolEnemyPrefab = pistolPrefab;
        gm.rifleEnemyPrefab = riflePrefab;

        GameObject enemiesContainer = GameObject.Find("Enemies");
        if (enemiesContainer == null)
            enemiesContainer = new GameObject("Enemies");
        gm.spawnedEnemiesContainer = enemiesContainer.transform;

        GameObject waypointsRoot = GameObject.Find("PatrolWaypoints");
        if (waypointsRoot == null)
            waypointsRoot = new GameObject("PatrolWaypoints");

        EnemyController[] sceneEnemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        if (sceneEnemies.Length > 0)
        {
            gm.enemySpawns.Clear();

            // Urutkan agar rapi berdasarkan nama
            System.Array.Sort(sceneEnemies, (a, b) => string.CompareOrdinal(a.name, b.name));

            foreach (EnemyController enemy in sceneEnemies)
            {
                GameObject wpFolder = new GameObject(enemy.name + "_WPs");
                wpFolder.transform.SetParent(waypointsRoot.transform);

                Transform[] wps = enemy.patrolWaypoints;
                if (wps != null)
                {
                    for (int i = 0; i < wps.Length; i++)
                    {
                        if (wps[i] != null)
                            wps[i].SetParent(wpFolder.transform);
                    }
                }

                gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
                {
                    enemyName = enemy.name,
                    enemyType = enemy.enemyType,
                    patrolWaypoints = wps,
                    loopPatrol = enemy.loopPatrol
                });

                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        EditorUtility.SetDirty(gm);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[HunterThiefSceneSetup] Enemy Prefabs (Enemy_Pistol & Enemy_Rifle) dibuat dan didaftarkan ke GameManager!");
        return true;
    }

    [MenuItem("Tools/Hunter Thief/Apply Enemy Pistol & Rifle Tuning")]
    public static void ApplyBalanceTuning()
    {
        ConvertSceneEnemiesToPrefabsAndGameManager();
    }

    [MenuItem("Tools/Hunter Thief/Build Prototype Scene")]
    public static void BuildPrototypeScene()
    {
        if (BuildPrototypeSceneInternal())
        {
            EditorPrefs.SetBool(TilemapUpgradePrefKey, true);
            EditorPrefs.SetBool(BalancePrefKey, true);
            EditorPrefs.SetBool(EnemyPrefabsPrefKey, true);
        }
    }

    private static bool BuildPrototypeSceneInternal()
    {
        AssetDatabase.Refresh();

        // Samakan PPU karakter agar muat rapi di tile 1x1 dengan localScale = (1, 1, 1)
        EnsureCharacterImportSettings(PlayerSpritePath, 175f);
        EnsureCharacterImportSettings(EnemyPistolSpritePath, 175f);
        EnsureCharacterImportSettings(EnemyRifleSpritePath, 175f);
        EnsureSpriteImportSettings(PlaceholderDir + "/SolidSquare.png", 64f);
        EnsureSpriteImportSettings(PlaceholderDir + "/AlertIcon.png", 128f);
        AssetDatabase.Refresh();

        Sprite playerSprite = LoadFirstSprite(PlayerSpritePath);
        Sprite enemyPistolSprite = LoadFirstSprite(EnemyPistolSpritePath);
        Sprite enemyRifleSprite = LoadFirstSprite(EnemyRifleSpritePath);

        Dictionary<string, Sprite> group4Sprites = LoadAtlasSpritesByName(Group4AtlasPath);
        Sprite diamondSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_21");
        Sprite pistolBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_22");
        Sprite rifleBulletSprite = GetAtlasSprite(group4Sprites, "Group 4 (1)_23");

        Sprite solidSquare = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderDir + "/SolidSquare.png");
        Sprite alertSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderDir + "/AlertIcon.png");

        // Load TileBase assets dari TileMap Placeholder
        TileBase[] brick9 = new TileBase[9];
        brick9[0] = LoadTile("Group 4 (1)_0.asset");
        brick9[1] = LoadTile("Group 4 (1)_1.asset");
        brick9[2] = LoadTile("Group 4 (1)_2.asset");
        brick9[3] = LoadTile("Group 4 (1)_8.asset");
        brick9[4] = LoadTile("Group 4 (1)_9.asset");
        brick9[5] = LoadTile("Group 4 (1)_10.asset");
        brick9[6] = LoadTile("Group 4 (1)_16.asset");
        brick9[7] = LoadTile("Group 4 (1)_17.asset");
        brick9[8] = LoadTile("Group 4 (1)_18.asset");

        TileBase doorTopTile = LoadTile("Group 4 (1)_3.asset");
        TileBase[] stoneFloor =
        {
            LoadTile("Group 4 (1)_4.asset"),
            LoadTile("Group 4 (1)_5.asset"),
            LoadTile("Group 4 (1)_12.asset"),
            LoadTile("Group 4 (1)_13.asset")
        };
        TileBase[] woodFloor =
        {
            LoadTile("Group 4 (1)_6.asset"),
            LoadTile("Group 4 (1)_7.asset"),
            LoadTile("Group 4 (1)_14.asset"),
            LoadTile("Group 4 (1)_15.asset")
        };
        TileBase crateTile = LoadTile("Group 4 (1)_19.asset");
        TileBase crateDamagedTile = LoadTile("Group 4 (1)_20.asset");
        TileBase longBoxLeftTile = LoadTile("Group 4 Box Persegi Panjang kiri.asset");
        TileBase longBoxRightTile = LoadTile("Group 4 Box Persegi Panjang kanan.asset");

        if (playerSprite == null || enemyPistolSprite == null || enemyRifleSprite == null || brick9[4] == null || crateTile == null)
        {
            Debug.LogError("[HunterThiefSceneSetup] Asset sprite/tile yang dibutuhkan belum lengkap. Pastikan Group 4 (1) & karakter ada di Assets/Asset/.");
            return false;
        }

        int obstacleLayerIdx = EnsureLayer("Obstacle", 6);
        int enemyLayerIdx = EnsureLayer("Enemy", 7);
        int floorLayerIdx = EnsureLayer("Floor", 8);
        int playerLayerIdx = EnsureLayer("Player", 9);

        LayerMask obstacleMask = 1 << obstacleLayerIdx;
        LayerMask enemyMask = 1 << enemyLayerIdx;
        LayerMask floorMask = 1 << floorLayerIdx;
        LayerMask playerMask = 1 << playerLayerIdx;

        // Bersihkan object lama jika rebuild
        DestroyAllWithName("Environment");
        DestroyAllWithName("Player");
        DestroyAllWithName("Enemies");
        DestroyAllWithName("Enemy_1");
        DestroyAllWithName("Enemy_2");
        DestroyAllWithName("Enemy_Pistol_1");
        DestroyAllWithName("Enemy_Pistol_2");
        DestroyAllWithName("Enemy_Rifle_1");
        DestroyAllWithName("PatrolWaypoints");
        DestroyAllWithName("GameManager");
        DestroyAllWithName("HUD_Canvas");

        // Buat Bullet & Enemy Prefabs (Pistol & Rifle)
        GameObject pistolBulletPrefab = CreateOrUpdateBulletPrefab(PistolBulletPrefabPath, "Bullet_Pistol", pistolBulletSprite, 0.65f, obstacleMask);
        GameObject rifleBulletPrefab = CreateOrUpdateBulletPrefab(RifleBulletPrefabPath, "Bullet_Rifle", rifleBulletSprite, 0.72f, obstacleMask);
        GameObject pistolEnemyPrefab = CreateOrUpdateEnemyPrefab(PistolEnemyPrefabPath, "Enemy_Pistol", EnemyController.EnemyType.Pistol, enemyPistolSprite, alertSprite, pistolBulletPrefab, obstacleMask, playerMask, enemyLayerIdx);
        GameObject rifleEnemyPrefab = CreateOrUpdateEnemyPrefab(RifleEnemyPrefabPath, "Enemy_Rifle", EnemyController.EnemyType.Rifle, enemyRifleSprite, alertSprite, rifleBulletPrefab, obstacleMask, playerMask, enemyLayerIdx);

        // 1. ENVIRONMENT (Grid + Tilemaps)
        GameObject environmentRoot = new GameObject("Environment");
        Grid grid = environmentRoot.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 0f);
        grid.cellLayout = GridLayout.CellLayout.Rectangle;

        Tilemap floorMap = CreateTilemapLayer("FloorTilemap", environmentRoot.transform, -5, floorLayerIdx, isTriggerCollider: true);
        Tilemap wallMap = CreateTilemapLayer("WallTilemap", environmentRoot.transform, 1, obstacleLayerIdx, isTriggerCollider: false);
        Tilemap boxMap = CreateTilemapLayer("BoxTilemap", environmentRoot.transform, 2, obstacleLayerIdx, isTriggerCollider: false);
        Tilemap doorMap = CreateTilemapLayer("DoorTilemap", environmentRoot.transform, 2, obstacleLayerIdx, isTriggerCollider: false);

        // Area Map 14x20 (X: -7..+6, Y: -10..+9), interior walkable X: -6..+5, Y: -9..+8
        // Lantai kiri Wood Plank (X: -6..-1), kanan Stone Concrete (X: 0..+5)
        for (int x = -6; x <= 5; x++)
        {
            for (int y = -9; y <= 8; y++)
            {
                int px = Mathf.Abs(x) & 1;
                int py = Mathf.Abs(y) & 1;
                // Y genap/ganjil disesuaikan ke pattern 2x2 (top: 0,1 | bottom: 2,3)
                int idx = (py == 1 ? 0 : 2) + px;
                TileBase tile = x < 0 ? woodFloor[idx] : stoneFloor[idx];
                floorMap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        // Kumpulkan semua sel Wall (Perimeter + Sekat Ruangan terinspirasi gambar referensi)
        HashSet<Vector2Int> wallCells = new HashSet<Vector2Int>();

        for (int x = -7; x <= 6; x++)
        {
            wallCells.Add(new Vector2Int(x, 9));
            if (x == 0)
            {
                // Pintu masuk di bawah (0, -10)
                doorMap.SetTile(new Vector3Int(0, -10, 0), doorTopTile);
            }
            else
            {
                wallCells.Add(new Vector2Int(x, -10));
            }
        }

        for (int y = -9; y <= 8; y++)
        {
            wallCells.Add(new Vector2Int(-7, y));
            wallCells.Add(new Vector2Int(6, y));
        }

        // Lower-left L-shaped wall
        for (int y = -6; y <= -3; y++)
            wallCells.Add(new Vector2Int(-2, y));
        for (int x = -5; x <= -3; x++)
            wallCells.Add(new Vector2Int(x, -6));

        // Upper-middle vertical divider wall (membagi ruangan kayu kiri & koridor batu kanan)
        for (int y = 1; y <= 8; y++)
            wallCells.Add(new Vector2Int(-2, y));

        PaintWallTilesWithAutoEdge(wallMap, wallCells, brick9);

        // Penataan Box 1x1 & Box Persegi Panjang 2x1 di BoxTilemap
        // Area bawah (dekat pintu masuk)
        PaintLongBox2x1(boxMap, -6, -9, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(5, -9, 0), crateTile);

        PaintLongBox2x1(boxMap, 1, -7, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(1, -6, 0), crateDamagedTile);
        boxMap.SetTile(new Vector3Int(3, -6, 0), crateTile);

        // Area tengah kanan (sepasang box cover)
        boxMap.SetTile(new Vector3Int(1, -1, 0), crateTile);
        boxMap.SetTile(new Vector3Int(4, -1, 0), crateDamagedTile);

        // Area ruangan kayu kiri
        PaintLongBox2x1(boxMap, -6, -2, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(-5, 2, 0), crateTile);
        boxMap.SetTile(new Vector3Int(-6, 5, 0), crateDamagedTile);
        PaintLongBox2x1(boxMap, -4, 6, longBoxLeftTile, longBoxRightTile);

        // Area koridor & ruangan batu kanan atas
        boxMap.SetTile(new Vector3Int(-1, 3, 0), crateTile);
        boxMap.SetTile(new Vector3Int(-1, 6, 0), crateDamagedTile);
        PaintLongBox2x1(boxMap, 4, 1, longBoxLeftTile, longBoxRightTile);
        boxMap.SetTile(new Vector3Int(3, 3, 0), crateTile);
        boxMap.SetTile(new Vector3Int(4, 6, 0), crateTile);

        // Refresh Tilemap colliders
        floorMap.RefreshAllTiles();
        wallMap.RefreshAllTiles();
        boxMap.RefreshAllTiles();
        doorMap.RefreshAllTiles();

        EditorUtility.SetDirty(floorMap);
        EditorUtility.SetDirty(wallMap);
        EditorUtility.SetDirty(boxMap);
        EditorUtility.SetDirty(doorMap);
        EditorUtility.SetDirty(floorMap.gameObject);
        EditorUtility.SetDirty(wallMap.gameObject);
        EditorUtility.SetDirty(boxMap.gameObject);
        EditorUtility.SetDirty(doorMap.gameObject);
        EditorUtility.SetDirty(environmentRoot);

        // 2. OBJECTIVES (2 Diamond di kiri atas & kanan atas)
        GameObject objectivesRoot = new GameObject("Objectives");
        objectivesRoot.transform.SetParent(environmentRoot.transform);
        CreateDiamond("Goal_Diamond_1", objectivesRoot.transform, diamondSprite, CellCenter(-5, 7));
        CreateDiamond("Goal_Diamond_2", objectivesRoot.transform, diamondSprite, CellCenter(5, 7));

        // 3. PLAYER (Spawn di (0, -9) depan pintu masuk)
        GameObject playerObj = new GameObject("Player");
        playerObj.tag = "Player";
        playerObj.layer = playerLayerIdx;
        playerObj.transform.position = CellCenter(0, -9);
        playerObj.transform.localScale = Vector3.one;

        SpriteRenderer playerSr = playerObj.AddComponent<SpriteRenderer>();
        playerSr.sprite = playerSprite;
        playerSr.color = Color.white;
        playerSr.sortingOrder = 5;

        Rigidbody2D playerRb = playerObj.AddComponent<Rigidbody2D>();
        playerRb.bodyType = RigidbodyType2D.Kinematic;
        playerRb.gravityScale = 0f;
        playerRb.freezeRotation = true;

        CircleCollider2D playerCol = playerObj.AddComponent<CircleCollider2D>();
        playerCol.radius = 0.36f;

        PlayerCombat playerCombat = playerObj.AddComponent<PlayerCombat>();
        playerCombat.bodyRenderer = playerSr;
        playerCombat.normalColor = Color.white;

        PlayerMovement playerMovement = playerObj.AddComponent<PlayerMovement>();
        playerMovement.obstacleLayer = obstacleMask;
        playerMovement.enemyLayer = enemyMask;
        playerMovement.floorLayer = floorMask;
        playerMovement.tileHighlightSprite = solidSquare;
        playerMovement.gridOrigin = Vector2.zero;

        // 4. PATROL WAYPOINTS (dikelompokkan rapi per Enemy, di-spawn lewat GameManager)
        GameObject waypointsRoot = new GameObject("PatrolWaypoints");
        GameObject enemiesContainer = new GameObject("Enemies");

        GameObject p1Folder = new GameObject("Enemy_Pistol_1_WPs");
        p1Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] pistol1Wps = CreateWaypoints(
            p1Folder.transform,
            "E_Pistol1_WP",
            CellCenter(2, -3),
            CellCenter(2, 1),
            CellCenter(0, 1),
            CellCenter(0, -3)
        );

        GameObject p2Folder = new GameObject("Enemy_Pistol_2_WPs");
        p2Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] pistol2Wps = CreateWaypoints(
            p2Folder.transform,
            "E_Pistol2_WP",
            CellCenter(-4, -1),
            CellCenter(-4, 4),
            CellCenter(-3, 4),
            CellCenter(-3, -1)
        );

        GameObject r1Folder = new GameObject("Enemy_Rifle_1_WPs");
        r1Folder.transform.SetParent(waypointsRoot.transform);
        Transform[] rifle1Wps = CreateWaypoints(
            r1Folder.transform,
            "E_Rifle1_WP",
            CellCenter(1, 5),
            CellCenter(5, 5),
            CellCenter(5, 7),
            CellCenter(1, 7)
        );

        // 5. MAIN CAMERA FOLLOW
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0.5f, -4.5f, -10f);
            cam.orthographic = true;
            cam.orthographicSize = 6.2f;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);

            CameraFollow camFollow = cam.GetComponent<CameraFollow>();
            if (camFollow == null)
                camFollow = cam.gameObject.AddComponent<CameraFollow>();
            camFollow.target = playerObj.transform;
            camFollow.smoothSpeed = 6f;
            camFollow.clampToBounds = true;
            camFollow.minBounds = new Vector2(-3.5f, -5.0f);
            camFollow.maxBounds = new Vector2(3.5f, 5.0f);
        }

        // 6. UI HUD & GAME MANAGER (Enemy di-spawn oleh GameManager dari Prefab)
        GameManager gm = CreateHUDAndGameManager();
        gm.pistolEnemyPrefab = pistolEnemyPrefab;
        gm.rifleEnemyPrefab = rifleEnemyPrefab;
        gm.spawnedEnemiesContainer = enemiesContainer.transform;
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Pistol_1",
            enemyType = EnemyController.EnemyType.Pistol,
            patrolWaypoints = pistol1Wps,
            loopPatrol = true
        });
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Pistol_2",
            enemyType = EnemyController.EnemyType.Pistol,
            patrolWaypoints = pistol2Wps,
            loopPatrol = true
        });
        gm.enemySpawns.Add(new GameManager.EnemySpawnEntry
        {
            enemyName = "Enemy_Rifle_1",
            enemyType = EnemyController.EnemyType.Rifle,
            patrolWaypoints = rifle1Wps,
            loopPatrol = true
        });

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[HunterThiefSceneSetup] Tilemap Environment, Player, Enemy Pistol & Rifle, dan Bullet sprites berhasil dipasang!");
        return true;
    }

    private static Vector3 CellCenter(int cellX, int cellY)
    {
        return new Vector3(cellX + 0.5f, cellY + 0.5f, 0f);
    }

    private static Tilemap CreateTilemapLayer(string name, Transform parent, int sortingOrder, int layerIdx, bool isTriggerCollider)
    {
        GameObject obj = new GameObject(name);
        obj.layer = layerIdx;
        obj.transform.SetParent(parent);
        obj.transform.localPosition = Vector3.zero;

        Tilemap map = obj.AddComponent<Tilemap>();
        TilemapRenderer tr = obj.AddComponent<TilemapRenderer>();
        tr.sortingOrder = sortingOrder;

        TilemapCollider2D col = obj.AddComponent<TilemapCollider2D>();
        col.isTrigger = isTriggerCollider;

        return map;
    }

    private static void PaintLongBox2x1(Tilemap boxMap, int leftCellX, int cellY, TileBase leftTile, TileBase rightTile)
    {
        boxMap.SetTile(new Vector3Int(leftCellX, cellY, 0), leftTile);
        boxMap.SetTile(new Vector3Int(leftCellX + 1, cellY, 0), rightTile);
    }

    private static void PaintWallTilesWithAutoEdge(Tilemap wallMap, HashSet<Vector2Int> wallCells, TileBase[] brick9)
    {
        foreach (Vector2Int cell in wallCells)
        {
            bool hasUp = wallCells.Contains(cell + Vector2Int.up);
            bool hasDown = wallCells.Contains(cell + Vector2Int.down);
            bool hasLeft = wallCells.Contains(cell + Vector2Int.left);
            bool hasRight = wallCells.Contains(cell + Vector2Int.right);

            int col = (!hasLeft && !hasRight) ? 1 : (!hasLeft ? 0 : (!hasRight ? 2 : 1));
            int row = (!hasUp && !hasDown) ? 1 : (!hasUp ? 0 : (!hasDown ? 2 : 1));

            wallMap.SetTile(new Vector3Int(cell.x, cell.y, 0), brick9[row * 3 + col]);
        }
    }

    private static void CreateDiamond(string name, Transform parent, Sprite diamondSprite, Vector3 worldPos)
    {
        GameObject diamondObj = new GameObject(name);
        diamondObj.transform.SetParent(parent);
        diamondObj.transform.position = worldPos;
        diamondObj.transform.localScale = Vector3.one * 0.85f;

        SpriteRenderer sr = diamondObj.AddComponent<SpriteRenderer>();
        sr.sprite = diamondSprite;
        sr.color = Color.white;
        sr.sortingOrder = 3;

        CircleCollider2D col = diamondObj.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.40f;

        diamondObj.AddComponent<DiamondGoal>();
    }

    private static GameObject CreateOrUpdateEnemyPrefab(
        string prefabPath,
        string enemyName,
        EnemyController.EnemyType enemyType,
        Sprite enemySprite,
        Sprite alertSprite,
        GameObject bulletPrefab,
        LayerMask obstacleMask,
        LayerMask playerMask,
        int enemyLayerIdx)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        GameObject temp = CreateEnemy(
            enemyName,
            enemyType,
            Vector3.zero,
            null,
            enemySprite,
            alertSprite,
            bulletPrefab,
            obstacleMask,
            playerMask,
            enemyLayerIdx
        );

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        return prefab;
    }

    private static GameObject CreateEnemy(
        string enemyName,
        EnemyController.EnemyType enemyType,
        Vector3 spawnPos,
        Transform[] waypoints,
        Sprite enemySprite,
        Sprite alertSprite,
        GameObject bulletPrefab,
        LayerMask obstacleMask,
        LayerMask playerMask,
        int enemyLayerIdx)
    {
        GameObject enemyObj = new GameObject(enemyName);
        enemyObj.layer = enemyLayerIdx;
        enemyObj.transform.position = spawnPos;
        enemyObj.transform.localScale = Vector3.one;

        SpriteRenderer sr = enemyObj.AddComponent<SpriteRenderer>();
        sr.sprite = enemySprite;
        sr.color = Color.white;
        sr.sortingOrder = 5;

        CircleCollider2D col = enemyObj.AddComponent<CircleCollider2D>();
        col.radius = 0.42f;

        // Senter / Flashlight Cone
        GameObject coneObj = new GameObject("FlashlightCone");
        coneObj.transform.SetParent(enemyObj.transform);
        coneObj.transform.localPosition = Vector3.zero;
        coneObj.transform.localRotation = Quaternion.identity;
        MeshFilter mf = coneObj.AddComponent<MeshFilter>();
        MeshRenderer mr = coneObj.AddComponent<MeshRenderer>();

        // Titik tembak di ujung senjata (+Y)
        GameObject firePointObj = new GameObject("FirePoint");
        firePointObj.transform.SetParent(enemyObj.transform);
        firePointObj.transform.localPosition = new Vector3(0f, 0.55f, 0f);

        // Indikator Kaget ("!")
        GameObject alertObj = new GameObject("AlertIndicator");
        alertObj.transform.SetParent(enemyObj.transform);
        alertObj.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        alertObj.transform.localScale = Vector3.one * 0.48f;
        SpriteRenderer alertSr = alertObj.AddComponent<SpriteRenderer>();
        alertSr.sprite = alertSprite;
        alertSr.color = new Color(1f, 0.85f, 0.1f, 1f);
        alertSr.sortingOrder = 10;
        alertObj.SetActive(false);

        EnemyCombat combat = enemyObj.AddComponent<EnemyCombat>();
        combat.bulletPrefab = bulletPrefab;
        combat.firePoint = firePointObj.transform;
        combat.obstacleLayer = obstacleMask;

        EnemyController controller = enemyObj.AddComponent<EnemyController>();
        controller.enemyType = enemyType;
        controller.patrolWaypoints = waypoints;
        controller.obstacleLayer = obstacleMask;
        controller.playerLayer = playerMask;
        controller.bodyRenderer = sr;
        controller.flashlightMeshFilter = mf;
        controller.flashlightMeshRenderer = mr;
        controller.alertIndicator = alertObj;
        controller.gridOrigin = Vector2.zero;
        controller.patrolBodyColor = Color.white;
        controller.aggressiveBodyColor = new Color(1f, 0.72f, 0.72f, 1f);

        // Bedakan parameter Pistol vs Rifle (semua tetap public di Inspector)
        if (enemyType == EnemyController.EnemyType.Rifle)
        {
            controller.maxHP = 120;
            controller.patrolSpeed = 1.9f;
            controller.chaseSpeed = 2.8f;
            controller.viewDistance = 6.8f;
            controller.viewAngle = 55f;

            combat.bulletsPerBurst = 3;
            combat.timeBetweenBullets = 0.12f;
            combat.shootCooldown = 2.0f;
            combat.bulletSpeed = 10.0f;
            combat.bulletDamage = 25;
        }
        else
        {
            controller.maxHP = 100;
            controller.patrolSpeed = 2.3f;
            controller.chaseSpeed = 3.2f;
            controller.viewDistance = 5.5f;
            controller.viewAngle = 65f;

            combat.bulletsPerBurst = 1;
            combat.timeBetweenBullets = 0.20f;
            combat.shootCooldown = 2.0f;
            combat.bulletSpeed = 7.8f;
            combat.bulletDamage = 18;
        }

        return enemyObj;
    }

    private static Transform[] CreateWaypoints(Transform parent, string prefix, params Vector3[] positions)
    {
        Transform[] list = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject wp = new GameObject($"{prefix}_{i}");
            wp.transform.SetParent(parent);
            wp.transform.position = positions[i];
            list[i] = wp.transform;
        }
        return list;
    }

    private static GameObject CreateOrUpdateBulletPrefab(string prefabPath, string name, Sprite bulletSprite, float scale, LayerMask obstacleMask)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        GameObject temp = new GameObject(name);
        temp.transform.localScale = Vector3.one * scale;

        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = bulletSprite;
        sr.color = Color.white;
        sr.sortingOrder = 6;

        CircleCollider2D col = temp.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.22f;

        Rigidbody2D rb = temp.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        Bullet bullet = temp.AddComponent<Bullet>();
        bullet.obstacleLayer = obstacleMask;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        return prefab;
    }

    private static GameManager CreateHUDAndGameManager(string initialObjectiveText = "Diamond: 0 / 2")
    {
        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        GameObject canvasObj = new GameObject("HUD_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        canvasObj.AddComponent<GraphicRaycaster>();

        Text hpText = CreateUIText("HP_Text", canvasObj.transform, builtinFont, "HP: 100 / 100", 26, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(320f, 40f), Color.white);

        Text objectiveText = CreateUIText("Objective_Text", canvasObj.transform, builtinFont, initialObjectiveText, 24, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -52f), new Vector2(320f, 38f), new Color(0.35f, 0.92f, 1f, 1f));

        Text statusText = CreateUIText("Status_Text", canvasObj.transform, builtinFont, "", 20, TextAnchor.UpperCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(860f, 44f), new Color(1f, 0.94f, 0.65f, 1f));

        GameObject endPanel = new GameObject("EndPanel");
        endPanel.transform.SetParent(canvasObj.transform, false);
        Image panelImg = endPanel.AddComponent<Image>();
        panelImg.color = new Color(0.05f, 0.06f, 0.09f, 0.88f);
        RectTransform panelRt = endPanel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(560f, 270f);

        Text endTitle = CreateUIText("EndTitle", endPanel.transform, builtinFont, "MISI BERHASIL!", 34, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 68f), new Vector2(500f, 60f), Color.cyan);

        Text endSubtitle = CreateUIText("EndSubtitle", endPanel.transform, builtinFont, "", 20, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(500f, 70f), Color.white);

        GameObject btnObj = new GameObject("RestartButton");
        btnObj.transform.SetParent(endPanel.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.7f, 0.4f, 1f);
        Button btn = btnObj.AddComponent<Button>();
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.5f);
        btnRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnRt.anchoredPosition = new Vector2(-105f, -76f);
        btnRt.sizeDelta = new Vector2(185f, 48f);

        CreateUIText("RestartLabel", btnObj.transform, builtinFont, "Restart (R)", 21, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 44f), Color.white);

        GameObject nextBtnObj = new GameObject("NextLevelButton");
        nextBtnObj.transform.SetParent(endPanel.transform, false);
        Image nextBtnImg = nextBtnObj.AddComponent<Image>();
        nextBtnImg.color = new Color(0.18f, 0.58f, 0.85f, 1f);
        Button nextBtn = nextBtnObj.AddComponent<Button>();
        RectTransform nextBtnRt = nextBtnObj.GetComponent<RectTransform>();
        nextBtnRt.anchorMin = new Vector2(0.5f, 0.5f);
        nextBtnRt.anchorMax = new Vector2(0.5f, 0.5f);
        nextBtnRt.anchoredPosition = new Vector2(105f, -76f);
        nextBtnRt.sizeDelta = new Vector2(185f, 48f);

        CreateUIText("NextLevelLabel", nextBtnObj.transform, builtinFont, "Next Level (N)", 21, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 44f), Color.white);
        nextBtnObj.SetActive(false);

        endPanel.SetActive(false);

        GameObject gmObj = new GameObject("GameManager");
        GameManager gm = gmObj.AddComponent<GameManager>();
        gm.hpText = hpText;
        gm.objectiveText = objectiveText;
        gm.statusText = statusText;
        gm.endPanel = endPanel;
        gm.endTitleText = endTitle;
        gm.endSubtitleText = endSubtitle;
        gm.nextLevelButton = nextBtnObj;

        UnityEditor.Events.UnityEventTools.AddPersistentListener(btn.onClick, gm.RestartLevel);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(nextBtn.onClick, gm.LoadNextLevel);
        return gm;
    }

    private static Text CreateUIText(
        string name,
        Transform parent,
        Font font,
        string content,
        int fontSize,
        TextAnchor alignment,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Text txt = obj.AddComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.alignment = alignment;
        txt.color = color;

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = anchorMin;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return txt;
    }

    private static TileBase LoadTile(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<TileBase>(TileDir + "/" + fileName);
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is Sprite sp)
                return sp;
        }
        return null;
    }

    private static Dictionary<string, Sprite> LoadAtlasSpritesByName(string assetPath)
    {
        Dictionary<string, Sprite> dict = new Dictionary<string, Sprite>();
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is Sprite sp)
                dict[sp.name] = sp;
        }
        return dict;
    }

    private static Sprite GetAtlasSprite(Dictionary<string, Sprite> dict, string spriteName)
    {
        return dict.TryGetValue(spriteName, out Sprite sp) ? sp : null;
    }

    private static void EnsureCharacterImportSettings(string assetPath, float pixelsPerUnit)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        bool dirty = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            dirty = true;
        }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
        {
            importer.spritePixelsPerUnit = pixelsPerUnit;
            dirty = true;
        }

        if (dirty)
            importer.SaveAndReimport();
    }

    private static void EnsureSpriteImportSettings(string assetPath, float pixelsPerUnit)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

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
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
        {
            importer.spritePixelsPerUnit = pixelsPerUnit;
            dirty = true;
        }

        if (dirty)
            importer.SaveAndReimport();
    }

    private static int EnsureLayer(string layerName, int preferredIndex)
    {
        int existing = LayerMask.NameToLayer(layerName);
        if (existing != -1)
            return existing;

        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layersProp = tagManager.FindProperty("layers");

        SerializedProperty targetProp = layersProp.GetArrayElementAtIndex(preferredIndex);
        if (string.IsNullOrEmpty(targetProp.stringValue))
        {
            targetProp.stringValue = layerName;
            tagManager.ApplyModifiedProperties();
            return preferredIndex;
        }

        for (int i = 8; i < layersProp.arraySize; i++)
        {
            SerializedProperty sp = layersProp.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(sp.stringValue))
            {
                sp.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }

        return 0;
    }

    private static void DestroyAllWithName(string objectName)
    {
        while (true)
        {
            GameObject existing = GameObject.Find(objectName);
            if (existing == null)
                break;
            Object.DestroyImmediate(existing);
        }
    }
}
#endif
