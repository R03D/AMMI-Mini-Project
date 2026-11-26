using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// Makes the orb float along with the player: smooth, with a gentle bobbing motion.
/// Switches to a guided breathing experience in front of the player, freezes player position
/// (keeping camera/mouse rotation active), and returns to following once finished.
public class OrbFollow : MonoBehaviour
{
    public enum OrbState { Following, Breathing }

    [Header("Who to follow")]
    [Tooltip("Leave empty to auto-find an object tagged 'Player', otherwise the main camera.")]
    public Transform target;

    [Header("Follow Position")]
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

    [Header("Breathing Experience")]
    [Tooltip("Position in front of the player during breathing (x = 0 centers it).")]
    public Vector3 breathingOffset = new Vector3(0f, 0f, 1.4f);
    [Tooltip("How smoothly the orb glides into position in front of you.")]
    public float breathingSmoothTime = 0.6f;
    [Tooltip("Optional default sound file if the trigger collider doesn't provide one.")]
    public AudioClip defaultBreathingAudio;
    [Tooltip("Used only if no audio clip is assigned.")]
    public float fallbackDuration = 30f;

    [Header("Freeze Player Position")]
    [Tooltip("Locks the player's position during the breathing experience while keeping camera/mouse rotation active.")]
    public bool freezePlayerPosition = true;
    [Tooltip("Optional: Drag ONLY your movement script(s) here (NOT your mouse-look script) to also pause walk sounds/headbob.")]
    public MonoBehaviour[] movementScriptsToDisable;

    [Header("Breathing Scale Animation (Optional)")]
    [Tooltip("Uncheck this if BreathingOrb.cs already controls the orb's scale.")]
    public bool animateBreathingScale = true;
    public float inhaleSeconds = 4f;
    public float holdSeconds = 2f;
    public float exhaleSeconds = 4f;
    public float exhaleScaleMultiplier = 0.85f;
    public float inhaleScaleMultiplier = 1.35f;

    [Header("Events (Optional)")]
    [Tooltip("Hook up BreathingOrb.cs, particles, or lights here if needed.")]
    public UnityEvent onBreathingStart;
    public UnityEvent onBreathingEnd;

    public OrbState CurrentState { get; private set; } = OrbState.Following;

    Vector3 basePos;
    Vector3 velocity;
    Vector3 originalScale;
    AudioSource audioSource;
    Coroutine breathingRoutine;

    // Freeze state
    bool isPlayerFrozen;
    Transform frozenPlayer;
    Vector3 frozenPosition;
    Rigidbody frozenRb;
    RigidbodyConstraints originalRbConstraints;
    CharacterController frozenCC;
    bool[] scriptWasEnabled;

    void Start()
    {
        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
            else if (Camera.main != null) target = Camera.main.transform;
        }

        basePos = transform.position;
        originalScale = transform.localScale;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
    }

    void OnDisable()
    {
        // Sikrer at spilleren ikke forbliver frosset, hvis orben deaktiveres
        UnfreezePlayer();
    }

    void LateUpdate()
    {
        // Lås spillerens position hver frame uden at røre ved rotationen
        if (isPlayerFrozen && frozenPlayer != null)
        {
            LockFrozenPlayerPosition();
        }

        if (target == null) return;

        // Only use the target's left/right turning, so looking up/down doesn't move the orb
        Quaternion yaw = Quaternion.Euler(0f, target.eulerAngles.y, 0f);

        Vector3 activeOffset = CurrentState == OrbState.Breathing ? breathingOffset : offset;
        float activeSmoothTime = CurrentState == OrbState.Breathing ? breathingSmoothTime : smoothTime;
        float activeDeadZone = CurrentState == OrbState.Breathing ? 0.02f : deadZone;

        Vector3 desired = target.position + yaw * activeOffset;

        if (Vector3.Distance(basePos, desired) > activeDeadZone)
        {
            basePos = Vector3.SmoothDamp(basePos, desired, ref velocity, activeSmoothTime, maxSpeed);
        }
        else
        {
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 4f);
            basePos += velocity * Time.deltaTime;
        }

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = basePos + Vector3.up * bob;

        transform.Rotate(spin * Time.deltaTime, Space.World);
    }

    /// Starts the breathing state, freezes the player's position for the exact duration,
    /// and returns to Following once complete.
    public void StartBreathingExperience(AudioClip clipOverride = null, float durationOverride = 0f, Transform playerToFreeze = null)
    {
        if (CurrentState == OrbState.Breathing) return;

        AudioClip clipToPlay = clipOverride != null ? clipOverride : defaultBreathingAudio;

        float duration;
        if (durationOverride > 0f)
            duration = durationOverride;
        else if (clipToPlay != null)
            duration = clipToPlay.length;
        else
            duration = fallbackDuration;

        Transform playerRef = playerToFreeze != null ? playerToFreeze : target;
        breathingRoutine = StartCoroutine(BreathingRoutine(clipToPlay, duration, playerRef));
    }

    /// Optional: cancel early and immediately unfreeze player + return to follow state.
    public void StopBreathingExperience()
    {
        if (breathingRoutine != null)
        {
            StopCoroutine(breathingRoutine);
            breathingRoutine = null;
        }

        if (audioSource != null && audioSource.isPlaying)
            audioSource.Stop();

        UnfreezePlayer();

        if (animateBreathingScale)
            transform.localScale = originalScale;

        if (CurrentState == OrbState.Breathing)
        {
            CurrentState = OrbState.Following;
            onBreathingEnd?.Invoke();
        }
    }

    IEnumerator BreathingRoutine(AudioClip clip, float duration, Transform playerRef)
    {
        CurrentState = OrbState.Breathing;
        originalScale = transform.localScale;

        if (freezePlayerPosition)
            FreezePlayer(playerRef);

        onBreathingStart?.Invoke();

        if (clip != null)
        {
            audioSource.clip = clip;
            audioSource.Play();
        }

        float elapsed = 0f;
        float cycleLength = Mathf.Max(0.1f, inhaleSeconds + holdSeconds + exhaleSeconds);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            if (animateBreathingScale)
            {
                float cycleTime = elapsed % cycleLength;
                float scaleFactor = EvaluateBreathScale(cycleTime);
                Vector3 targetScale = originalScale * scaleFactor;
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * 6f);
            }

            yield return null;
        }

        // Frigiv spillerens position præcis når duration / lydklippet er færdigt
        UnfreezePlayer();

        if (animateBreathingScale)
        {
            float resetTime = 0f;
            Vector3 startScale = transform.localScale;
            while (resetTime < 0.5f)
            {
                resetTime += Time.deltaTime;
                transform.localScale = Vector3.Lerp(startScale, originalScale, resetTime / 0.5f);
                yield return null;
            }
            transform.localScale = originalScale;
        }

        CurrentState = OrbState.Following;
        breathingRoutine = null;
        onBreathingEnd?.Invoke();
    }

    void FreezePlayer(Transform player)
    {
        if (player == null) return;

        frozenPlayer = player;
        frozenPosition = player.position;
        frozenCC = player.GetComponent<CharacterController>();
        frozenRb = player.GetComponent<Rigidbody>();

        if (frozenRb != null)
        {
            originalRbConstraints = frozenRb.constraints;
            frozenRb.constraints |= RigidbodyConstraints.FreezePosition;
            ZeroRigidbodyVelocity(frozenRb);
        }

        if (movementScriptsToDisable != null && movementScriptsToDisable.Length > 0)
        {
            scriptWasEnabled = new bool[movementScriptsToDisable.Length];
            for (int i = 0; i < movementScriptsToDisable.Length; i++)
            {
                if (movementScriptsToDisable[i] != null)
                {
                    scriptWasEnabled[i] = movementScriptsToDisable[i].enabled;
                    movementScriptsToDisable[i].enabled = false;
                }
            }
        }

        isPlayerFrozen = true;
    }

    void LockFrozenPlayerPosition()
    {
        if (frozenCC != null)
        {
            // Midlertidig deaktivering sikrer, at Unity respekterer positionslåsen på en CharacterController
            bool wasEnabled = frozenCC.enabled;
            frozenCC.enabled = false;
            frozenPlayer.position = frozenPosition;
            frozenCC.enabled = wasEnabled;
        }
        else
        {
            frozenPlayer.position = frozenPosition;
        }

        if (frozenRb != null && !frozenRb.isKinematic)
        {
            ZeroRigidbodyVelocity(frozenRb);
        }
    }

    void UnfreezePlayer()
    {
        if (!isPlayerFrozen) return;

        if (frozenRb != null)
        {
            frozenRb.constraints = originalRbConstraints;
        }

        if (movementScriptsToDisable != null && scriptWasEnabled != null)
        {
            for (int i = 0; i < movementScriptsToDisable.Length; i++)
            {
                if (movementScriptsToDisable[i] != null && i < scriptWasEnabled.Length && scriptWasEnabled[i])
                {
                    movementScriptsToDisable[i].enabled = true;
                }
            }
        }

        isPlayerFrozen = false;
        frozenPlayer = null;
        frozenRb = null;
        frozenCC = null;
    }

    void ZeroRigidbodyVelocity(Rigidbody rb)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = Vector3.zero;
#else
        rb.velocity = Vector3.zero;
#endif
    }

    float EvaluateBreathScale(float cycleTime)
    {
        if (cycleTime < inhaleSeconds)
        {
            float p = inhaleSeconds > 0f ? cycleTime / inhaleSeconds : 1f;
            float smooth = Mathf.SmoothStep(0f, 1f, p);
            return Mathf.Lerp(exhaleScaleMultiplier, inhaleScaleMultiplier, smooth);
        }

        if (cycleTime < inhaleSeconds + holdSeconds)
        {
            return inhaleScaleMultiplier;
        }

        float exhaleElapsed = cycleTime - inhaleSeconds - holdSeconds;
        float exhaleP = exhaleSeconds > 0f ? exhaleElapsed / exhaleSeconds : 1f;
        float smoothExhale = Mathf.SmoothStep(0f, 1f, exhaleP);
        return Mathf.Lerp(inhaleScaleMultiplier, exhaleScaleMultiplier, smoothExhale);
    }
}