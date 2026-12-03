using Oculus.Haptics;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class NearFarInteractableHaptics : MonoBehaviour
{
    [SerializeField] private NearFarInteractor interactor;
    [SerializeField] private HapticSource haptics;
    [SerializeField] private float touchDistance = 0.18f;

    private void OnEnable()
    {
        if (interactor != null)
            interactor.selectEntered.AddListener(OnGrabbed);
    }

    private void OnDisable()
    {
        if (interactor != null)
            interactor.selectEntered.RemoveListener(OnGrabbed);
        if (haptics != null)
            haptics.Stop();
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (haptics == null || args.interactableObject is not XRGrabInteractable grabbed)
            return;

        // The interactor's selection region can update after selectEntered, and distant
        // grabs can be configured to attach near the hand. Check the original contact too.
        Vector3 controllerPosition = interactor.transform.position;
        float contactDistanceSquared = touchDistance * touchDistance;
        foreach (var hitbox in grabbed.colliders)
        {
            if (hitbox == null || !hitbox.enabled || !hitbox.gameObject.activeInHierarchy)
                continue;

            Vector3 closest = hitbox is MeshCollider mesh && !mesh.convex
                ? hitbox.bounds.ClosestPoint(controllerPosition)
                : hitbox.ClosestPoint(controllerPosition);
            if ((closest - controllerPosition).sqrMagnitude <= contactDistanceSquared)
                return;
        }

        haptics.loop = false;
        haptics.Play();
    }
}
