using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProceduralGrass;
using TerrainTesselationTools;

public static class GenerateSculptedGroundGrass
{
    const string GeneratedFolder = "Assets/ProceduralGrass/Generated/LukasTestGroundGrass";
    const string PrefabPath = "Assets/ProceduralGrass/Demos/DemoAssets/Tiles/GrassTile.prefab";
    const string DefaultGrassPath = "Assets/ProceduralGrass/Demos/DemoAssets/GrassSOs/DefaultGrass.asset";
    const float TileSize = 20f;
    const float PointSpacing = 0.3f;
    const int TextureResolution = 96;
    const float HeightForce = 100f;

    [MenuItem("Tools/Procedural Grass/Generate Lukas Test Ground Grass")]
    public static void Generate()
    {
        var ground = GameObject.Find("Ground - sculpted riverbed and flat clearing sites");
        if (ground == null) throw new Exception("Could not find Ground - sculpted riverbed and flat clearing sites in the open scene.");
        var groundCollider = ground.GetComponent<MeshCollider>();
        if (groundCollider == null || groundCollider.sharedMesh == null)
            throw new Exception("Ground needs its MeshCollider and mesh to generate a fitted height map.");

        var scene = ground.scene;
        var groundBounds = groundCollider.bounds;
        var pathWaterColliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(c => c != groundCollider && IsPathOrWater(c.transform) && c.enabled && c.gameObject.activeInHierarchy)
            .ToList();
        var temporaryMaskColliders = new List<MeshCollider>();
        foreach (var meshFilter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!IsPathOrWater(meshFilter.transform) || meshFilter.sharedMesh == null) continue;
            if (meshFilter.GetComponent<Collider>() != null) continue;
            var meshCollider = meshFilter.gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = meshFilter.sharedMesh;
            temporaryMaskColliders.Add(meshCollider);
            pathWaterColliders.Add(meshCollider);
        }
        Debug.Log($"Grass setup: ground bounds {groundBounds}; path/water colliders found: {pathWaterColliders.Count} ({string.Join(", ", pathWaterColliders.Select(c => c.name).Distinct())})");
        if (pathWaterColliders.Count == 0)
            throw new Exception("No path/water colliders were found. Grass generation stopped to avoid covering paths or water.");

        var previousGeneratedRoot = GameObject.Find("Grass - Generated on Sculpted Ground");
        if (previousGeneratedRoot != null) UnityEngine.Object.DestroyImmediate(previousGeneratedRoot);
        AssetDatabase.DeleteAsset(GeneratedFolder);
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "ProceduralGrass/Generated/LukasTestGroundGrass"));
        AssetDatabase.Refresh();
        var grassSource = AssetDatabase.LoadAssetAtPath<TerrainDecorationSO>(DefaultGrassPath);
        if (grassSource == null) throw new Exception("Could not load DefaultGrass settings asset.");
        var grassSettings = UnityEngine.Object.Instantiate(grassSource);
        grassSettings.name = "Lukas Test Ground Grass Settings";
        grassSettings.spacingAtMaxDensity = PointSpacing;
        AssetDatabase.CreateAsset(grassSettings, GeneratedFolder + "/LukasTestGroundGrassSettings.asset");
        AssetDatabase.SaveAssets();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new Exception("Could not load the GrassTile prefab.");
        var parent = new GameObject("Grass - Generated on Sculpted Ground");
        Undo.RegisterCreatedObjectUndo(parent, "Generate grass on sculpted ground");
        SceneManager.MoveGameObjectToScene(parent, scene);
        parent.transform.position = Vector3.zero;

        // Retire the earlier single 10 m trial tile and the invalid root renderer.
        foreach (var old in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (old == parent || old.scene != scene) continue;
            if (old.name == "GrassTile") old.SetActive(false);
            if (old.name == "GrassRenderer" && old.transform.parent == null) old.SetActive(false);
        }

        float minX = groundBounds.min.x;
        float maxX = groundBounds.max.x;
        float minZ = groundBounds.min.z;
        float maxZ = groundBounds.max.z;
        int tilesX = Mathf.CeilToInt((maxX - minX) / TileSize);
        int tilesZ = Mathf.CeilToInt((maxZ - minZ) / TileSize);
        int made = 0, empty = 0, samples = 0, excluded = 0;
        var ray = new Ray(new Vector3(0, groundBounds.max.y + 100f, 0), Vector3.down);
        float maxDistance = groundBounds.size.y + 200f;

        for (int tx = 0; tx < tilesX; tx++)
        for (int tz = 0; tz < tilesZ; tz++)
        {
            float x0 = minX + tx * TileSize;
            float z0 = minZ + tz * TileSize;
            float width = Mathf.Min(TileSize, maxX - x0);
            float depth = Mathf.Min(TileSize, maxZ - z0);
            int res = TextureResolution;
            var heights = new Color[res * res];
            var mask = new Color[res * res];
            int valid = 0;
            for (int py = 0; py < res; py++)
            for (int px = 0; px < res; px++)
            {
                float x = x0 + (px + 0.5f) / res * width;
                float z = z0 + (py + 0.5f) / res * depth;
                ray.origin = new Vector3(x, groundBounds.max.y + 100f, z);
                int i = py * res + px;
                if (!groundCollider.Raycast(ray, out RaycastHit groundHit, maxDistance))
                {
                    heights[i] = Color.black;
                    mask[i] = Color.black;
                    continue;
                }
                samples++;
                heights[i] = new Color(Mathf.Clamp01(groundHit.point.y / HeightForce), 0, 0, 1);
                bool blocked = false;
                foreach (var obstacle in pathWaterColliders)
                {
                    if (obstacle.Raycast(ray, out RaycastHit obstacleHit, maxDistance) && obstacleHit.point.y >= groundHit.point.y - 0.08f)
                    { blocked = true; break; }
                }
                if (blocked) { excluded++; mask[i] = Color.black; }
                else { valid++; mask[i] = Color.white; }
            }
                float paddingMeters = 0.8f;
                Color[] originalMask = (Color[])mask.Clone();
                float paddingSquared = paddingMeters * paddingMeters;

                int paddingX = Mathf.CeilToInt(paddingMeters / width * res);
                int paddingZ = Mathf.CeilToInt(paddingMeters / depth * res);

                for (int py = 0; py < res; py++)
                    for (int px = 0; px < res; px++)
                    {
                        int sourceIndex = py * res + px;

                        // Black pixels are obstacles or areas outside the ground.
                        if (originalMask[sourceIndex].r > 0.5f)
                            continue;

                        for (int dz = -paddingZ; dz <= paddingZ; dz++)
                            for (int dx = -paddingX; dx <= paddingX; dx++)
                            {
                                float offsetX = dx * width / res;
                                float offsetZ = dz * depth / res;

                                if (offsetX * offsetX + offsetZ * offsetZ > paddingSquared)
                                    continue;

                                int targetX = px + dx;
                                int targetY = py + dz;

                                if (targetX >= 0 && targetX < res &&
                                    targetY >= 0 && targetY < res)
                                {
                                    mask[targetY * res + targetX] = Color.black;
                                }
                            }
                    }

                // Recount allowed pixels after expanding the mask.
                valid = 0;
                for (int i = 0; i < mask.Length; i++)
                {
                    if (mask[i].r > 0.5f)
                        valid++;
                }
                if (valid < 4) { empty++; continue; }

            var hTex = new Texture2D(res, res, TextureFormat.RGBA32, false, true) { name = $"Height_{tx}_{tz}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            hTex.SetPixels(heights); hTex.Apply(false, false);
            var mTex = new Texture2D(res, res, TextureFormat.RGBA32, false, true) { name = $"Mask_{tx}_{tz}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            mTex.SetPixels(mask); mTex.Apply(false, false);
            AssetDatabase.CreateAsset(hTex, $"{GeneratedFolder}/Height_{tx}_{tz}.asset");
            AssetDatabase.CreateAsset(mTex, $"{GeneratedFolder}/Mask_{tx}_{tz}.asset");

            var tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            tile.name = $"GrassTile_{tx:D2}_{tz:D2}";
            Undo.RegisterCreatedObjectUndo(tile, "Generate grass tile");
            tile.transform.SetParent(parent.transform, true);
            tile.transform.position = new Vector3(x0 + width * 0.5f, 0, z0 + depth * 0.5f);
            tile.transform.localScale = new Vector3(width / 10f, 1f, depth / 10f);
            var baseRenderer = tile.GetComponent<MeshRenderer>();
            if (baseRenderer != null) baseRenderer.enabled = false;
            var birdView = tile.GetComponent<BirdViewUVCalculator>();
            birdView.enabled = true;
            birdView.SetTexture(hTex);
            birdView.SetTerrainHeightForce(HeightForce);
            birdView.CalculateBirdViewUVs();
            var decorated = tile.GetComponent<TerrainTileDecorated>();
            var serialized = new SerializedObject(decorated);
            var decorations = serialized.FindProperty("tileDecorations");
            var item = decorations.GetArrayElementAtIndex(0);
            item.FindPropertyRelative("terrainDecorationSO").objectReferenceValue = grassSettings;
            item.FindPropertyRelative("terrainDecorationsMask").objectReferenceValue = mTex;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var grassRenderer = tile.GetComponentInChildren<GrassRenderer>(true);
            var grassRendererSerialized = new SerializedObject(grassRenderer);
            grassRendererSerialized.FindProperty("generatePointsAtRuntime").boolValue = true;
            grassRendererSerialized.ApplyModifiedPropertiesWithoutUndo();
            grassRenderer.enabled = true;
            EditorUtility.SetDirty(tile);
            made++;
        }

        foreach (var temporaryCollider in temporaryMaskColliders)
            if (temporaryCollider != null) UnityEngine.Object.DestroyImmediate(temporaryCollider);
        foreach (var temporaryCollider in temporaryMaskColliders)
            if (temporaryCollider != null) UnityEngine.Object.DestroyImmediate(temporaryCollider);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Grass generation complete: {made} tiles, {empty} empty tiles skipped, {samples:N0} ground samples, {excluded:N0} path/water samples masked; spacing {PointSpacing} m.");
        Selection.activeGameObject = parent;
    }

    static bool IsPathOrWater(Transform t)
    {
        for (var current = t; current != null; current = current.parent)
        {
            string n = current.name.ToLowerInvariant();
            if (n.Contains("path") || n.Contains("water") || n.Contains("Wood railing post") || n.Contains("bank")) return true;
        }
        return false;
    }
}








