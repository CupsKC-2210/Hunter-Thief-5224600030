#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class Level2MapBuilder
{
    private const string FixKey = "HunterThief_FixLevel2Tiles_v4";
    private const string Level2ScenePath = "Assets/Scenes/In_Game_lvl_2.unity";
    private const string PlaceholderDir = "Assets/Asset/Placeholder";
    private const string TileDir = "Assets/Asset/Placeholder/TileMap Placeholder";

    static Level2MapBuilder()
    {
        EditorApplication.delayCall += OnDelayCall;
    }

    private static void OnDelayCall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = SceneManager.GetActiveScene();
        bool isLevel2Active = scene.name == "In_Game_lvl_2" || (scene.path != null && scene.path.Contains("In_Game_lvl_2"));

        if (isLevel2Active)
        {
            GameObject env = GameObject.Find("Environment");
            Tilemap fm = env != null ? env.transform.Find("FloorTilemap")?.GetComponent<Tilemap>() : null;
            if (fm == null || fm.GetUsedTilesCount() == 0)
            {
                RebuildLevel2TilesInternal();
                return;
            }
        }

        if (!EditorPrefs.GetBool(FixKey, false))
        {
            if (RebuildLevel2TilesInternal())
            {
                EditorPrefs.SetBool(FixKey, true);
            }
        }
    }

    [MenuItem("Tools/Hunter Thief/Rebuild Level 2 Tiles (In_Game_lvl_2)")]
    public static void RebuildLevel2TilesMenuItem()
    {
        if (RebuildLevel2TilesInternal())
        {
            EditorPrefs.SetBool(FixKey, true);
            EditorUtility.DisplayDialog("Hunter Thief", "Level 2 Tilemap berhasil dibangun dan disimpan ke disk!\nSilakan cek Scene View.", "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("Hunter Thief", "Gagal membangun Level 2. Periksa Console log.", "OK");
        }
    }

    public static bool RebuildLevel2TilesInternal()
    {
        if (!File.Exists(Level2ScenePath))
        {
            Debug.LogError("[Level2MapBuilder] Scene tidak ditemukan di path: " + Level2ScenePath);
            return false;
        }

        // Buka In_Game_lvl_2 jika belum aktif
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != Level2ScenePath)
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            scene = EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
        }

        // Pastikan Environment root ada
        GameObject envObj = GameObject.Find("Environment");
        if (envObj == null)
        {
            envObj = new GameObject("Environment");
        }

        Grid grid = envObj.GetComponent<Grid>();
        if (grid == null)
        {
            grid = envObj.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);
            grid.cellLayout = GridLayout.CellLayout.Rectangle;
        }

        int obstacleLayerIdx = EnsureLayer("Obstacle", 6);
        int floorLayerIdx = EnsureLayer("Floor", 8);

        Tilemap floorMap = GetOrCreateTilemap("FloorTilemap", envObj.transform, -5, floorLayerIdx, true);
        Tilemap wallMap = GetOrCreateTilemap("WallTilemap", envObj.transform, 1, obstacleLayerIdx, false);
        Tilemap boxMap = GetOrCreateTilemap("BoxTilemap", envObj.transform, 2, obstacleLayerIdx, false);
        Tilemap doorMap = GetOrCreateTilemap("DoorTilemap", envObj.transform, 2, obstacleLayerIdx, false);

        // Bersihkan tile lama agar tidak tumpang tindih
        floorMap.ClearAllTiles();
        wallMap.ClearAllTiles();
        boxMap.ClearAllTiles();
        doorMap.ClearAllTiles();

        // Load TileBase assets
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

        TileBase[] stoneFloor = new TileBase[]
        {
            LoadTile("Group 4 (1)_4.asset"),
            LoadTile("Group 4 (1)_5.asset"),
            LoadTile("Group 4 (1)_12.asset"),
            LoadTile("Group 4 (1)_13.asset")
        };

        TileBase[] woodFloor = new TileBase[]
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

        if (brick9[4] == null || crateTile == null || woodFloor[0] == null || stoneFloor[0] == null)
        {
            Debug.LogError("[Level2MapBuilder] Asset tile belum lengkap di " + TileDir);
            return false;
        }

        // 1. FLOOR LEVEL 2 (Map 20x22: Interior X: -9..8, Y: -10..9)
        // Sayap kiri Wood Plank (X: -9..-4), tengah & kanan Stone (X: -3..8),
        // karpet kayu VIP di area brankas Rifle atas (X: -2..2, Y: 6..9)
        for (int x = -9; x <= 8; x++)
        {
            for (int y = -10; y <= 9; y++)
            {
                int px = Mathf.Abs(x) & 1;
                int py = Mathf.Abs(y) & 1;
                int idx = (py == 1 ? 0 : 2) + px;

                bool isWoodZone = x <= -4 || (x >= -2 && x <= 2 && y >= 6 && y <= 9);
                TileBase floorTile = isWoodZone ? woodFloor[idx] : stoneFloor[idx];
                floorMap.SetTile(new Vector3Int(x, y, 0), floorTile);
            }
        }

        // 2. WALLS (Perimeter + Sekat Ruangan + 4 Pilar Cover 2x2)
        HashSet<Vector2Int> wallCells = new HashSet<Vector2Int>();

        // Perimeter (20x22)
        for (int x = -10; x <= 9; x++)
        {
            wallCells.Add(new Vector2Int(x, 10)); // Tembok Atas
            if (x == 0)
            {
                doorMap.SetTile(new Vector3Int(0, -11, 0), doorTopTile); // Pintu Masuk Bawah
            }
            else
            {
                wallCells.Add(new Vector2Int(x, -11)); // Tembok Bawah
            }
        }

        for (int y = -10; y <= 9; y++)
        {
            wallCells.Add(new Vector2Int(-10, y)); // Tembok Kiri
            wallCells.Add(new Vector2Int(9, y));   // Tembok Kanan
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
        // Sekat bawah ruangan brankas Rifle (pintu masuk tengah di X=-1..1)
        for (int x = -4; x <= -2; x++)
            wallCells.Add(new Vector2Int(x, 1));
        for (int x = 2; x <= 4; x++)
            wallCells.Add(new Vector2Int(x, 1));

        // 4 Pilar Cover 2x2 untuk ambush (seperti gaya Level 1!)
        AddPillar2x2(wallCells, -1, -5); // Pilar Atrium Bawah-Tengah
        AddPillar2x2(wallCells, -7, 0);  // Pilar Sayap Kayu Kiri
        AddPillar2x2(wallCells, 5, -2);  // Pilar Sayap Kanan
        AddPillar2x2(wallCells, -1, 3);  // Pilar Tengah sebelum Brankas

        PaintWallTilesWithAutoEdge(wallMap, wallCells, brick9);

        // 3. BOX COVERS (1x1 & 2x1)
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

        // Ruangan atas brankas Rifle
        boxMap.SetTile(new Vector3Int(-2, 6, 0), crateTile);
        boxMap.SetTile(new Vector3Int(2, 6, 0), crateTile);
        boxMap.SetTile(new Vector3Int(-3, 9, 0), crateDamagedTile);
        boxMap.SetTile(new Vector3Int(3, 9, 0), crateDamagedTile);

        // 4. VERIFIKASI OBJECTIVES (3 Diamond)
        Transform objectivesRoot = envObj.transform.Find("Objectives");
        if (objectivesRoot == null)
        {
            GameObject objRootGo = GameObject.Find("Objectives");
            if (objRootGo != null)
                objectivesRoot = objRootGo.transform;
        }

        // 5. UPDATE PLAYER SPRITE
        GameObject playerGo = GameObject.Find("Player");
        if (playerGo != null)
        {
            SpriteRenderer psr = playerGo.GetComponent<SpriteRenderer>();
            if (psr != null)
            {
                string playerSpritePath = FindFirstPng("Assets/Asset/Player", "*.png");
                if (!string.IsNullOrEmpty(playerSpritePath))
                {
                    Sprite pSprite = LoadFirstSprite(playerSpritePath);
                    if (pSprite != null)
                    {
                        psr.sprite = pSprite;
                        psr.color = Color.white;
                        EditorUtility.SetDirty(psr);
                    }
                }
            }
        }

        // 6. UPDATE CAMERA FOLLOW BOUNDS
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraFollow cf = cam.GetComponent<CameraFollow>();
            if (cf != null)
            {
                cf.clampToBounds = true;
                cf.minBounds = new Vector2(-6f, -10f);
                cf.maxBounds = new Vector2(6f, 8.5f);
                EditorUtility.SetDirty(cf);
            }
        }

        // 7. CRITICAL: REFRESH TILES, SET DIRTY PADA SEMUA TILEMAP & SAVE SCENE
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
        EditorUtility.SetDirty(envObj);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        int floorCount = floorMap.GetUsedTilesCount();
        int wallCount = wallMap.GetUsedTilesCount();
        int boxCount = boxMap.GetUsedTilesCount();

        Debug.Log($"[Level2MapBuilder] SUKSES! Tilemap Level 2 telah dibangun & disimpan ke disk: Saved={saved}, FloorTiles={floorCount}, WallTiles={wallCount}, BoxTiles={boxCount}.");
        return saved && (floorCount > 0);
    }

    private static Tilemap GetOrCreateTilemap(string name, Transform parent, int sortingOrder, int layerIdx, bool isTrigger)
    {
        Transform child = parent.Find(name);
        GameObject go = child != null ? child.gameObject : null;
        if (go == null)
        {
            go = GameObject.Find(name);
            if (go != null && go.transform.parent != parent)
                go.transform.SetParent(parent);
        }

        if (go == null)
        {
            go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.localPosition = Vector3.zero;
        }

        go.layer = layerIdx;

        Tilemap map = go.GetComponent<Tilemap>();
        if (map == null)
            map = go.AddComponent<Tilemap>();

        TilemapRenderer tr = go.GetComponent<TilemapRenderer>();
        if (tr == null)
            tr = go.AddComponent<TilemapRenderer>();
        tr.sortingOrder = sortingOrder;

        TilemapCollider2D col = go.GetComponent<TilemapCollider2D>();
        if (col == null)
            col = go.AddComponent<TilemapCollider2D>();
        col.isTrigger = isTrigger;

        return map;
    }

    private static TileBase LoadTile(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<TileBase>(TileDir + "/" + fileName);
    }

    private static void AddPillar2x2(HashSet<Vector2Int> wallCells, int bottomLeftX, int bottomLeftY)
    {
        wallCells.Add(new Vector2Int(bottomLeftX, bottomLeftY));
        wallCells.Add(new Vector2Int(bottomLeftX + 1, bottomLeftY));
        wallCells.Add(new Vector2Int(bottomLeftX, bottomLeftY + 1));
        wallCells.Add(new Vector2Int(bottomLeftX + 1, bottomLeftY + 1));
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

    private static string FindFirstPng(string dir, params string[] patterns)
    {
        if (!Directory.Exists(dir))
            return null;
        foreach (string pattern in patterns)
        {
            string[] files = Directory.GetFiles(dir, pattern);
            if (files != null && files.Length > 0)
                return files[0].Replace('\\', '/');
        }
        return null;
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

    private static int EnsureLayer(string layerName, int defaultIndex)
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layersProp = tagManager.FindProperty("layers");

        for (int i = 0; i < layersProp.arraySize; i++)
        {
            SerializedProperty element = layersProp.GetArrayElementAtIndex(i);
            if (element.stringValue == layerName)
                return i;
        }

        if (defaultIndex < layersProp.arraySize)
        {
            SerializedProperty element = layersProp.GetArrayElementAtIndex(defaultIndex);
            if (string.IsNullOrEmpty(element.stringValue))
            {
                element.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return defaultIndex;
            }
        }

        for (int i = 8; i < layersProp.arraySize; i++)
        {
            SerializedProperty element = layersProp.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(element.stringValue))
            {
                element.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }

        return defaultIndex;
    }
}
#endif
