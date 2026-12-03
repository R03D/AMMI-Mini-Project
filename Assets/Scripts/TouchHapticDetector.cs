using System.Collections.Generic;
using Oculus.Haptics;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class TouchHapticDetector : MonoBehaviour
{
    [SerializeField] private HapticSource touchHaptics;
    [SerializeField] private HapticSource interactableHaptics;
    [SerializeField] private NearFarInteractor interactor;

    private readonly List<(Collider Collider, XRGrabInteractable Target)> contacts = new();
    private readonly List<XRGrabInteractable> releasedGrabs = new();
    private Transform rigRoot;
    private SphereCollider sensor;
    private HapticSource playingHaptics;

    private void Awake()
    {
        var origin = GetComponentInParent<XROrigin>();
        rigRoot = origin != null ? origin.transform : transform.root;
        sensor = GetComponent<SphereCollider>();
    }

    private void OnTriggerEnter(Collider other) => TrackContact(other);

    private void OnTriggerStay(Collider other) => TrackContact(other);

    private void TrackContact(Collider other)
    {
        if (!SensorIsActive() || other.transform.IsChildOf(rigRoot))
            return;

        foreach (var contact in contacts)
            if (contact.Collider == other)
                return;

        if (!Overlaps(other))
            return;

        contacts.Add((other, GetGrabInteractable(other)));
        RefreshPlayback();
    }

    private XRGrabInteractable GetGrabInteractable(Collider collider)
    {
        var manager = interactor.interactionManager;
        if (manager != null && manager.TryGetInteractableForCollider(collider, out var interactable) &&
            interactable is XRGrabInteractable target && target.colliders.Contains(collider))
            return target;

        return collider.GetComponentInParent<XRGrabInteractable>();
    }

    private void OnTriggerExit(Collider other)
    {
        for (int i = contacts.Count - 1; i >= 0; --i)
        {
            if (contacts[i].Collider != other)
                continue;

            contacts.RemoveAt(i);
            RefreshPlayback();
            return;
        }
    }

    private void FixedUpdate()
    {
        if (!SensorIsActive())
        {
            contacts.Clear();
            releasedGrabs.Clear();
            SetPlaying(null);
            return;
        }

        // Exit callbacks can be skipped when a collider is disabled or destroyed.
        for (int i = contacts.Count - 1; i >= 0; --i)
        {
            var contact = contacts[i];
            if (!Overlaps(contact.Collider))
                contacts.RemoveAt(i);
        }

        for (int i = releasedGrabs.Count - 1; i >= 0; --i)
            if (!IsTouching(releasedGrabs[i]))
                releasedGrabs.RemoveAt(i);

        RefreshPlayback();
    }

    internal bool IsTouching(XRGrabInteractable target)
    {
        if (target == null || !SensorIsActive())
            return false;

        foreach (var collider in target.colliders)
            if (Overlaps(collider))
                return true;

        foreach (var contact in contacts)
            if (contact.Target == target && Overlaps(contact.Collider))
                return true;

        return false;
    }

    internal void BeginGrab(XRGrabInteractable target)
    {
        releasedGrabs.Remove(target);
        RefreshPlayback();
    }

    internal void EndGrab(XRGrabInteractable target)
    {
        // A dropped object can remain inside the sensor for several physics steps.
        if (IsTouching(target))
            releasedGrabs.Add(target);
        else
            contacts.RemoveAll(contact => contact.Target == target);
        RefreshPlayback();
    }

    private bool SensorIsActive() => isActiveAndEnabled && sensor != null && sensor.enabled &&
        interactor != null && interactor.isActiveAndEnabled;

    private bool Overlaps(Collider other) => other != null && other.enabled && other.gameObject.activeInHierarchy &&
        Physics.ComputePenetration(sensor, sensor.transform.position, sensor.transform.rotation,
            other, other.transform.position, other.transform.rotation, out _, out _);

    private void RefreshPlayback()
    {
        HapticSource nextHaptics = null;
        foreach (var contact in contacts)
        {
            if (contact.Target == null)
            {
                nextHaptics = touchHaptics;
                continue;
            }

            if (!releasedGrabs.Contains(contact.Target))
            {
                nextHaptics = interactableHaptics;
                break;
            }
        }
        SetPlaying(nextHaptics);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            contacts.Clear();
            SetPlaying(null);
        }
    }

    private void OnDisable()
    {
        contacts.Clear();
        releasedGrabs.Clear();
        SetPlaying(null);
    }

    private void SetPlaying(HapticSource nextHaptics)
    {
        if (nextHaptics != null && !nextHaptics.isActiveAndEnabled)
            nextHaptics = null;
        if (playingHaptics == nextHaptics)
            return;

        if (playingHaptics != null)
            playingHaptics.Stop();

        playingHaptics = nextHaptics;
        if (playingHaptics != null)
        {
            playingHaptics.loop = true;
            playingHaptics.Play();
        }
    }
}
