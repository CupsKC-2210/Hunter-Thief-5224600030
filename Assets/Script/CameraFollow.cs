using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Follow Settings")]
    [Tooltip("Kecepatan kamera mengikuti Player")]
    public float smoothSpeed = 6f;

    [Tooltip("Batasi posisi kamera agar tidak keluar terlalu jauh dari map")]
    public bool clampToBounds = true;
    public Vector2 minBounds = new Vector2(-3.5f, -5.5f);
    public Vector2 maxBounds = new Vector2(3.5f, 5.5f);

    private void Start()
    {
        if (target == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                target = playerObj.transform;
        }

        if (target != null)
        {
            Vector3 startPos = GetClampedTargetPosition();
            transform.position = startPos;
        }
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 desired = GetClampedTargetPosition();
        transform.position = Vector3.Lerp(transform.position, desired, smoothSpeed * Time.deltaTime);
    }

    private Vector3 GetClampedTargetPosition()
    {
        float x = target.position.x;
        float y = target.position.y;

        if (clampToBounds)
        {
            x = Mathf.Clamp(x, minBounds.x, maxBounds.x);
            y = Mathf.Clamp(y, minBounds.y, maxBounds.y);
        }

        return new Vector3(x, y, transform.position.z);
    }
}
