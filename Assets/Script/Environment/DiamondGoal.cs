using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class DiamondGoal : MonoBehaviour
{
    [Header("Visual Animation")]
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 3f;

    private Vector3 startPos;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;
        startPos = transform.position;
    }

    private void Update()
    {
        float offsetY = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.position = startPos + new Vector3(0f, offsetY, 0f);
    }

    private bool collected;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
            return;

        if (other.CompareTag("Player") || other.GetComponent<PlayerMovement>() != null)
        {
            collected = true;
            if (GameManager.Instance != null)
                GameManager.Instance.CollectDiamond();
            gameObject.SetActive(false);
        }
    }
}
