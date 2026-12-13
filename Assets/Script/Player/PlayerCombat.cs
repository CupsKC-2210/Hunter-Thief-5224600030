using System.Collections;
using UnityEngine;

public class PlayerCombat : MonoBehaviour
{
    [Header("Health Settings")]
    [Tooltip("Maksimum HP Player")]
    public int maxHP = 100;

    [Tooltip("HP Player saat ini")]
    public int currentHP = 100;

    [Header("Attack Settings")]
    [Tooltip("Jarak serang maksimal Player terhadap Enemy")]
    public float attackRange = 1.65f;

    [Tooltip("Damage jika menyerang saat Enemy TIDAK menyadari Player (Stealth Attack)")]
    public int stealthAttackDamage = 100;

    [Tooltip("Damage jika menyerang saat Player berada di dalam radar / Enemy sudah sadar")]
    public int detectedAttackDamage = 50;

    [Tooltip("Pengurangan HP Player jika nekat menyerang Enemy yang sudah menyadari Player / dalam radar")]
    public int detectedAttackSelfDamage = 25;

    [Tooltip("Jeda antar serangan Player (detik)")]
    public float attackCooldown = 0.25f;

    [Header("Visual & Kill FX")]
    public SpriteRenderer bodyRenderer;
    public Color normalColor = Color.white;
    public Color hurtColor = new Color(1f, 0.35f, 0.35f, 1f);
    public float hurtFlashDuration = 0.15f;

    [Tooltip("Prefab efek tambahan opsional saat membunuh Enemy (jika kosong memakai partikel bawaan)")]
    public GameObject customKillEffectPrefab;
    public Color slashColor = new Color(0.85f, 1f, 0.9f, 0.95f);
    public Color killParticleColor = new Color(0.95f, 0.20f, 0.20f, 1f);
    public Color stealthSparkColor = new Color(0.35f, 1f, 0.65f, 1f);
    public int killParticleCount = 18;
    public float playerKillScalePunch = 1.24f;

    private float cooldownTimer;
    private Coroutine flashCoroutine;
    private Coroutine punchCoroutine;
    private Vector3 baseScale;
    private Material cachedFxMaterial;

    public bool IsAlive => currentHP > 0;

    private void Awake()
    {
        currentHP = maxHP;
        baseScale = transform.localScale;
        if (bodyRenderer == null)
            bodyRenderer = GetComponent<SpriteRenderer>();

        if (bodyRenderer != null)
            bodyRenderer.color = normalColor;

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            cachedFxMaterial = new Material(spriteShader);
    }

    private void Start()
    {
        GameManager.Instance?.UpdateHP(currentHP, maxHP);
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;
    }

    public bool IsWithinAttackRange(EnemyController enemy)
    {
        if (enemy == null || !enemy.IsAlive)
            return false;

        return Vector2.Distance(transform.position, enemy.transform.position) <= attackRange;
    }

    public bool TryAttackEnemy(EnemyController enemy)
    {
        if (!IsAlive || enemy == null || !enemy.IsAlive)
            return false;

        if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
            return false;

        if (cooldownTimer > 0f)
            return false;

        if (!IsWithinAttackRange(enemy))
            return false;

        cooldownTimer = attackCooldown;

        Vector3 enemyPos = enemy.transform.position;
        bool isDetectedByEnemy = enemy.IsPlayerDetected();

        if (!isDetectedByEnemy)
        {
            // Stealth attack: enemy belum sadar -> damage penuh tanpa penalti HP player
            enemy.TakeDamage(stealthAttackDamage);
            GameManager.Instance?.ShowStatusMessage("Stealth Attack! Enemy dilumpuhkan tanpa terluka.", 1.8f);
        }
        else
        {
            // Menyerang saat enemy sadar / dalam radar -> tetap menyerang, tapi HP player berkurang
            enemy.TakeDamage(detectedAttackDamage);
            TakeDamage(detectedAttackSelfDamage);
            GameManager.Instance?.ShowStatusMessage($"Terdeteksi radar! HP berkurang -{detectedAttackSelfDamage}", 2.0f);
        }

        PlayAttackFeedback(enemyPos, !isDetectedByEnemy, !enemy.IsAlive);
        return true;
    }

    private void PlayAttackFeedback(Vector3 targetPos, bool isStealth, bool killedEnemy)
    {
        AudioManager.Instance?.PlayStealthKill();
        if (punchCoroutine != null)
            StopCoroutine(punchCoroutine);
        punchCoroutine = StartCoroutine(PunchScaleRoutine());

        StartCoroutine(SpawnSlashRoutine(transform.position, targetPos, isStealth));

        if (killedEnemy)
        {
            if (customKillEffectPrefab != null)
                Instantiate(customKillEffectPrefab, targetPos, Quaternion.identity);

            SpawnKillParticles(targetPos, killParticleCount, isStealth ? stealthSparkColor : killParticleColor, 6.5f);
            SpawnKillParticles(targetPos, Mathf.Max(6, killParticleCount / 2), killParticleColor, 4.5f);
        }
        else
        {
            SpawnKillParticles(targetPos, 7, isStealth ? stealthSparkColor : slashColor, 4.2f);
        }
    }

    private IEnumerator PunchScaleRoutine()
    {
        transform.localScale = baseScale * playerKillScalePunch;
        float t = 0f;
        const float duration = 0.14f;
        while (t < duration)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(baseScale * playerKillScalePunch, baseScale, t / duration);
            yield return null;
        }
        transform.localScale = baseScale;
    }

    private IEnumerator SpawnSlashRoutine(Vector3 fromPos, Vector3 targetPos, bool isStealth)
    {
        GameObject slashObj = new GameObject("SlashEffect");
        LineRenderer lr = slashObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.numCapVertices = 4;
        lr.sortingOrder = 12;

        if (cachedFxMaterial != null)
            lr.sharedMaterial = cachedFxMaterial;

        Vector2 dir = ((Vector2)(targetPos - fromPos));
        if (dir.sqrMagnitude < 0.001f)
            dir = transform.up;
        dir.Normalize();

        // Garis tebasan menyilang melintasi target
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Vector2 slashDir = (perp + dir * 0.45f).normalized;
        Vector3 p1 = targetPos - (Vector3)(slashDir * 0.65f);
        Vector3 p2 = targetPos + (Vector3)(slashDir * 0.65f);
        lr.SetPosition(0, p1);
        lr.SetPosition(1, p2);

        Color startCol = isStealth ? stealthSparkColor : slashColor;
        float t = 0f;
        const float duration = 0.16f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float progress = t / duration;
            float width = Mathf.Lerp(0.18f, 0.01f, progress);
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;

            Color c = startCol;
            c.a = Mathf.Lerp(1f, 0f, progress);
            lr.startColor = c;
            lr.endColor = c;
            yield return null;
        }

        Destroy(slashObj);
    }

    private void SpawnKillParticles(Vector3 pos, int count, Color color, float maxSpeed)
    {
        GameObject fxObj = new GameObject("KillParticles");
        fxObj.transform.position = pos;

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.14f;

        ParticleSystem.LimitVelocityOverLifetimeModule limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.dampen = 0.25f;
        limitVel.limit = 1.5f;

        ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = grad;

        ParticleSystemRenderer psRenderer = fxObj.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.sortingOrder = 11;
            if (cachedFxMaterial != null)
                psRenderer.sharedMaterial = cachedFxMaterial;
        }

        ps.Play();
        Destroy(fxObj, 0.8f);
    }

    public void TakeDamage(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        currentHP = Mathf.Max(0, currentHP - amount);
        AudioManager.Instance?.PlayPlayerHit();
        GameManager.Instance?.UpdateHP(currentHP, maxHP);

        if (bodyRenderer != null)
        {
            if (flashCoroutine != null)
                StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(FlashHurtRoutine());
        }

        if (currentHP <= 0)
        {
            Die();
        }
    }

    private IEnumerator FlashHurtRoutine()
    {
        bodyRenderer.color = hurtColor;
        yield return new WaitForSeconds(hurtFlashDuration);
        if (bodyRenderer != null)
            bodyRenderer.color = normalColor;
    }

    private void Die()
    {
        GameManager.Instance?.TriggerGameOver();
        gameObject.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
