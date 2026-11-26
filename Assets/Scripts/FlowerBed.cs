
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FlowerBed : MonoBehaviour
{
    public BoxCollider plantingArea;
    public int minimumFlowers = 2;
    public int maximumFlowers = 3;
    public int totalFlowers = 15;
    public float waterNeeded = 2f;
    [Tooltip("Maximum random delay before each flower starts growing.")]
    [Min(0f)] public float growDelay = 0.15f;
    [Min(0.01f)] public float growthDuration = 2f;
    [Range(0.01f, 1f)] public float startingScale = 0.05f;
    [Min(0f)] public float minimumFlowerSpacing = 0.2f;

    private string plantedType;
    private GameObject flowerPrefab;
    private readonly List<Vector3> plantedPositions = new();
    private float waterReceived;
    private bool grown;

    public bool TryPlant(PlantableFlower flower)
    {
        if (grown || plantedPositions.Count >= maximumFlowers)
            return false;

        if (plantedType != null && plantedType != flower.flowerType)
            return false;

        if (flower.growthPrefab == null)
            return false;

        plantedType = flower.flowerType;
        flowerPrefab = flower.growthPrefab;

        Vector3 local = plantingArea.transform.InverseTransformPoint(
            flower.transform.position);

        Vector3 center = plantingArea.center;
        Vector3 half = plantingArea.size * 0.5f;

        local.x = Mathf.Clamp(local.x, center.x - half.x, center.x + half.x);
        local.z = Mathf.Clamp(local.z, center.z - half.z, center.z + half.z);
        local.y = center.y - half.y;

        Vector3 position = plantingArea.transform.TransformPoint(local);
        plantedPositions.Add(position);

        flower.FinishPlanting(transform, position);
        return true;
    }

    public void Water(float amount)
    {
        if (grown || plantedPositions.Count < minimumFlowers)
            return;

        waterReceived += amount;

        if (waterReceived >= waterNeeded)
        {
            grown = true;
            StartCoroutine(GrowFlowers());
        }
    }

    private IEnumerator GrowFlowers()
    {
        int count = Mathf.Max(1, totalFlowers);
        Vector3 center = plantingArea.center;
        Vector3 half = plantingArea.size * 0.5f;

        List<Vector3> occupiedPositions = new(plantedPositions);

        for (int i = 0; i < count; i++)
        {
            bool found = false;
            Vector3 position = Vector3.zero;

            for (int attempt = 0; attempt < 100; attempt++)
            {
                Vector3 local = new Vector3(
                    center.x + Random.Range(-half.x, half.x),
                    center.y - half.y,
                    center.z + Random.Range(-half.z, half.z));

                position = plantingArea.transform.TransformPoint(local);

                bool occupied = false;
                foreach (Vector3 other in occupiedPositions)
                {
                    if (Vector2.Distance(
                        new Vector2(position.x, position.z),
                        new Vector2(other.x, other.z)) < minimumFlowerSpacing)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (!occupied)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                break;

            GameObject newFlower = Instantiate(
                flowerPrefab, position,
                Quaternion.Euler(0, Random.Range(0f, 360f), 0),
                transform);

            Transform flowerTransform = newFlower.transform;
            Vector3 finalScale = flowerTransform.localScale * Random.Range(0.85f, 1.1f);
            flowerTransform.localScale = finalScale * startingScale;
            occupiedPositions.Add(position);

            StartCoroutine(AnimateGrowth(flowerTransform, finalScale,
                Random.Range(0f, Mathf.Max(0f, growDelay)),
                Mathf.Max(0.01f, growthDuration * Random.Range(0.9f, 1.1f))));
        }

        yield break;
    }

    private IEnumerator AnimateGrowth(Transform flower, Vector3 finalScale,
        float delay, float duration)
    {
        Vector3 initialScale = flower.localScale;
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        float elapsed = 0f;
        while (elapsed < duration && flower != null)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            flower.localScale = Vector3.Lerp(initialScale, finalScale, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (flower != null)
            flower.localScale = finalScale;
    }
}


