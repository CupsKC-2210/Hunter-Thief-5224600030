using System.Collections;
using UnityEngine;

public class EnemyCombat : MonoBehaviour
{
    [Header("Shooting Settings")]
    [Tooltip("Prefab peluru yang akan ditembakkan")]
    public GameObject bulletPrefab;

    [Tooltip("Titik munculnya peluru (jika kosong akan memakai posisi Enemy)")]
    public Transform firePoint;

    [Tooltip("Jumlah peluru per tembakan burst (default 3 biji peluru)")]
    public int bulletsPerBurst = 3;

    [Tooltip("Jeda antar peluru dalam 1 burst (detik)")]
    public float timeBetweenBullets = 0.18f;

    [Tooltip("Cooldown setelah menembakkan 1 burst penuh (detik)")]
    public float shootCooldown = 2.0f;

    [Tooltip("Kecepatan gerak peluru")]
    public float bulletSpeed = 8.0f;

    [Tooltip("Damage per peluru yang mengenai Player")]
    public int bulletDamage = 20;

    [Tooltip("Layer Wall dan Box yang menghancurkan peluru")]
    public LayerMask obstacleLayer;

    private float cooldownTimer;
    private Coroutine burstCoroutine;

    public bool IsFiringBurst { get; private set; }
    public bool CanShoot => !IsFiringBurst && cooldownTimer <= 0f;

    private void Update()
    {
        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;
    }

    public void StartBurst(Transform target)
    {
        if (!CanShoot || target == null)
            return;

        if (bulletPrefab == null)
        {
            Debug.LogWarning($"[EnemyCombat] bulletPrefab belum dipasang pada {name}!", this);
            return;
        }

        burstCoroutine = StartCoroutine(FireBurstRoutine(target));
    }

    public void StopShooting()
    {
        if (burstCoroutine != null)
        {
            StopCoroutine(burstCoroutine);
            burstCoroutine = null;
        }

        IsFiringBurst = false;
    }

    private IEnumerator FireBurstRoutine(Transform target)
    {
        IsFiringBurst = true;
        Vector2 fallbackDir = transform.up;

        for (int i = 0; i < bulletsPerBurst; i++)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
                break;

            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + transform.up * 0.45f;
            Vector2 shootDir = fallbackDir;

            if (target != null && target.gameObject.activeInHierarchy)
            {
                Vector2 toTarget = (Vector2)(target.position - spawnPos);
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    shootDir = toTarget.normalized;
                    fallbackDir = shootDir;
                }
            }

            SpawnBullet(spawnPos, shootDir);

            if (i < bulletsPerBurst - 1)
                yield return new WaitForSeconds(timeBetweenBullets);
        }

        IsFiringBurst = false;
        cooldownTimer = shootCooldown;
    }

    private void SpawnBullet(Vector3 spawnPos, Vector2 direction)
    {
        AudioManager.Instance?.PlayEnemyShoot();
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
        Bullet bullet = bulletObj.GetComponent<Bullet>();
        if (bullet != null)
        {
            bullet.Initialize(direction, bulletSpeed, bulletDamage, obstacleLayer);
        }
    }
}
