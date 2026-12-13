using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyController : MonoBehaviour
{
    public enum EnemyType
    {
        Pistol,
        Rifle
    }

    public enum EnemyState
    {
        Patrol,
        Surprised,
        Attacking,
        Chasing,
        AlertReturn,
        Dead
    }

    [Header("Enemy Type & Health")]
    [Tooltip("Jenis musuh: Pistol atau Rifle")]
    public EnemyType enemyType = EnemyType.Pistol;

    [Tooltip("Maksimum HP Enemy")]
    public int maxHP = 100;

    [Tooltip("HP Enemy saat ini")]
    public int currentHP = 100;

    [Header("Patrol & Chase Settings")]
    [Tooltip("Kecepatan jalan patroli Enemy")]
    public float patrolSpeed = 2.2f;

    [Tooltip("Kecepatan mengejar Player saat mode agresif (cooldown menembak)")]
    public float chaseSpeed = 3.2f;

    [Tooltip("Kecepatan kembali ke rute patroli saat kondisi siaga")]
    public float siagaReturnSpeed = 2.5f;

    [Tooltip("Kecepatan putar arah hadap Enemy")]
    public float turnSpeed = 10f;

    [Tooltip("Lama berhenti di tiap titik patroli (detik)")]
    public float waypointWaitTime = 0.4f;

    [Tooltip("Jarak berhenti saat mengejar agar tidak menumpuk di atas Player")]
    public float chaseStopDistance = 1.25f;

    [Tooltip("Ukuran kotak grid untuk navigasi menghindari Wall/Box")]
    public float gridCellSize = 1.0f;

    [Tooltip("Posisi origin Grid Tilemap (default 0,0)")]
    public Vector2 gridOrigin = Vector2.zero;

    [Tooltip("Daftar titik patroli Enemy")]
    public Transform[] patrolWaypoints;

    [Tooltip("Jika true, patroli berputar loop; jika false, bolak-balik")]
    public bool loopPatrol = true;

    [Header("Flashlight / Radar & Alert Settings")]
    [Tooltip("Jarak pandang senter deteksi")]
    public float viewDistance = 5.5f;

    [Tooltip("Lebar sudut kerucut senter (derajat)")]
    [Range(10f, 180f)]
    public float viewAngle = 65f;

    [Tooltip("Durasi reaksi kaget sebelum mulai menembak agar Player sempat menghindar")]
    public float surpriseDuration = 0.65f;

    [Tooltip("Waktu hilangnya Player dari radar sebelum Enemy masuk kondisi siaga & kembali patroli (detik)")]
    public float lostSightGraceTime = 3.0f;

    [Tooltip("Jeda siaga sejenak sebelum berjalan kembali ke rute patroli (detik)")]
    public float siagaPauseDuration = 0.7f;

    public LayerMask obstacleLayer;
    public LayerMask playerLayer;

    [Header("Visual & Components")]
    public SpriteRenderer bodyRenderer;
    public MeshFilter flashlightMeshFilter;
    public MeshRenderer flashlightMeshRenderer;
    public GameObject alertIndicator;

    public Color patrolBodyColor = Color.white;
    public Color aggressiveBodyColor = new Color(1f, 0.72f, 0.72f, 1f);
    public Color patrolConeColor = new Color(1f, 0.95f, 0.55f, 0.28f);
    public Color alertConeColor = new Color(1f, 0.22f, 0.12f, 0.48f);
    public Color siagaConeColor = new Color(1f, 0.72f, 0.18f, 0.36f);

    [Header("Runtime Info")]
    public EnemyState currentState = EnemyState.Patrol;

    private EnemyCombat enemyCombat;
    private Transform playerTransform;
    private PlayerCombat playerCombat;

    private int currentWaypointIndex;
    private int patrolDirection = 1;
    private float waitTimer;
    private float surpriseTimer;
    private float lostSightTimer;
    private float siagaPauseTimer;

    private float pathRecalcTimer;
    private readonly List<Vector2> navPath = new List<Vector2>();
    private int navPathIndex;

    private Mesh flashlightMesh;
    private Material flashlightMaterial;
    private const int FlashlightRayCount = 36;

    private static readonly Vector2Int[] CardinalDirs =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    public bool IsAlive => currentState != EnemyState.Dead && currentHP > 0;

    private void Awake()
    {
        currentHP = maxHP;
        enemyCombat = GetComponent<EnemyCombat>();

        if (bodyRenderer == null)
            bodyRenderer = GetComponent<SpriteRenderer>();
        if (bodyRenderer != null)
            bodyRenderer.color = patrolBodyColor;

        SetupFlashlightMesh();

        if (alertIndicator != null)
            alertIndicator.SetActive(false);
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerCombat = playerObj.GetComponent<PlayerCombat>();
        }
    }

    private void Update()
    {
        if (!IsAlive)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
            return;

        bool canSeePlayer = IsPlayerInSight();

        switch (currentState)
        {
            case EnemyState.Patrol:
                HandlePatrol();
                if (canSeePlayer)
                    EnterSurprisedState();
                break;

            case EnemyState.Surprised:
                HandleSurprised();
                break;

            case EnemyState.Attacking:
                HandleAttacking(canSeePlayer);
                break;

            case EnemyState.Chasing:
                HandleChasing(canSeePlayer);
                break;

            case EnemyState.AlertReturn:
                HandleAlertReturn();
                if (canSeePlayer)
                    EnterSurprisedState();
                break;
        }

        UpdateFlashlightMesh();
    }

    private void LateUpdate()
    {
        if (alertIndicator != null && alertIndicator.activeSelf)
        {
            alertIndicator.transform.rotation = Quaternion.identity;
            alertIndicator.transform.position = transform.position + new Vector3(0f, 0.72f, 0f);
        }
    }

    private void HandlePatrol()
    {
        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
            return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Transform targetWp = patrolWaypoints[currentWaypointIndex];
        if (targetWp == null)
            return;

        float dist = Vector2.Distance(transform.position, targetWp.position);
        if (dist <= 0.1f)
        {
            waitTimer = waypointWaitTime;
            AdvanceWaypoint();
            return;
        }

        MoveTowardsTarget(targetWp.position, patrolSpeed);
    }

    private void AdvanceWaypoint()
    {
        if (patrolWaypoints.Length <= 1)
            return;

        if (loopPatrol)
        {
            currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
        }
        else
        {
            if (currentWaypointIndex + patrolDirection >= patrolWaypoints.Length || currentWaypointIndex + patrolDirection < 0)
                patrolDirection *= -1;
            currentWaypointIndex += patrolDirection;
        }
    }

    private void EnterSurprisedState()
    {
        currentState = EnemyState.Surprised;
        surpriseTimer = surpriseDuration;
        lostSightTimer = lostSightGraceTime;
        navPath.Clear();

        SetConeColor(alertConeColor);
        SetBodyColor(aggressiveBodyColor);
        SetAlertIndicator(true, new Color(1f, 0.85f, 0.1f, 1f));
        AudioManager.Instance?.PlayEnemyAlert();

        GameManager.Instance?.ShowStatusMessage("Enemy melihatmu! Bersiap menghindar!", 1.5f);
    }

    private void HandleSurprised()
    {
        if (playerTransform != null)
        {
            Vector2 dirToPlayer = (Vector2)(playerTransform.position - transform.position);
            if (dirToPlayer.sqrMagnitude > 0.001f)
                RotateTowards(dirToPlayer.normalized, turnSpeed * 1.6f);
        }

        surpriseTimer -= Time.deltaTime;
        if (surpriseTimer <= 0f)
        {
            EnterAttackingState();
        }
    }

    private void EnterAttackingState()
    {
        currentState = EnemyState.Attacking;
        lostSightTimer = lostSightGraceTime;
        SetConeColor(alertConeColor);
        SetBodyColor(aggressiveBodyColor);
        SetAlertIndicator(true, new Color(1f, 0.25f, 0.15f, 1f));

        if (enemyCombat != null && enemyCombat.CanShoot && playerTransform != null)
        {
            enemyCombat.StartBurst(playerTransform);
        }
    }

    private void HandleAttacking(bool canSeePlayer)
    {
        if (playerTransform == null || (playerCombat != null && !playerCombat.IsAlive))
        {
            EnterAlertReturnState();
            return;
        }

        if (canSeePlayer)
        {
            lostSightTimer = lostSightGraceTime;
            Vector2 dirToPlayer = (Vector2)(playerTransform.position - transform.position);
            if (dirToPlayer.sqrMagnitude > 0.001f)
                RotateTowards(dirToPlayer.normalized, turnSpeed * 1.6f);
        }
        else
        {
            lostSightTimer -= Time.deltaTime;
        }

        // Selama masih menembak burst, tetap di Attacking
        if (enemyCombat != null && enemyCombat.IsFiringBurst)
            return;

        // Jika cooldown menembak berjalan, masuk kondisi agresif mengejar player
        if (enemyCombat != null && !enemyCombat.CanShoot)
        {
            EnterChasingState();
            return;
        }

        // Jika cooldown sudah siap dan player terlihat, tembak lagi
        if (canSeePlayer && enemyCombat != null && enemyCombat.CanShoot)
        {
            enemyCombat.StartBurst(playerTransform);
            return;
        }

        // Jika cooldown siap tapi player tidak terlihat, kejar selama masih dalam batas 3 detik
        if (lostSightTimer > 0f)
        {
            EnterChasingState();
        }
        else
        {
            EnterAlertReturnState();
        }
    }

    private void EnterChasingState()
    {
        currentState = EnemyState.Chasing;
        pathRecalcTimer = 0f;
        SetConeColor(alertConeColor);
        SetBodyColor(aggressiveBodyColor);
        SetAlertIndicator(true, new Color(1f, 0.25f, 0.15f, 1f));
        GameManager.Instance?.ShowStatusMessage("Enemy agresif mengejarmu!", 1.4f);
    }

    private void HandleChasing(bool canSeePlayer)
    {
        if (playerTransform == null || (playerCombat != null && !playerCombat.IsAlive))
        {
            EnterAlertReturnState();
            return;
        }

        if (canSeePlayer)
        {
            lostSightTimer = lostSightGraceTime;

            // Jika cooldown menembak sudah selesai & player masuk radar, langsung menembak lagi
            if (enemyCombat != null && enemyCombat.CanShoot)
            {
                EnterAttackingState();
                return;
            }
        }
        else
        {
            lostSightTimer -= Time.deltaTime;
            if (lostSightTimer <= 0f)
            {
                EnterAlertReturnState();
                return;
            }
        }

        // Mengejar kemanapun player berlari saat kondisi agresif
        Vector2 chaseTarget = playerTransform.position;
        float distToPlayer = Vector2.Distance(transform.position, chaseTarget);

        if (distToPlayer > chaseStopDistance || !canSeePlayer)
        {
            MoveTowardsTarget(chaseTarget, chaseSpeed);
        }
        else
        {
            Vector2 dirToPlayer = (chaseTarget - (Vector2)transform.position).normalized;
            if (dirToPlayer.sqrMagnitude > 0.001f)
                RotateTowards(dirToPlayer, turnSpeed * 1.5f);
        }
    }

    private void EnterAlertReturnState()
    {
        currentState = EnemyState.AlertReturn;
        siagaPauseTimer = siagaPauseDuration;
        navPath.Clear();

        SetConeColor(siagaConeColor);
        SetBodyColor(patrolBodyColor);
        SetAlertIndicator(true, new Color(1f, 0.72f, 0.18f, 1f));
        GameManager.Instance?.ShowStatusMessage("Player menghilang. Enemy dalam kondisi siaga kembali patroli.", 1.8f);
    }

    private void HandleAlertReturn()
    {
        if (siagaPauseTimer > 0f)
        {
            siagaPauseTimer -= Time.deltaTime;
            return;
        }

        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
        {
            ReturnToPatrol();
            return;
        }

        Transform targetWp = patrolWaypoints[currentWaypointIndex];
        if (targetWp == null)
        {
            ReturnToPatrol();
            return;
        }

        float dist = Vector2.Distance(transform.position, targetWp.position);
        if (dist <= 0.12f)
        {
            ReturnToPatrol();
            return;
        }

        MoveTowardsTarget(targetWp.position, siagaReturnSpeed);
    }

    private void ReturnToPatrol()
    {
        currentState = EnemyState.Patrol;
        navPath.Clear();
        SetConeColor(patrolConeColor);
        SetBodyColor(patrolBodyColor);
        SetAlertIndicator(false, Color.white);
    }

    private void MoveTowardsTarget(Vector2 worldTarget, float speed)
    {
        Vector2 currentPos = transform.position;
        Vector2 toTarget = worldTarget - currentPos;
        float dist = toTarget.magnitude;

        if (dist <= 0.02f)
            return;

        // Cek apakah jalur lurus bebas rintangan
        RaycastHit2D directHit = Physics2D.CircleCast(currentPos, 0.34f, toTarget / dist, dist, obstacleLayer);
        if (directHit.collider == null)
        {
            navPath.Clear();
            RotateTowards(toTarget / dist, turnSpeed * 1.2f);
            transform.position = Vector2.MoveTowards(currentPos, worldTarget, speed * Time.deltaTime);
            return;
        }

        // Jika terhalang Wall/Box, gunakan grid BFS agar tidak nyangkut
        pathRecalcTimer -= Time.deltaTime;
        if (navPath.Count == 0 || navPathIndex >= navPath.Count || pathRecalcTimer <= 0f)
        {
            pathRecalcTimer = 0.25f;
            BuildGridPath(currentPos, worldTarget);
        }

        if (navPath.Count > 0 && navPathIndex < navPath.Count)
        {
            Vector2 nextPoint = navPath[navPathIndex];
            Vector2 toNext = nextPoint - currentPos;
            if (toNext.magnitude <= 0.12f)
            {
                navPathIndex++;
                if (navPathIndex >= navPath.Count)
                    return;
                nextPoint = navPath[navPathIndex];
                toNext = nextPoint - currentPos;
            }

            if (toNext.sqrMagnitude > 0.001f)
            {
                RotateTowards(toNext.normalized, turnSpeed * 1.2f);
                transform.position = Vector2.MoveTowards(currentPos, nextPoint, speed * Time.deltaTime);
            }
        }
    }

    private void BuildGridPath(Vector2 startWorld, Vector2 goalWorld)
    {
        navPath.Clear();
        navPathIndex = 0;

        Vector2Int startCell = WorldToGrid(startWorld);
        Vector2Int goalCell = WorldToGrid(goalWorld);
        if (startCell == goalCell)
        {
            navPath.Add(goalWorld);
            return;
        }

        const int maxVisited = 800;
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();

        frontier.Enqueue(startCell);
        cameFrom[startCell] = startCell;

        bool found = false;
        Vector2Int closestCell = startCell;
        float closestDist = Vector2Int.Distance(startCell, goalCell);
        int visited = 0;

        while (frontier.Count > 0 && visited < maxVisited)
        {
            Vector2Int current = frontier.Dequeue();
            visited++;

            if (current == goalCell)
            {
                found = true;
                break;
            }

            float d = Vector2Int.Distance(current, goalCell);
            if (d < closestDist)
            {
                closestDist = d;
                closestCell = current;
            }

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Vector2Int next = current + CardinalDirs[i];
                if (cameFrom.ContainsKey(next))
                    continue;

                if (next != goalCell && IsGridCellBlocked(next))
                    continue;

                frontier.Enqueue(next);
                cameFrom[next] = current;
            }
        }

        Vector2Int traceCell = found ? goalCell : closestCell;
        if (traceCell == startCell)
            return;

        while (traceCell != startCell)
        {
            navPath.Add(GridToWorld(traceCell));
            traceCell = cameFrom[traceCell];
        }

        navPath.Reverse();
    }

    private Vector2Int WorldToGrid(Vector2 worldPos)
    {
        return new Vector2Int(
            Mathf.FloorToInt((worldPos.x - gridOrigin.x) / gridCellSize),
            Mathf.FloorToInt((worldPos.y - gridOrigin.y) / gridCellSize)
        );
    }

    private Vector2 GridToWorld(Vector2Int cell)
    {
        return new Vector2(
            gridOrigin.x + (cell.x + 0.5f) * gridCellSize,
            gridOrigin.y + (cell.y + 0.5f) * gridCellSize
        );
    }

    private bool IsGridCellBlocked(Vector2Int cell)
    {
        Vector2 center = GridToWorld(cell);
        return Physics2D.OverlapBox(center, Vector2.one * (gridCellSize * 0.65f), 0f, obstacleLayer) != null;
    }

    public bool IsPlayerInSight()
    {
        if (playerTransform == null || (playerCombat != null && !playerCombat.IsAlive))
            return false;

        Vector2 toPlayer = (Vector2)(playerTransform.position - transform.position);
        float dist = toPlayer.magnitude;
        if (dist > viewDistance)
            return false;

        if (dist < 0.001f)
            return true;

        Vector2 dir = toPlayer / dist;
        float angle = Vector2.Angle(transform.up, dir);
        if (angle > viewAngle * 0.5f)
            return false;

        RaycastHit2D obstacleHit = Physics2D.Raycast(transform.position, dir, dist, obstacleLayer);
        return obstacleHit.collider == null;
    }

    public bool IsPlayerDetected()
    {
        if (!IsAlive)
            return false;

        return currentState == EnemyState.Surprised
            || currentState == EnemyState.Attacking
            || currentState == EnemyState.Chasing
            || IsPlayerInSight();
    }

    public void TakeDamage(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        currentHP = Mathf.Max(0, currentHP - amount);
        StartCoroutine(FlashHitRoutine());

        if (currentHP <= 0)
            Die();
    }

    private void Die()
    {
        currentState = EnemyState.Dead;
        enemyCombat?.StopShooting();

        if (alertIndicator != null)
            alertIndicator.SetActive(false);

        if (flashlightMeshRenderer != null)
            flashlightMeshRenderer.enabled = false;

        gameObject.SetActive(false);
    }

    private void RotateTowards(Vector2 dir, float speedOverride = -1f)
    {
        float rotSpeed = speedOverride > 0f ? speedOverride : turnSpeed;
        float targetAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        Quaternion targetRot = Quaternion.Euler(0f, 0f, targetAngle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, rotSpeed * 60f * Time.deltaTime);
    }

    private void SetAlertIndicator(bool active, Color color)
    {
        if (alertIndicator == null)
            return;

        bool wasInactive = !alertIndicator.activeSelf;
        alertIndicator.SetActive(active);

        SpriteRenderer sr = alertIndicator.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = color;

        if (active && wasInactive)
        {
            StopCoroutine(nameof(AnimateAlertPopup));
            StartCoroutine(AnimateAlertPopup());
        }
    }

    private void SetBodyColor(Color color)
    {
        if (bodyRenderer != null)
            bodyRenderer.color = color;
    }

    private IEnumerator AnimateAlertPopup()
    {
        if (alertIndicator == null)
            yield break;

        Vector3 baseScale = Vector3.one * 0.48f;
        alertIndicator.transform.localScale = baseScale * 1.45f;
        float t = 0f;
        while (t < 0.2f && alertIndicator != null)
        {
            t += Time.deltaTime;
            alertIndicator.transform.localScale = Vector3.Lerp(baseScale * 1.45f, baseScale, t / 0.2f);
            yield return null;
        }

        if (alertIndicator != null)
            alertIndicator.transform.localScale = baseScale;
    }

    private IEnumerator FlashHitRoutine()
    {
        if (bodyRenderer == null)
            yield break;

        bodyRenderer.color = Color.white;
        yield return new WaitForSeconds(0.1f);
        if (bodyRenderer != null && IsAlive)
        {
            bool isAggressive = currentState == EnemyState.Surprised
                || currentState == EnemyState.Attacking
                || currentState == EnemyState.Chasing;
            bodyRenderer.color = isAggressive ? aggressiveBodyColor : patrolBodyColor;
        }
    }

    private void SetupFlashlightMesh()
    {
        if (flashlightMeshFilter == null || flashlightMeshRenderer == null)
            return;

        flashlightMesh = new Mesh { name = "FlashlightConeMesh" };
        flashlightMeshFilter.sharedMesh = flashlightMesh;

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            flashlightMaterial = new Material(spriteShader);
            flashlightMeshRenderer.sharedMaterial = flashlightMaterial;
        }

        flashlightMeshRenderer.sortingOrder = 2;
        SetConeColor(patrolConeColor);
    }

    private void SetConeColor(Color color)
    {
        if (flashlightMaterial != null)
            flashlightMaterial.color = color;
    }

    private void UpdateFlashlightMesh()
    {
        if (flashlightMesh == null || flashlightMeshFilter == null)
            return;

        int vertexCount = FlashlightRayCount + 2;
        Vector3[] vertices = new Vector3[vertexCount];
        int[] triangles = new int[FlashlightRayCount * 3];

        vertices[0] = Vector3.zero;
        float halfAngle = viewAngle * 0.5f;
        float angleStep = viewAngle / FlashlightRayCount;

        for (int i = 0; i <= FlashlightRayCount; i++)
        {
            float currentOffset = halfAngle - angleStep * i;
            Vector2 worldDir = Quaternion.Euler(0f, 0f, currentOffset) * transform.up;

            RaycastHit2D hit = Physics2D.Raycast(transform.position, worldDir, viewDistance, obstacleLayer);
            Vector3 worldPoint = hit.collider != null
                ? (Vector3)hit.point
                : transform.position + (Vector3)(worldDir * viewDistance);

            vertices[i + 1] = flashlightMeshFilter.transform.InverseTransformPoint(worldPoint);

            if (i < FlashlightRayCount)
            {
                int triIdx = i * 3;
                triangles[triIdx] = 0;
                triangles[triIdx + 1] = i + 1;
                triangles[triIdx + 2] = i + 2;
            }
        }

        flashlightMesh.Clear();
        flashlightMesh.vertices = vertices;
        flashlightMesh.triangles = triangles;
        flashlightMesh.RecalculateBounds();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 leftDir = Quaternion.Euler(0f, 0f, viewAngle * 0.5f) * transform.up;
        Vector3 rightDir = Quaternion.Euler(0f, 0f, -viewAngle * 0.5f) * transform.up;
        Gizmos.DrawLine(transform.position, transform.position + leftDir * viewDistance);
        Gizmos.DrawLine(transform.position, transform.position + rightDir * viewDistance);
    }
}
