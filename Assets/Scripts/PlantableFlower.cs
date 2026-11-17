
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PlantableFlower : MonoBehaviour
{
    public string flowerType = "Rose";
    public GameObject growthPrefab;

    private XRGrabInteractable grab;
    private Rigidbody rb;
    private bool planted;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
    }

    void OnTriggerStay(Collider other)
    {
        if (planted || grab == null || grab.isSelected)
            return;

        FlowerBed bed = other.GetComponentInParent<FlowerBed>();

        if (bed != null && bed.TryPlant(this))
            planted = true;
    }

    public void FinishPlanting(Transform parent, Vector3 position)
    {
        transform.SetParent(parent, true);
        transform.position = position;

        if (grab != null)
            grab.enabled = false;

        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }
}

