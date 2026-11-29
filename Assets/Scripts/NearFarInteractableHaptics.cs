using Oculus.Haptics;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class NearFarInteractableHaptics : MonoBehaviour
{
    [SerializeField] private NearFarInteractor interactor;
    [SerializeField] private HapticSource haptics;
    [SerializeField] private float touchDistance = 0.18f;

    private bool isPlaying;

    void Update()
    {
        bool shouldPlay = false;

        if (interactor != null)
        {
            foreach (var target in interactor.interactablesHovered)
            {
                Component item = target as Component;
                if (item == null)
                    continue;

                bool isFlower =
                    item.GetComponentInParent<PlantableFlower>() != null;
                bool isWateringCan =
                    item.GetComponentInParent<WateringCan>() != null;

                if (!isFlower && !isWateringCan)
                    continue;

                foreach (Collider hitbox in item.GetComponentsInChildren<Collider>())
                {
                    if (hitbox == null || !hitbox.enabled)
                        continue;

                    Vector3 closestPoint = hitbox.ClosestPoint(interactor.transform.position);
                    if (Vector3.Distance(closestPoint, interactor.transform.position)
                        <= touchDistance)
                    {
                        shouldPlay = true;
                        break;
                    }
                }

                if (shouldPlay)
                    break;
            }
        }

        if (haptics != null && shouldPlay != isPlaying)
        {
            if (shouldPlay)
                haptics.Play();
            else
                haptics.Stop();

            isPlaying = shouldPlay;
        }
    }

    void OnDisable()
    {
        if (haptics != null)
            haptics.Stop();

        isPlaying = false;
    }
}