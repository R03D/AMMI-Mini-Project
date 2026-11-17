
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
    public float growDelay = 0.15f;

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
        Bounds bounds = plantingArea.bounds;
        int count = Mathf.Max(1, totalFlowers);
        int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt((float)count / columns);

        int created = 0;

        for (int row = 0; row < rows && created < count; row++)
        {
            for (int col = 0; col < columns && created < count; col++)
            {
                float x = Mathf.Lerp(
                    bounds.min.x, bounds.max.x,
                    (col + 0.5f) / columns);

                float z = Mathf.Lerp(
                    bounds.min.z, bounds.max.z,
                    (row + 0.5f) / rows);

                Vector3 pos = new Vector3(x, bounds.min.y, z);

                bool occupied = false;
                foreach (Vector3 planted in plantedPositions)
                {
                    if (Vector2.Distance(
                        new Vector2(pos.x, pos.z),
                        new Vector2(planted.x, planted.z)) < 0.2f)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (!occupied)
                {
                    GameObject newFlower =
                        Instantiate(flowerPrefab, pos,
                            Quaternion.Euler(0, Random.Range(0, 360), 0),
                            transform);

                    newFlower.transform.localScale *=
                        Random.Range(0.85f, 1.1f);
                }

                created++;
                yield return new WaitForSeconds(growDelay);
            }
        }
    }
}

