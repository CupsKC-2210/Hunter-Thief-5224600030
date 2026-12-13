using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement & Grid Settings")]
    [Tooltip("Kecepatan gerak player (unit per detik)")]
    public float moveSpeed = 5f;

    [Tooltip("Ukuran 1 kotak grid (default 1x1 unit sesuai Tilemap CellSize)")]
    public float cellSize = 1f;

    [Tooltip("Posisi origin Grid Tilemap (default 0,0)")]
    public Vector2 gridOrigin = Vector2.zero;

    [Tooltip("Maksimal jumlah kotak yang bisa dilewati dalam 1 kali klik (atas/bawah/kiri/kanan)")]
    public int maxStepsPerMove = 3;

    [Tooltip("Jika true, klik lebih jauh dari 3 kotak tetap menggerakkan player sejauh maksimal 3 kotak ke arah tujuan")]
    public bool clampLongPathToMaxSteps = true;

    [Tooltip("Jika true, klik musuh di luar jangkauan serang akan membuat player mendekat dulu (jika masih dalam batas langkah) lalu menyerang")]
    public bool moveToEnemyBeforeAttack = true;

    [Header("Dash Kill Settings (Jarak 2 Blok)")]
    [Tooltip("Aktifkan teleport dash instan saat menyerang Enemy dalam jarak 2 blok")]
    public bool enableDashKill = true;

    [Tooltip("Batas jarak blok maksimal untuk melakukan Dash Kill (default 2 blok)")]
    public int dashMaxBlocks = 2;

    [Tooltip("Jarak lurus maksimal (unit) untuk Teleport Dash langsung")]
    public float dashDirectRange = 2.6f;

    [Tooltip("Warna garis kilatan kecepatan saat Teleport Dash")]
    public Color dashStreakColor = new Color(0.35f, 1f, 0.65f, 0.9f);

    [Header("Collision & Layers")]
    [Tooltip("Layer untuk Wall dan Box yang tidak bisa dilewati")]
    public LayerMask obstacleLayer;

    [Tooltip("Layer untuk Enemy agar bisa diklik untuk menyerang")]
    public LayerMask enemyLayer;

    [Tooltip("Layer untuk Floor agar klik di luar map tidak membuat player bergerak")]
    public LayerMask floorLayer;

    [Tooltip("Wajibkan ada Floor di posisi yang diklik")]
    public bool requireFloorToMove = true;

    [Header("Visual Feedback (Optional)")]
    public bool showReachableTiles = true;
    public Sprite tileHighlightSprite;
    public Color reachableTileColor = new Color(0.2f, 0.9f, 0.45f, 0.16f);
    public Color hoverValidColor = new Color(0.2f, 1f, 0.55f, 0.38f);
    public Color hoverBlockedColor = new Color(1f, 0.25f, 0.25f, 0.30f);

    private Camera mainCamera;
    private Rigidbody2D rb;
    private PlayerCombat playerCombat;

    private readonly Queue<Vector2> pathQueue = new Queue<Vector2>();
    private Vector2 currentTargetPos;
    private bool isMoving;
    private EnemyController pendingAttackTarget;
    private Material dashStreakMaterial;

    private readonly List<SpriteRenderer> reachablePool = new List<SpriteRenderer>();
    private SpriteRenderer hoverRenderer;
    private Vector2Int lastPreviewCell = new Vector2Int(int.MinValue, int.MinValue);

    private static readonly Vector2Int[] CardinalDirs =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    public bool IsMoving => isMoving;

    private void Awake()
    {
        mainCamera = Camera.main;
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        playerCombat = GetComponent<PlayerCombat>();
        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            dashStreakMaterial = new Material(spriteShader);
        SnapToNearestGridCell();
        SetupTileHighlights();
    }

    private void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        RefreshReachableTileHighlights();
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
        {
            HideHighlights();
            return;
        }

        if (mainCamera == null)
            mainCamera = Camera.main;

        UpdateHoverHighlight();
        HandleMouseInput();

        if (!isMoving)
        {
            Vector2Int currentCell = WorldToGrid(transform.position);
            if (currentCell != lastPreviewCell)
            {
                RefreshReachableTileHighlights();
            }
        }
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
            return;

        ProcessMovement();
    }

    private void HandleMouseInput()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (mainCamera == null)
            return;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        Vector3 world3D = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -mainCamera.transform.position.z));
        Vector2 worldPos = new Vector2(world3D.x, world3D.y);

        // 1. Cek apakah pemain mengklik Enemy
        EnemyController clickedEnemy = FindEnemyAtPosition(worldPos);
        if (clickedEnemy != null && clickedEnemy.IsAlive)
        {
            HandleEnemyClick(clickedEnemy);
            return;
        }

        // 2. Jika bukan enemy, cek apakah area lantai yang valid (bukan wall/box)
        Vector2Int targetCell = WorldToGrid(worldPos);
        Vector2Int startCell = WorldToGrid(transform.position);

        if (targetCell == startCell)
            return;

        // Jika klik pada wall, box, atau area kosong di luar lantai -> player diam saja
        if (IsCellBlocked(targetCell) || !HasValidFloor(targetCell))
            return;

        List<Vector2Int> path = FindShortestPath(startCell, targetCell);
        if (path == null || path.Count == 0)
            return;

        if (path.Count > maxStepsPerMove)
        {
            if (!clampLongPathToMaxSteps)
                return;

            path = path.GetRange(0, maxStepsPerMove);
        }

        pendingAttackTarget = null;
        StartPath(path);
    }

    private void HandleEnemyClick(EnemyController enemy)
    {
        if (playerCombat == null)
            return;

        float directDist = Vector2.Distance(transform.position, enemy.transform.position);
        Vector2 toEnemy = (Vector2)(enemy.transform.position - transform.position);
        bool lineClear = directDist < 0.05f || Physics2D.CircleCast(transform.position, 0.24f, toEnemy.normalized, directDist, obstacleLayer).collider == null;

        // 1. Teleport Dash langsung jika lurus bebas rintangan dalam jarak <= 2 blok (dashDirectRange)
        if (enableDashKill && lineClear && directDist <= dashDirectRange)
        {
            StopMovementWithoutSnap();
            Vector2 strikeOffsetDir = directDist > 0.05f ? toEnemy.normalized : (Vector2)transform.up;
            Vector2 strikePos = (Vector2)enemy.transform.position - strikeOffsetDir * 0.3f;
            ExecuteInstantTeleportDash(new List<Vector2> { transform.position, strikePos }, enemy);
            return;
        }

        // Jika sudah dalam jarak serang (misal di balik sudut tipis), langsung serang
        if (playerCombat.IsWithinAttackRange(enemy))
        {
            StopMovement();
            FaceTarget(enemy.transform.position);
            playerCombat.TryAttackEnemy(enemy);
            return;
        }

        if (!moveToEnemyBeforeAttack)
            return;

        // Cari kotak terdekat yang bisa dilewati di sekitar enemy
        Vector2Int startCell = WorldToGrid(transform.position);
        Vector2Int enemyCell = WorldToGrid(enemy.transform.position);
        List<Vector2Int> bestPath = null;

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;

                Vector2Int neighbor = new Vector2Int(enemyCell.x + dx, enemyCell.y + dy);
                if (IsCellBlocked(neighbor) || !HasValidFloor(neighbor))
                    continue;

                Vector2 neighborWorld = GridToWorld(neighbor);
                if (Vector2.Distance(neighborWorld, enemy.transform.position) > playerCombat.attackRange)
                    continue;

                List<Vector2Int> candidatePath = neighbor == startCell
                    ? new List<Vector2Int>()
                    : FindShortestPath(startCell, neighbor);

                if (candidatePath == null)
                    continue;

                if (bestPath == null || candidatePath.Count < bestPath.Count)
                    bestPath = candidatePath;
            }
        }

        if (bestPath == null)
            return;

        if (bestPath.Count == 0)
        {
            FaceTarget(enemy.transform.position);
            playerCombat.TryAttackEnemy(enemy);
            return;
        }

        // 2. Teleport Dash berbelok instan jika jalur BFS <= 2 blok
        if (enableDashKill && bestPath.Count <= dashMaxBlocks)
        {
            StopMovementWithoutSnap();
            List<Vector2> streakPoints = new List<Vector2> { transform.position };
            for (int i = 0; i < bestPath.Count; i++)
                streakPoints.Add(GridToWorld(bestPath[i]));

            ExecuteInstantTeleportDash(streakPoints, enemy);
            return;
        }

        if (bestPath.Count > maxStepsPerMove)
        {
            if (!clampLongPathToMaxSteps)
                return;

            // Bergerak mendekat maksimal 3 langkah, tanpa langsung menyerang jika belum sampai range
            StartPath(bestPath.GetRange(0, maxStepsPerMove));
            pendingAttackTarget = null;
            return;
        }

        pendingAttackTarget = enemy;
        StartPath(bestPath);
    }

    private void StopMovementWithoutSnap()
    {
        pathQueue.Clear();
        isMoving = false;
        pendingAttackTarget = null;
        HideReachableTileHighlights();
    }

    private void ExecuteInstantTeleportDash(List<Vector2> streakPoints, EnemyController enemy)
    {
        if (enemy == null || !enemy.IsAlive || playerCombat == null)
            return;

        Vector2 strikePos = streakPoints[streakPoints.Count - 1];
        Vector3 enemyPos = enemy.transform.position;

        // Teleport instan ke posisi serang & langsung serang
        AudioManager.Instance?.PlayDash();
        SetInstantPosition(strikePos);
        FaceTarget(enemyPos);
        playerCombat.TryAttackEnemy(enemy);

        // Jika enemy mati, mendarat di sel tempat enemy berada; jika masih hidup, mendarat di sel terdekatnya
        Vector2Int landingCell = !enemy.IsAlive
            ? FindNearestWalkableCell(enemyPos)
            : FindNearestWalkableCell(strikePos);
        Vector2 finalPos = GridToWorld(landingCell);
        SetInstantPosition(finalPos);

        streakPoints[streakPoints.Count - 1] = finalPos;
        StartCoroutine(SpawnDashStreakRoutine(streakPoints));

        lastPreviewCell = new Vector2Int(int.MinValue, int.MinValue);
        RefreshReachableTileHighlights();
    }

    private void SetInstantPosition(Vector2 worldPos)
    {
        transform.position = new Vector3(worldPos.x, worldPos.y, transform.position.z);
        if (rb != null)
            rb.position = worldPos;
    }

    private IEnumerator SpawnDashStreakRoutine(List<Vector2> points)
    {
        if (points == null || points.Count < 2)
            yield break;

        GameObject streakObj = new GameObject("DashStreak");
        LineRenderer lr = streakObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = points.Count;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;
        lr.sortingOrder = 4;

        if (dashStreakMaterial != null)
            lr.sharedMaterial = dashStreakMaterial;

        for (int i = 0; i < points.Count; i++)
            lr.SetPosition(i, new Vector3(points[i].x, points[i].y, 0f));

        float t = 0f;
        const float duration = 0.16f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float progress = t / duration;
            float width = Mathf.Lerp(0.28f, 0.02f, progress);
            lr.startWidth = width * 0.4f;
            lr.endWidth = width;

            Color c = dashStreakColor;
            c.a = Mathf.Lerp(dashStreakColor.a, 0f, progress);
            lr.startColor = new Color(c.r, c.g, c.b, c.a * 0.35f);
            lr.endColor = c;
            yield return null;
        }

        Destroy(streakObj);
    }

    private Vector2Int FindNearestWalkableCell(Vector2 worldPos)
    {
        Vector2Int centerCell = WorldToGrid(worldPos);
        if (!IsCellBlocked(centerCell) && HasValidFloor(centerCell))
            return centerCell;

        Vector2Int bestCell = centerCell;
        float bestDist = float.MaxValue;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                Vector2Int candidate = new Vector2Int(centerCell.x + dx, centerCell.y + dy);
                if (IsCellBlocked(candidate) || !HasValidFloor(candidate))
                    continue;

                float d = Vector2.Distance(worldPos, GridToWorld(candidate));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestCell = candidate;
                }
            }
        }
        return bestCell;
    }

    private EnemyController FindEnemyAtPosition(Vector2 worldPos)
    {
        Collider2D hit = Physics2D.OverlapCircle(worldPos, 0.42f, enemyLayer);
        if (hit == null)
            return null;

        return hit.GetComponent<EnemyController>();
    }

    private void StartPath(List<Vector2Int> gridPath)
    {
        pathQueue.Clear();
        for (int i = 0; i < gridPath.Count; i++)
        {
            pathQueue.Enqueue(GridToWorld(gridPath[i]));
        }

        if (pathQueue.Count > 0)
        {
            currentTargetPos = pathQueue.Dequeue();
            isMoving = true;
            HideReachableTileHighlights();
            AudioManager.Instance?.PlayStep();
        }
    }

    private void ProcessMovement()
    {
        if (!isMoving)
            return;

        Vector2 currentPos = rb.position;
        Vector2 toTarget = currentTargetPos - currentPos;
        float dist = toTarget.magnitude;

        if (dist > 0.001f)
        {
            FaceDirection(toTarget.normalized);
        }

        float step = moveSpeed * Time.fixedDeltaTime;
        if (dist <= step)
        {
            rb.MovePosition(currentTargetPos);

            if (pathQueue.Count > 0)
            {
                currentTargetPos = pathQueue.Dequeue();
                AudioManager.Instance?.PlayStep();
            }
            else
            {
                isMoving = false;
                lastPreviewCell = new Vector2Int(int.MinValue, int.MinValue);

                if (pendingAttackTarget != null && pendingAttackTarget.IsAlive && playerCombat != null)
                {
                    EnemyController target = pendingAttackTarget;
                    pendingAttackTarget = null;
                    if (playerCombat.IsWithinAttackRange(target))
                    {
                        FaceTarget(target.transform.position);
                        playerCombat.TryAttackEnemy(target);
                    }
                }
            }
        }
        else
        {
            rb.MovePosition(currentPos + toTarget.normalized * step);
        }
    }

    public void StopMovement()
    {
        pathQueue.Clear();
        isMoving = false;
        pendingAttackTarget = null;
        SnapToNearestGridCell();
        lastPreviewCell = new Vector2Int(int.MinValue, int.MinValue);
    }

    private void SnapToNearestGridCell()
    {
        Vector2 snapped = GridToWorld(WorldToGrid(transform.position));
        transform.position = new Vector3(snapped.x, snapped.y, transform.position.z);
        if (rb != null)
            rb.position = snapped;
    }

    private void FaceTarget(Vector3 worldTarget)
    {
        Vector2 dir = (Vector2)(worldTarget - transform.position);
        if (dir.sqrMagnitude > 0.001f)
            FaceDirection(dir.normalized);
    }

    private void FaceDirection(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public Vector2Int WorldToGrid(Vector2 worldPos)
    {
        return new Vector2Int(
            Mathf.FloorToInt((worldPos.x - gridOrigin.x) / cellSize),
            Mathf.FloorToInt((worldPos.y - gridOrigin.y) / cellSize)
        );
    }

    public Vector2 GridToWorld(Vector2Int cell)
    {
        return new Vector2(
            gridOrigin.x + (cell.x + 0.5f) * cellSize,
            gridOrigin.y + (cell.y + 0.5f) * cellSize
        );
    }

    public bool IsCellBlocked(Vector2Int cell)
    {
        Vector2 center = GridToWorld(cell);
        Vector2 boxSize = Vector2.one * (cellSize * 0.65f);
        return Physics2D.OverlapBox(center, boxSize, 0f, obstacleLayer) != null;
    }

    public bool HasValidFloor(Vector2Int cell)
    {
        if (!requireFloorToMove || floorLayer == 0)
            return true;

        Vector2 center = GridToWorld(cell);
        return Physics2D.OverlapPoint(center, floorLayer) != null;
    }

    private List<Vector2Int> FindShortestPath(Vector2Int start, Vector2Int goal)
    {
        const int maxSearchNodes = 512;
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();

        frontier.Enqueue(start);
        cameFrom[start] = start;

        bool found = false;
        int visited = 0;

        while (frontier.Count > 0 && visited < maxSearchNodes)
        {
            Vector2Int current = frontier.Dequeue();
            visited++;

            if (current == goal)
            {
                found = true;
                break;
            }

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Vector2Int next = current + CardinalDirs[i];
                if (cameFrom.ContainsKey(next))
                    continue;

                if (IsCellBlocked(next) || !HasValidFloor(next))
                    continue;

                frontier.Enqueue(next);
                cameFrom[next] = current;
            }
        }

        if (!found)
            return null;

        List<Vector2Int> path = new List<Vector2Int>();
        Vector2Int step = goal;
        while (step != start)
        {
            path.Add(step);
            step = cameFrom[step];
        }

        path.Reverse();
        return path;
    }

    private Dictionary<Vector2Int, int> GetReachableCells(Vector2Int start, int maxSteps)
    {
        Dictionary<Vector2Int, int> distances = new Dictionary<Vector2Int, int>();
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();

        distances[start] = 0;
        frontier.Enqueue(start);

        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            int dist = distances[current];
            if (dist >= maxSteps)
                continue;

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Vector2Int next = current + CardinalDirs[i];
                if (distances.ContainsKey(next))
                    continue;

                if (IsCellBlocked(next) || !HasValidFloor(next))
                    continue;

                distances[next] = dist + 1;
                frontier.Enqueue(next);
            }
        }

        return distances;
    }

    private void SetupTileHighlights()
    {
        if (tileHighlightSprite == null)
            return;

        GameObject hoverObj = new GameObject("GridHoverHighlight");
        hoverRenderer = hoverObj.AddComponent<SpriteRenderer>();
        hoverRenderer.sprite = tileHighlightSprite;
        hoverRenderer.sortingOrder = 1;
        hoverRenderer.enabled = false;
    }

    private void RefreshReachableTileHighlights()
    {
        if (!showReachableTiles || tileHighlightSprite == null)
        {
            HideReachableTileHighlights();
            return;
        }

        Vector2Int origin = WorldToGrid(transform.position);
        lastPreviewCell = origin;

        Dictionary<Vector2Int, int> reachable = GetReachableCells(origin, maxStepsPerMove);
        int index = 0;

        foreach (KeyValuePair<Vector2Int, int> kv in reachable)
        {
            if (kv.Value == 0)
                continue;

            SpriteRenderer sr = GetOrCreatePoolRenderer(index++);
            Vector2 pos = GridToWorld(kv.Key);
            sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            sr.transform.localScale = Vector3.one * (cellSize * 0.9f);
            sr.color = reachableTileColor;
            sr.enabled = true;
        }

        for (int i = index; i < reachablePool.Count; i++)
        {
            reachablePool[i].enabled = false;
        }
    }

    private SpriteRenderer GetOrCreatePoolRenderer(int index)
    {
        while (reachablePool.Count <= index)
        {
            GameObject tileObj = new GameObject("ReachableTile_" + reachablePool.Count);
            SpriteRenderer sr = tileObj.AddComponent<SpriteRenderer>();
            sr.sprite = tileHighlightSprite;
            sr.sortingOrder = 0;
            sr.enabled = false;
            reachablePool.Add(sr);
        }

        return reachablePool[index];
    }

    private void UpdateHoverHighlight()
    {
        if (hoverRenderer == null || Mouse.current == null || mainCamera == null)
            return;

        Vector2 screenPos = Mouse.current.position.ReadValue();
        Vector3 world3D = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -mainCamera.transform.position.z));
        Vector2Int cell = WorldToGrid(new Vector2(world3D.x, world3D.y));
        Vector2 center = GridToWorld(cell);

        hoverRenderer.transform.position = new Vector3(center.x, center.y, 0f);
        hoverRenderer.transform.localScale = Vector3.one * (cellSize * 0.92f);

        bool validFloor = !IsCellBlocked(cell) && HasValidFloor(cell);
        hoverRenderer.color = validFloor ? hoverValidColor : hoverBlockedColor;
        hoverRenderer.enabled = true;
    }

    private void HideReachableTileHighlights()
    {
        for (int i = 0; i < reachablePool.Count; i++)
        {
            if (reachablePool[i] != null)
                reachablePool[i].enabled = false;
        }
    }

    private void HideHighlights()
    {
        HideReachableTileHighlights();
        if (hoverRenderer != null)
            hoverRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (hoverRenderer != null)
            Destroy(hoverRenderer.gameObject);

        for (int i = 0; i < reachablePool.Count; i++)
        {
            if (reachablePool[i] != null)
                Destroy(reachablePool[i].gameObject);
        }
    }
}
