
using UnityEngine;
using Oculus.Haptics;

/// Attach this to a GameObject with a Collider set to Is Trigger.
public class BreathingZoneTrigger : MonoBehaviour
{
    [Header("Breathing Experience")]

    [Tooltip("Drag your Orb here, or leave empty to find it automatically.")]
    public OrbFollow orb;

    [Tooltip("Drag your breathing sound file here.")]
    public AudioClip breathingAudio;

    [Tooltip("Leave at 0 to automatically match the audio file's length.")]
    public float customDuration = 0f;

    [Header("Haptic Feedback")]

    [Tooltip("Meta Haptic Source to play when entering the zone.")]
    public HapticSource breathingHaptic;

    [Header("Trigger Settings")]

    [Tooltip("Tag of the player object that activates this trigger.")]
    public string playerTag = "Player";

    [Tooltip("If checked, the breathing experience only triggers once.")]
    public bool triggerOnce = true;

    bool hasTriggered;

    void Start()
    {
        if (orb == null) FindOrb();

        if (breathingHaptic != null)
            breathingHaptic.loop = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;
        if (!other.CompareTag(playerTag)) return;

        if (orb == null) FindOrb();

        if (orb != null)
        {
            hasTriggered = true;

            // Play haptic clip once.
            if (breathingHaptic != null)
                breathingHaptic.Play();

            Transform playerRoot = GetPlayerRoot(other);

            orb.StartBreathingExperience(
                breathingAudio,
                customDuration,
                playerRoot
            );
        }
    }

    Transform GetPlayerRoot(Collider other)
    {
        var cc = other.GetComponentInParent<CharacterController>();
        if (cc != null) return cc.transform;

        if (other.attachedRigidbody != null)
            return other.attachedRigidbody.transform;

        return other.transform;
    }

    void FindOrb()
    {
#if UNITY_2023_1_OR_NEWER
        orb = FindFirstObjectByType<OrbFollow>();
#else
        orb = FindObjectOfType<OrbFollow>();
#endif
    }
}
