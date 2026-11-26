using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FlowerSoundTrigger : MonoBehaviour
{
    [Header("Lydindstillinger")]
    [Tooltip("Tilføj én eller flere lyde (fx raslen, klokkespil eller små toner).")]
    public AudioClip[] sounds;

    [Range(0f, 1f)]
    [Tooltip("Sandsynligheden for at lyden afspilles (0.5 = 50% chance).")]
    public float playChance = 0.6f;

    [Range(0f, 1f)]
    public float minVolume = 0.7f;
    [Range(0f, 1f)]
    public float maxVolume = 1.0f;

    [Header("Variation & Cooldown")]
    [Tooltip("Små pitch-forskelle får blomsterne til at lyde mere levende.")]
    public float minPitch = 0.85f;
    public float maxPitch = 1.15f;

    [Tooltip("Antal sekunder før denne blomst kan afspille en lyd igen.")]
    public float cooldown = 1.5f;

    [Header("Hvem kan aktivere blomsten?")]
    [Tooltip("Skriv fx 'Player'. Lad feltet være tomt, hvis alt med en Collider må trigge den.")]
    public string requiredTag = "Player";

    private AudioSource audioSource;
    private float lastPlayTime = -999f;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f; // Sætter lyden til 3D, så den kommer fra blomstens placering
    }

    private void OnTriggerEnter(Collider other)
    {
        // Tjek tag (hvis du har angivet et)
        if (!string.IsNullOrEmpty(requiredTag) && !other.CompareTag(requiredTag))
            return;

        // Undgå lydspam, hvis man står og rokker i kanten af blomsten
        if (Time.time < lastPlayTime + cooldown)
            return;

        if (sounds == null || sounds.Length == 0)
            return;

        // "Måske"-faktoren
        if (Random.value <= playChance)
        {
            PlayRandomSound();
            lastPlayTime = Time.time;
        }
    }

    private void PlayRandomSound()
    {
        AudioClip clip = sounds[Random.Range(0, sounds.Length)];
        if (clip == null) return;

        audioSource.pitch = Random.Range(minPitch, maxPitch);
        float volume = Random.Range(minVolume, maxVolume);
        audioSource.PlayOneShot(clip, volume);
    }
}