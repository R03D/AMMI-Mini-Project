using Oculus.Haptics;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Feedback;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

public class NearFarInteractableHaptics : MonoBehaviour
{
    [SerializeField] private NearFarInteractor interactor;
    [SerializeField] private HapticSource haptics;
    [SerializeField] private TouchHapticDetector touchDetector;

    private void OnEnable()
    {
        if (interactor == null)
            return;

        // This interactor uses the touch loop and far pulse instead of the prefab's hover and grab impulses.
        if (interactor.TryGetComponent<SimpleHapticFeedback>(out var defaultFeedback))
            defaultFeedback.enabled = false;

        interactor.selectEntered.AddListener(OnGrabbed);
        interactor.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        if (interactor != null)
        {
            interactor.selectEntered.RemoveListener(OnGrabbed);
            interactor.selectExited.RemoveListener(OnReleased);
        }
        if (haptics != null)
            haptics.Stop();
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (args.interactableObject is not XRGrabInteractable grabbed)
            return;

        // The Toolkit evaluates the far cast only when there is no near target.
        // Its selection region follows the attach offset, which can change during a far grab.
        bool fromFar = interactor.TryGetCurveEndPoint(out _) == EndPointType.ValidCastHit &&
            (touchDetector == null || !touchDetector.IsTouching(grabbed));
        if (touchDetector != null)
            touchDetector.BeginGrab(grabbed);

        if (fromFar && haptics != null && haptics.isActiveAndEnabled)
        {
            haptics.loop = false;
            haptics.Play();
        }
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (touchDetector != null && args.interactableObject is XRGrabInteractable released)
            touchDetector.EndGrab(released);
    }
}
