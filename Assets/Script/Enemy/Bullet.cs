using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    public float speed = 8f;
    public int damage = 20;
    public float lifeTime = 4f;
    public LayerMask obstacleLayer;

    private Vector2 moveDirection = Vector2.up;
    private bool initialized;

    public void Initialize(Vector2 direction, float bulletSpeed, int bulletDamage, LayerMask obstacleMask)
    {
        moveDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.up;
        speed = bulletSpeed;
        damage = bulletDamage;
        obstacleLayer = obstacleMask;
        initialized = true;
    }

    private void Awake()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    private void Start()
    {
        if (!initialized)
            moveDirection = transform.up;

        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, moveDirection, step, obstacleLayer);
        if (hit.collider != null)
        {
            AudioManager.Instance?.PlayBulletImpact();
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(moveDirection * step);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & obstacleLayer) != 0)
        {
            AudioManager.Instance?.PlayBulletImpact();
            Destroy(gameObject);
            return;
        }

        PlayerCombat playerCombat = other.GetComponent<PlayerCombat>();
        if (playerCombat != null)
        {
            playerCombat.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
