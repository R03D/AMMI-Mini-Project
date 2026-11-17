using UnityEngine;

/// Makes the orb float along with the player: smooth, with a gentle bobbing motion.
/// Works together with BreathingOrb.cs (that one only changes scale and glow).
public class OrbFollow : MonoBehaviour
{
    [Header("Who to follow")]
    [Tooltip("Leave empty to auto-find an object tagged 'Player', otherwise the main camera.")]
    public Transform target;

    [Header("Position")]
    [Tooltip("Offset relative to the target's facing direction (x = right, y = up, z = forward).")]
    public Vector3 offset = new Vector3(0.8f, 0.3f, 1.2f);
    [Tooltip("Lower = snappier, higher = lazier.")]
    public float smoothTime = 0.45f;
    [Tooltip("Orb stays still while the target is within this distance of its resting spot.")]
    public float deadZone = 0.15f;
    public float maxSpeed = 8f;

    [Header("Floating")]
    public float bobHeight = 0.08f;
    public float bobSpeed = 1.2f;

    [Header("Rotation")]
    [Tooltip("Slowly spin around itself (degrees per second).")]
    public Vector3 spin = new Vector3(0f, 10f, 0f);

    Vector3 basePos;
    Vector3 velocity;

    void Start()
    {
        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
            else if (Camera.main != null) target = Camera.main.transform;
        }

        basePos = transform.position;
    }

    void LateUpdate()
    {
        if (target == null) return;

        // only use the target's left/right turning, so looking up/down doesn't move the orb
        Quaternion yaw = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
        Vector3 desired = target.position + yaw * offset;

        if (Vector3.Distance(basePos, desired) > deadZone)
        {
            basePos = Vector3.SmoothDamp(basePos, desired, ref velocity, smoothTime, maxSpeed);
        }
        else
        {
            // ease the velocity to zero inside the dead zone
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 4f);
            basePos += velocity * Time.deltaTime;
        }

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = basePos + Vector3.up * bob;

        transform.Rotate(spin * Time.deltaTime, Space.World);
    }
}
