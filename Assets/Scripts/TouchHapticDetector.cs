
using Oculus.Haptics;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TouchHapticDetector : MonoBehaviour
{
    [SerializeField] private HapticSource touchHaptics;

    private readonly HashSet<Collider> touchingObjects =
        new HashSet<Collider>();

    private void OnTriggerEnter(Collider other)
    {
        // Ignore objects that can be grabbed.
        if (other.GetComponentInParent<XRGrabInteractable>() != null)
            return;

        if (touchingObjects.Add(other))
        {
            if (touchingObjects.Count == 1 && touchHaptics != null)
            {
                touchHaptics.Play();
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (touchingObjects.Remove(other))
        {
            if (touchingObjects.Count == 0 && touchHaptics != null)
            {
                touchHaptics.Stop();
            }
        }
    }

    private void OnDisable()
    {
        touchingObjects.Clear();

        if (touchHaptics != null)
            touchHaptics.Stop();
    }
}
