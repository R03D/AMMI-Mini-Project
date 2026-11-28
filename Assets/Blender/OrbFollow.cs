using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public struct BreathCue
{
    public enum Phase { Inhale, Hold, Exhale }

    public Phase phase;
    [Tooltip("Tidspunkt i lydfilen (i sekunder) hvor denne fase starter.")]
    public float startTime;
    [Tooltip("Tidspunkt i lydfilen (i sekunder) hvor denne fase slutter.")]
    public float endTime;
}

/// Makes the orb float along with the player and guides a breathing experience
/// synced directly to the AudioSource's playback timestamp.
public class OrbFollow : MonoBehaviour
{
    public enum OrbState { Following, Breathing }

    [Header("Who to follow")]
    [Tooltip("Leave empty to auto-find an object tagged 'Player', otherwise the main camera.")]
    public Transform target;

    [Header("Follow Position")]
    [Tooltip("Offset relative to the target's facing direction (x = right, y = up, z = forward).")]
    public Vector3 offset = new Vector3(0.8f, 0.3f, 1.2f);
    public float smoothTime = 0.45f;
    public float deadZone = 0.15f;
    public float maxSpeed = 8f;

    [Header("Floating")]
    public float bobHeight = 0.08f;
    public float bobSpeed = 1.2f;

    [Header("Rotation")]
    public Vector3 spin = new Vector3(0f, 10f, 0f);

    [Header("Breathing Experience")]
    [Tooltip("Position in front of the player during breathing (x = 0 centers it).")]
    public Vector3 breathingOffset = new Vector3(0f, -0.1f, 1.4f);
    public float breathingSmoothTime = 0.6f;
    public AudioClip defaultBreathingAudio;
    public float fallbackDuration = 30f;

    [Header("Synced Breath Movement")]
    [Tooltip("Indtast tidspunkterne fra din lydfil her. Efterlades tom for automatisk 4-2-4 loop.")]
    public BreathCue[] breathCues;
    [Tooltip("Hvor højt (i meter) orben løfter sig ved fuld indånding.")]
    public float breathLiftHeight = 0.35f;
    [Tooltip("Valgfrit: Negativ værdi får orben til at svæve lidt tættere på ved indånding (f.eks. -0.15).")]
    public float breathForwardOffset = 0f;
    [Tooltip("Skruer ned for den normale bobbing, mens en ind-/udånding er aktiv.")]
    [Range(0f, 1f)]
    public float breathingBobMultiplier = 0.15f;

    [Header("Breathing Scale Animation (Optional)")]
    [Tooltip("Slå fra hvis BreathingOrb.cs styrer skaleringen i stedet.")]
    public bool animateBreathingScale = true;
    public float exhaleScaleMultiplier = 0.85f;
    public float inhaleScaleMultiplier = 1.35f;

    [Header("Fallback Loop (kun hvis Breath Cues listen er tom)")]
    public float inhaleSeconds = 4f;
    public float holdSeconds = 2f;
    public float exhaleSeconds = 4f;

    [Header("Freeze Player Position")]
    public bool freezePlayerPosition = true;
    public MonoBehaviour[] movementScriptsToDisable;

    [Header("Events (Optional)")]
    public UnityEvent onBreathingStart;
    public UnityEvent onBreathingEnd;

    public OrbState CurrentState { get; private set; } = OrbState.Following;

    /// Kan aflæses fra BreathingOrb.cs (0 = helt udåndet, 1 = helt indåndet) til fx glød/lys!
    public float CurrentBreathLevel { get; private set; }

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
        UnfreezePlayer();
    }

    void LateUpdate()
    {
        if (isPlayerFrozen && frozenPlayer != null)
        {
            LockFrozenPlayerPosition();
        }

        if (target == null) return;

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

        // Når vi ikke er i Breathing state, glattes CurrentBreathLevel stille tilbage til 0
        if (CurrentState != OrbState.Breathing && CurrentBreathLevel > 0.001f)
        {
            CurrentBreathLevel = Mathf.Lerp(CurrentBreathLevel, 0f, Time.deltaTime * 4f);
        }

        float currentBobHeight = CurrentState == OrbState.Breathing
            ? bobHeight * breathingBobMultiplier
            : bobHeight;

        float bob = Mathf.Sin(Time.time * bobSpeed) * currentBobHeight;

        // Løft orben op (og evt. tættere på) i takt med åndedrættet
        Vector3 breathMotion = Vector3.up * (CurrentBreathLevel * breathLiftHeight)
                             + (yaw * Vector3.forward) * (CurrentBreathLevel * breathForwardOffset);

        transform.position = basePos + Vector3.up * bob + breathMotion;
        transform.Rotate(spin * Time.deltaTime, Space.World);
    }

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
        CurrentBreathLevel = 0f;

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
        CurrentBreathLevel = 0f;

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
        bool useCues = breathCues != null && breathCues.Length > 0;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            // Læs direkte fra lydklippets nuværende sekund så den aldrig kommer ud af sync
            float syncTime = (clip != null && audioSource.isPlaying) ? audioSource.time : elapsed;

            float targetBreath = useCues
                ? EvaluateCues(syncTime)
                : EvaluateFallbackLoop(syncTime % cycleLength);

            // Glat værdien en anelse for bløde overgange
            CurrentBreathLevel = Mathf.Lerp(CurrentBreathLevel, targetBreath, Time.deltaTime * 8f);

            if (animateBreathingScale)
            {
                float scaleFactor = Mathf.Lerp(exhaleScaleMultiplier, inhaleScaleMultiplier, CurrentBreathLevel);
                transform.localScale = originalScale * scaleFactor;
            }

            yield return null;
        }

        UnfreezePlayer();

        // Glat størrelse og åndedræt tilbage til normal
        float resetTime = 0f;
        Vector3 startScale = transform.localScale;
        float startBreath = CurrentBreathLevel;
        while (resetTime < 0.5f)
        {
            resetTime += Time.deltaTime;
            float p = resetTime / 0.5f;
            CurrentBreathLevel = Mathf.Lerp(startBreath, 0f, p);
            if (animateBreathingScale)
                transform.localScale = Vector3.Lerp(startScale, originalScale, p);
            yield return null;
        }

        CurrentBreathLevel = 0f;
        if (animateBreathingScale)
            transform.localScale = originalScale;

        CurrentState = OrbState.Following;
        breathingRoutine = null;
        onBreathingEnd?.Invoke();
    }

    float EvaluateCues(float currentTime)
    {
        float level = 0f;

        for (int i = 0; i < breathCues.Length; i++)
        {
            BreathCue cue = breathCues[i];

            if (currentTime >= cue.startTime && currentTime <= cue.endTime)
            {
                float length = Mathf.Max(0.01f, cue.endTime - cue.startTime);
                float t = Mathf.Clamp01((currentTime - cue.startTime) / length);

                switch (cue.phase)
                {
                    case BreathCue.Phase.Inhale:
                        return Mathf.SmoothStep(0f, 1f, t);
                    case BreathCue.Phase.Hold:
                        return 1f;
                    case BreathCue.Phase.Exhale:
                        return Mathf.SmoothStep(1f, 0f, t);
                }
            }
            else if (currentTime > cue.endTime)
            {
                // Bevar slutpositionen i pauserne mellem to cues (fx ved Hold eller mellem runder)
                level = (cue.phase == BreathCue.Phase.Exhale) ? 0f : 1f;
            }
        }

        return level;
    }

    float EvaluateFallbackLoop(float cycleTime)
    {
        if (cycleTime < inhaleSeconds)
        {
            float p = inhaleSeconds > 0f ? cycleTime / inhaleSeconds : 1f;
            return Mathf.SmoothStep(0f, 1f, p);
        }

        if (cycleTime < inhaleSeconds + holdSeconds)
        {
            return 1f;
        }

        float exhaleElapsed = cycleTime - inhaleSeconds - holdSeconds;
        float exhaleP = exhaleSeconds > 0f ? exhaleElapsed / exhaleSeconds : 1f;
        return Mathf.SmoothStep(1f, 0f, exhaleP);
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
            frozenRb.constraints = originalRbConstraints;

        if (movementScriptsToDisable != null && scriptWasEnabled != null)
        {
            for (int i = 0; i < movementScriptsToDisable.Length; i++)
            {
                if (movementScriptsToDisable[i] != null && i < scriptWasEnabled.Length && scriptWasEnabled[i])
                    movementScriptsToDisable[i].enabled = true;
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
}