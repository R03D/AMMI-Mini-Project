using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProceduralGrass;
using TerrainTesselationTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class GenerateSculptedGroundGrass
{
    const int ClumpBlendResolution = 64;
    const float WalkwayHeightFade = 2.4f;

    [MenuItem("Tools/Procedural Grass/Update Sofik Meadow Style")]
    public static void UpdateSofikMeadowStyle()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Sofik" || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open Sofik in Edit Mode before updating its grass.");

        var parent = scene.GetRootGameObjects().SingleOrDefault(item => item.name == GrassRootName);
        if (parent == null)
            throw new InvalidOperationException("Sofik's generated grass is missing.");

        var colliders = new List<MeshCollider>();
        try
        {
            ApplySofikMeadowStyle(scene, parent, colliders);
        }
        finally
        {
            foreach (var collider in colliders)
                if (collider != null)
                    Object.DestroyImmediate(collider);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save Sofik.");
    }

    static void ApplySofikMeadowStyle(Scene scene, GameObject parent, List<MeshCollider> temporary)
    {
        var pathSurfaces = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshFilter>())
            .Where(item => item.sharedMesh != null && IsMeadowWalkway(item.transform))
            .Select(item => new SurfaceMask(GetSamplingCollider(item, temporary))).ToArray();
        if (pathSurfaces.Length == 0)
            throw new InvalidOperationException("Could not find the walkway for Sofik's short grass border.");
        Physics.SyncTransforms();

        var tiles = parent.GetComponentsInChildren<TerrainTileDecorated>();
        var styles = new HashSet<ProceduralGrassSettingsSO>();
        foreach (var tile in tiles)
        {
            var serialized = new SerializedObject(tile);
            var decoration = serialized.FindProperty("tileDecorations").GetArrayElementAtIndex(0);
            var grass = (TerrainDecorationSO)decoration.FindPropertyRelative("terrainDecorationSO").objectReferenceValue;
            var bounds = tile.GetComponent<BirdViewUVCalculator>().GetBirdViewUVs();
            var rect = Rect.MinMaxRect(bounds[0], bounds[1], bounds[2], bounds[3]);
            var pixels = SampleClumpBlend(rect, pathSurfaces);
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(grass)).Replace('\\', '/');
            string name = "Clump Blend " + tile.name;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}.asset");
            if (texture == null)
                texture = SaveTexture(folder, name, ClumpBlendResolution, pixels);
            else
            {
                Undo.RecordObject(texture, "Update meadow clump blend");
                texture.SetPixels(pixels);
                texture.Apply(false, false);
                EditorUtility.SetDirty(texture);
            }

            var extras = decoration.FindPropertyRelative("terrainDecorationsExtraData");
            if (extras.arraySize == 0)
                extras.arraySize = 1;
            extras.GetArrayElementAtIndex(0).objectReferenceValue = texture;
            serialized.ApplyModifiedProperties();
            styles.Add((ProceduralGrassSettingsSO)grass.proceduralSettings);
        }

        foreach (var style in styles)
        {
            Undo.RecordObject(style, "Set olive meadow blade colors");
            style.defaultColorsGradient = MeadowGradient(new Color32(40, 62, 36, 255),
                new Color32(65, 88, 52, 255), new Color32(96, 119, 74, 255));
            style.secondaryColorsGradient = MeadowGradient(new Color32(49, 65, 38, 255),
                new Color32(83, 99, 58, 255), new Color32(116, 131, 80, 255));
            EditorUtility.SetDirty(style);
        }

        Debug.Log($"Sofik meadow style: {tiles.Length} olive grass tiles with height patches and short edges along {pathSurfaces.Length} walkway surfaces.");
    }

    static Gradient MeadowGradient(Color baseColor, Color middle, Color tip)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(baseColor, 0), new GradientColorKey(middle, 0.56f), new GradientColorKey(tip, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        return gradient;
    }

    static bool IsMeadowWalkway(Transform transform)
    {
        for (var item = transform; item != null; item = item.parent)
            if (IsStoneWalkway(item.name) || HasName(item.name, "connecting_paths", "path_network"))
                return true;
        return false;
    }

    static Color[] SampleClumpBlend(Rect rect, SurfaceMask[] surfaces)
    {
        const int size = ClumpBlendResolution;
        var step = new Vector2(rect.width / size, rect.height / size);
        int padX = Mathf.CeilToInt(WalkwayHeightFade / step.x);
        int padZ = Mathf.CeilToInt(WalkwayHeightFade / step.y);
        int width = size + 2 * padX;
        int height = size + 2 * padZ;
        var padded = Rect.MinMaxRect(rect.xMin - padX * step.x, rect.yMin - padZ * step.y,
            rect.xMax + padX * step.x, rect.yMax + padZ * step.y);
        var nearby = surfaces.Where(surface => OverlapsXZ(padded, surface.Bounds)).ToArray();
        var pathHits = new bool[width * height];
        float top = nearby.Length == 0 ? 0 : nearby.Max(surface => surface.Bounds.max.y) + 2;
        float bottom = nearby.Length == 0 ? 0 : nearby.Min(surface => surface.Bounds.min.y) - 2;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            float worldX = padded.xMin + (x + 0.5f) * step.x;
            float worldZ = padded.yMin + (z + 0.5f) * step.y;
            var ray = new Ray(new Vector3(worldX, top, worldZ), Vector3.down);
            foreach (var surface in nearby)
            {
                if (!ContainsXZ(surface.Bounds, worldX, worldZ) ||
                    !surface.Collider.Raycast(ray, out _, top - bottom))
                    continue;

                pathHits[z * width + x] = true;
                break;
            }
        }

        var blend = new Color[size * size];
        float maxDistanceSquared = WalkwayHeightFade * WalkwayHeightFade;
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            float distanceSquared = maxDistanceSquared;
            for (int dz = -padZ; dz <= padZ; dz++)
            for (int dx = -padX; dx <= padX; dx++)
            {
                if (!pathHits[(z + padZ + dz) * width + x + padX + dx])
                    continue;
                float offsetX = dx * step.x;
                float offsetZ = dz * step.y;
                distanceSquared = Mathf.Min(distanceSquared, offsetX * offsetX + offsetZ * offsetZ);
            }

            float worldX = rect.xMin + (x + 0.5f) * step.x;
            float worldZ = rect.yMin + (z + 0.5f) * step.y;
            float noise = Mathf.PerlinNoise(worldX * 0.19f + 13.2f, worldZ * 0.19f + 38.6f) * 0.8f
                + Mathf.PerlinNoise(worldX * 0.47f - 18.1f, worldZ * 0.47f + 4.7f) * 0.2f;
            float patch = Mathf.SmoothStep(0.08f, 0.94f, Mathf.InverseLerp(0.25f, 0.74f, noise));
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.38f, WalkwayHeightFade, Mathf.Sqrt(distanceSquared)));
            float mix = Mathf.Lerp(0.03f, patch, fade);
            blend[z * size + x] = new Color(mix, mix, mix, 1);
        }

        return blend;
    }
}
