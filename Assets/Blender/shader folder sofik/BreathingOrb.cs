using UnityEngine;

/// Put this on the orb. It scales and pulses the glow in a breathing rhythm.
[RequireComponent(typeof(Renderer))]
public class BreathingOrb : MonoBehaviour
{
    [Header("Timing (seconds)")]
    public float inhale = 4f;
    public float holdFull = 4f;
    public float exhale = 6f;
    public float holdEmpty = 2f;

    [Header("Size")]
    public float minScale = 0.65f;
    public float maxScale = 1.45f;

    [Header("Glow")]
    public Color glowColor = Color.white;
    public float minGlow = 0.8f;
    public float maxGlow = 2.0f;

    [Header("Life")]
    public Vector3 rotationSpeed = new Vector3(0f, 0f, 0f); // degrees per second

    /// "Breathe in", "Hold" or "Breathe out" - read this from a UI Text if you like.
    public string Phase { get; private set; }

    Renderer rend;
    Material mat;
    bool hasGlowProp;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        mat = rend.material;              // instance of the material
        hasGlowProp = mat.HasProperty("_Glow");   // our custom orb shader
        if (!hasGlowProp) mat.EnableKeyword("_EMISSION");
    }

    void Update()
    {
        float cycle = inhale + holdFull + exhale + holdEmpty;
        float t = Time.time % cycle;
        float k;                           // 0 = empty, 1 = full

        if (t < inhale)
        {
            k = Mathf.SmoothStep(0f, 1f, t / inhale);
            Phase = "Breathe in";
        }
        else if (t < inhale + holdFull)
        {
            k = 1f;
            Phase = "Hold";
        }
        else if (t < inhale + holdFull + exhale)
        {
            k = 1f - Mathf.SmoothStep(0f, 1f, (t - inhale - holdFull) / exhale);
            Phase = "Breathe out";
        }
        else
        {
            k = 0f;
            Phase = "Hold";
        }

        float s = Mathf.Lerp(minScale, maxScale, k);
        transform.localScale = new Vector3(s, s, s);

        float glow = Mathf.Lerp(minGlow, maxGlow, k);
        if (hasGlowProp) mat.SetFloat("_Glow", glow);
        else mat.SetColor("_EmissionColor", glowColor * glow);

        transform.Rotate(rotationSpeed * Time.deltaTime, Space.Self);
    }
}
