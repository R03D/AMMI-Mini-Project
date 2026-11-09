
using UnityEngine;

public class CattailSway : MonoBehaviour
{
    [Header("Wind Settings")]
    public float swayAmount = 3f;
    public float swaySpeed = 1.2f;
    public float variation = 0.5f;

    private Quaternion originalRotation;
    private float offset;

    void Start()
    {
        originalRotation = transform.localRotation;
        offset = Random.Range(0f, 100f);
    }

    void Update()
    {
        float time = Time.time * swaySpeed + offset;

        float x = Mathf.Sin(time) * swayAmount;
        float z = Mathf.Sin(time * 0.7f + variation)
                  * swayAmount * 0.5f;

        transform.localRotation =
            originalRotation * Quaternion.Euler(x, 0, z);
    }
}

