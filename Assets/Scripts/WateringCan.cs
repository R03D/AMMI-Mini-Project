
using UnityEngine;

public class WateringCan : MonoBehaviour
{
    [Header("Water")]
    public Transform waterSpout;
    public ParticleSystem waterParticles;

    [Header("Pour Settings")]
    public float pourThreshold = 0.4f;
    public float wateringDistance = 2f;
    public float waterRate = 1f;

    private bool pouring;

    void Update()
    {
        if (waterSpout == null || waterParticles == null)
            return;

        // Pour when the spout points downward.
        float downwardAmount =
            Vector3.Dot(waterSpout.forward, Vector3.down);

        pouring = downwardAmount > pourThreshold;

        if (pouring)
        {
            if (!waterParticles.isPlaying)
                waterParticles.Play();

            WaterFlowerbed();
        }
        else
        {
            if (waterParticles.isPlaying)
                waterParticles.Stop();
        }
    }

    void WaterFlowerbed()
    {
        // Check for objects below the spout.
        RaycastHit[] hits = Physics.RaycastAll(
            waterSpout.position,
            waterSpout.forward,
            wateringDistance,
            ~0,
            QueryTriggerInteraction.Collide
        );

        System.Array.Sort(hits,
            (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            // Ignore the watering can's own colliders.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            FlowerBed bed =
                hit.collider.GetComponentInParent<FlowerBed>();

            if (bed != null)
            {
                bed.Water(waterRate * Time.deltaTime);
            }

            // Water stops at the first external surface.
            break;
        }
    }
}

