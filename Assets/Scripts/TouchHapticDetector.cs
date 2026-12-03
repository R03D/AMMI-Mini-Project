using System.Collections.Generic;
using Oculus.Haptics;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TouchHapticDetector : MonoBehaviour
{
    [SerializeField] private HapticSource touchHaptics;

    private readonly List<Collider> contacts = new();
    private Transform rigRoot;
    private Collider sensor;
    private bool isPlaying;

    private void Awake()
    {
        var origin = GetComponentInParent<XROrigin>();
        rigRoot = origin != null ? origin.transform : transform.root;
        sensor = GetComponent<Collider>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || sensor == null || touchHaptics == null ||
            other.transform.IsChildOf(rigRoot))
            return;

        // Skip gameplay volumes and grab/cast proxies that surround a physical collider.
        if (other.isTrigger && (other.GetComponent<FlowerSoundTrigger>() == null ||
            other.GetComponentInParent<XRGrabInteractable>() != null))
            return;

        if (!contacts.Contains(other))
            contacts.Add(other);

        SetPlaying(true);
    }

    private void OnTriggerStay(Collider other)
    {
        if (contacts.Contains(other) || sensor == null || !sensor.enabled)
            return;

        if (Physics.ComputePenetration(sensor, sensor.transform.position, sensor.transform.rotation,
                other, other.transform.position, other.transform.rotation, out _, out _))
            OnTriggerEnter(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (contacts.Remove(other) && contacts.Count == 0)
            SetPlaying(false);
    }

    private void FixedUpdate()
    {
        if (contacts.Count == 0)
            return;

        // Unity may omit OnTriggerExit when a collider is disabled or destroyed.
        for (int i = contacts.Count - 1; i >= 0; i--)
        {
            var other = contacts[i];
            if (other == null || !other.enabled || !other.gameObject.activeInHierarchy ||
                !sensor.enabled || !Physics.ComputePenetration(
                    sensor, sensor.transform.position, sensor.transform.rotation,
                    other, other.transform.position, other.transform.rotation, out _, out _))
                contacts.RemoveAt(i);
        }

        if (contacts.Count == 0)
            SetPlaying(false);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            ClearContacts();
    }

    private void OnDisable() => ClearContacts();

    private void ClearContacts()
    {
        contacts.Clear();
        SetPlaying(false);
    }

    private void SetPlaying(bool playing)
    {
        if (isPlaying == playing || touchHaptics == null)
            return;

        isPlaying = playing;
        if (playing)
        {
            touchHaptics.loop = true;
            touchHaptics.Play();
        }
        else
            touchHaptics.Stop();
    }
}
