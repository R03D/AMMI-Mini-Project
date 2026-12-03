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
    const string GroundName = "Ground - sculpted riverbed and flat clearing sites";
    const string GrassRootName = "Grass - Generated on Sculpted Ground";
    const string PrefabPath = "Assets/ProceduralGrass/Demos/DemoAssets/Tiles/GrassTile.prefab";
    const string LukasSettingsPath = "Assets/ProceduralGrass/Generated/LukasTestGroundGrass_20261126_202521/LukasTestGroundGrassSettings.asset";
    const string DefaultGrassPath = "Assets/ProceduralGrass/Demos/DemoAssets/GrassSOs/DefaultGrass.asset";
    const string DemoGrassPath = "Assets/ProceduralGrass/Demos/DemoAssets/GrassSOs/StylizedGrassExamples/2_Stylized/StylizedGrassGreen.asset";
    const float TileSize = 25f;
    const float HeightForce = 100f;

    [MenuItem("Tools/Procedural Grass/Generate Lukas Test Ground Grass")]
    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before generating grass.");

        var scene = SceneManager.GetActiveScene();
        bool isSofik = scene.name == "Sofik";
        int resolution = isSofik ? 256 : 128;
        int heightBorder = isSofik ? 2 : 0;
        float padding = isSofik ? 0.22f : 1.8f;
        var roots = scene.GetRootGameObjects();
        var objects = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(false)).ToArray();
        var ground = objects.SingleOrDefault(item => item.name == GroundName);
        if (ground == null || !ground.TryGetComponent(out MeshFilter groundFilter) || groundFilter.sharedMesh == null)
            throw new InvalidOperationException($"Could not find the ground mesh '{GroundName}' in {scene.name}.");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var settings = AssetDatabase.LoadAssetAtPath<TerrainDecorationSO>(LukasSettingsPath);
        var defaultSettings = settings == null;
        if (defaultSettings)
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TerrainDecorationSO>(DefaultGrassPath);
            if (fallback == null)
                throw new InvalidOperationException("Could not load the Lukas or default grass settings.");
            settings = Object.Instantiate(fallback);
            settings.spacingAtMaxDensity = 0.3f;
        }
        if (prefab == null)
            throw new InvalidOperationException("Could not load the GrassTile prefab.");

        var tempColliders = new List<MeshCollider>();
        var tilesCreated = 0;
        var excluded = 0;
        var groundSamples = 0;
        var generatedFolder = string.Empty;
        GameObject parent = null;
        try
        {
            var groundCollider = GetSamplingCollider(groundFilter, tempColliders);
            var paths = objects.Where(IsPathOrWater).ToArray();
            var surfaces = paths
                .SelectMany(item => item.GetComponents<Collider>())
                .Where(collider => collider.enabled && collider != groundCollider)
                .ToList();
            foreach (var filter in paths.Select(item => item.GetComponent<MeshFilter>()))
            {
                if (filter != null && filter.sharedMesh != null && filter != groundFilter)
                    surfaces.Add(GetSamplingCollider(filter, tempColliders));
            }
            var footprints = CollectFootprints(objects, padding);
            Physics.SyncTransforms();

            var surfaceMasks = surfaces.Distinct().Select(collider => new SurfaceMask(collider)).ToArray();
            if (surfaceMasks.Length == 0)
                throw new InvalidOperationException("No path or water geometry was found. Existing grass was preserved.");
            if (isSofik && (!paths.Any(item => IsStoneWalkway(item.name)) || footprints.Beds == 0 ||
                footprints.Plants == 0 || footprints.Trees == 0 || footprints.Pavilions == 0))
                throw new InvalidOperationException("Could not identify all of Sofik's walkway, flowerbeds, plants, trees, and pavilion.");

            var bounds = groundCollider.bounds;
            // Imported mesh bounds can be slightly larger than an exact tile multiple.
            var tilesX = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / TileSize - 0.0001f));
            var tilesZ = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / TileSize - 0.0001f));
            const string assetRoot = "Assets/ProceduralGrass/Generated";
            var folderName = (scene.name == "Sofik" ? "SofikGrass" : "LukasTestGroundGrass") +
                "_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
            generatedFolder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(assetRoot, folderName));
            if (string.IsNullOrEmpty(generatedFolder))
                throw new IOException("Could not create the grass asset folder.");
            ClumpPorpertiesSO[] clumps = null;
            if (isSofik)
                (settings, clumps) = CreateSofikGrassStyle(settings, prefab, generatedFolder);
            else if (defaultSettings)
                AssetDatabase.CreateAsset(settings, generatedFolder + "/LukasTestGroundGrassSettings.asset");

            parent = new GameObject(GrassRootName);
            SceneManager.MoveGameObjectToScene(parent, scene);
            for (int tx = 0; tx < tilesX; tx++)
            for (int tz = 0; tz < tilesZ; tz++)
            {
                var width = bounds.size.x / tilesX;
                var depth = bounds.size.z / tilesZ;
                var minX = bounds.min.x + tx * width;
                var minZ = bounds.min.z + tz * depth;
                var rect = new Rect(minX, minZ, width, depth);
                if (!SampleTile(rect, groundCollider, bounds, surfaceMasks, footprints.Bounds, resolution, padding, heightBorder,
                        out var heights, out var mask, ref groundSamples, ref excluded))
                    continue;

                var heightTexture = SaveTexture(generatedFolder, $"Height_{tx}_{tz}", resolution + 2 * heightBorder, heights,
                    isSofik ? TextureFormat.RHalf : TextureFormat.RGBA32);
                var maskTexture = SaveTexture(generatedFolder, $"Mask_{tx}_{tz}", resolution, mask);
                AddTile(prefab, scene, parent.transform, settings, rect, $"GrassTile_{tx:D2}_{tz:D2}", heightTexture, maskTexture, clumps, heightBorder);
                tilesCreated++;
            }

            if (tilesCreated == 0 || excluded == 0)
                throw new InvalidOperationException("The generated tiles had no usable grass or exclusion samples; existing grass was preserved.");

            if (isSofik)
                ApplySofikMeadowStyle(scene, parent, tempColliders);

            Debug.Log($"Grass masks in {scene.name}: {surfaceMasks.Length} path/water surfaces, " +
                $"{footprints.Beds} bed footprints, {footprints.Plants} flower/bush footprints, " +
                $"{footprints.Trees} tree footprints, {footprints.Pavilions} pavilion footprints.");
        }
        catch
        {
            if (parent != null)
                Object.DestroyImmediate(parent);
            if (!string.IsNullOrEmpty(generatedFolder) && AssetDatabase.IsValidFolder(generatedFolder))
                AssetDatabase.DeleteAsset(generatedFolder);
            throw;
        }
        finally
        {
            foreach (var collider in tempColliders)
                if (collider != null)
                    Object.DestroyImmediate(collider);
        }

        Undo.RegisterCreatedObjectUndo(parent, "Replace grass on sculpted ground");
        var oldGrass = new HashSet<Transform>(objects.Where(IsOldGrass));
        foreach (var item in oldGrass.Where(item => !HasAncestor(item, oldGrass)).ToArray())
        {
            // Imported grass belongs to the shared FBX. Turn it off on this scene instance.
            if (PrefabUtility.IsPartOfPrefabInstance(item.gameObject))
            {
                Undo.RecordObject(item.gameObject, "Remove old grass from scene");
                item.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item.gameObject);
            }
            else
                Undo.DestroyObjectImmediate(item.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException($"Could not save {scene.name}.");
        Selection.activeGameObject = parent;
        Debug.Log($"Grass generation complete for {scene.name}: {tilesCreated} tiles, " +
            $"{groundSamples:N0} ground samples, {excluded:N0} blocked samples, {oldGrass.Count} old grass objects found.");
    }

    static MeshCollider GetSamplingCollider(MeshFilter filter, List<MeshCollider> temporary)
    {
        if (filter.TryGetComponent(out MeshCollider existing) && existing.enabled && existing.sharedMesh == filter.sharedMesh)
            return existing;
        var collider = filter.gameObject.AddComponent<MeshCollider>();
        temporary.Add(collider);
        collider.sharedMesh = filter.sharedMesh;
        return collider;
    }

    static bool SampleTile(Rect rect, MeshCollider ground, Bounds bounds, SurfaceMask[] surfaces,
        List<Bounds> footprints, int res, float padding, int heightBorder, out Color[] heights, out Color[] mask,
        ref int groundSamples, ref int excluded)
    {
        int heightSize = res + 2 * heightBorder;
        heights = new Color[heightSize * heightSize];
        mask = new Color[res * res];
        var step = new Vector2(rect.width / res, rect.height / res);
        // Keep the padding equally wide in metres, including across grass tile boundaries.
        int padX = Mathf.CeilToInt(padding / step.x);
        int padZ = Mathf.CeilToInt(padding / step.y);
        float paddingX = padX * step.x;
        float paddingZ = padZ * step.y;
        var padded = Rect.MinMaxRect(rect.xMin - paddingX, rect.yMin - paddingZ,
            rect.xMax + paddingX, rect.yMax + paddingZ);
        var tileSurfaces = surfaces.Where(surface => OverlapsXZ(padded, surface.Bounds)).ToArray();
        var tileFootprints = footprints.Where(footprint => OverlapsXZ(rect, footprint)).ToArray();
        int columns = res + padX * 2;
        int rows = res + padZ * 2;
        var blockedSurface = new int[(rows + 1) * (columns + 1)];
        float top = bounds.max.y + 100f;
        float rayLength = bounds.size.y + 200f;

        // A summed-area table expands the road and water masks without seam artifacts.
        for (int z = 0; z < rows; z++)
        {
            int rowHits = 0;
            for (int x = 0; x < columns; x++)
            {
                var origin = new Vector3(padded.xMin + (x + 0.5f) * step.x, top,
                    padded.yMin + (z + 0.5f) * step.y);
                foreach (var surface in tileSurfaces)
                {
                    if (ContainsXZ(surface.Bounds, origin.x, origin.z) &&
                        surface.Collider.Raycast(new Ray(origin, Vector3.down), out _, rayLength))
                    {
                        rowHits++;
                        break;
                    }
                }
                int cell = (z + 1) * (columns + 1) + x + 1;
                blockedSurface[cell] = blockedSurface[cell - columns - 1] + rowHits;
            }
        }

        int valid = 0;
        for (int z = 0; z < res; z++)
        for (int x = 0; x < res; x++)
        {
            var origin = new Vector3(rect.xMin + (x + 0.5f) * step.x, top,
                rect.yMin + (z + 0.5f) * step.y);
            int i = z * res + x;
            if (!ground.Raycast(new Ray(origin, Vector3.down), out var groundHit, rayLength))
                continue;

            groundSamples++;
            float height = groundHit.point.y / HeightForce;
            heights[(z + heightBorder) * heightSize + x + heightBorder] =
                new Color(heightBorder > 0 ? height : Mathf.Clamp01(height), 0, 0, 1);
            int stride = columns + 1;
            int start = z * stride + x;
            int end = (z + padZ * 2 + 1) * stride + x;
            int span = padX * 2 + 1;
            bool blocked = blockedSurface[end + span] - blockedSurface[end] -
                blockedSurface[start + span] + blockedSurface[start] > 0;
            if (blocked || tileFootprints.Any(footprint => ContainsXZ(footprint, origin.x, origin.z)))
            {
                excluded++;
                continue;
            }

            mask[i] = Color.white;
            valid++;
        }

        if (valid < 4)
            return false;

        // Share samples across tile edges so blades and surface normals can cross the seam.
        if (heightBorder > 0)
        {
            for (int z = -heightBorder; z < res + heightBorder; z++)
            for (int x = -heightBorder; x < res + heightBorder; x++)
            {
                if (x >= 0 && x < res && z >= 0 && z < res)
                    continue;

                float worldX = Mathf.Clamp(rect.xMin + (x + 0.5f) * step.x, bounds.min.x + 0.001f, bounds.max.x - 0.001f);
                float worldZ = Mathf.Clamp(rect.yMin + (z + 0.5f) * step.y, bounds.min.z + 0.001f, bounds.max.z - 0.001f);
                var ray = new Ray(new Vector3(worldX, top, worldZ), Vector3.down);
                int index = (z + heightBorder) * heightSize + x + heightBorder;
                if (ground.Raycast(ray, out var hit, rayLength))
                    heights[index] = new Color(hit.point.y / HeightForce, 0, 0, 1);
                else
                    heights[index] = heights[(Mathf.Clamp(z, 0, res - 1) + heightBorder) * heightSize +
                        Mathf.Clamp(x, 0, res - 1) + heightBorder];
            }
        }
        return true;
    }

    static Texture2D SaveTexture(string folder, string name, int resolution, Color[] pixels,
        TextureFormat format = TextureFormat.RGBA32)
    {
        var texture = new Texture2D(resolution, resolution, format, false, true)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        if (format == TextureFormat.RHalf)
        {
            var samples = new ushort[pixels.Length];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.FloatToHalf(pixels[i].r);
            texture.SetPixelData(samples, 0);
        }
        else
            texture.SetPixels(pixels);
        texture.Apply(false, false);
        AssetDatabase.CreateAsset(texture, $"{folder}/{name}.asset");
        return texture;
    }

    static (TerrainDecorationSO, ClumpPorpertiesSO[]) CreateSofikGrassStyle(
        TerrainDecorationSO source, GameObject prefab, string folder)
    {
        var demo = AssetDatabase.LoadAssetAtPath<TerrainDecorationSO>(DemoGrassPath);
        if (demo == null)
            throw new InvalidOperationException("The demo's StylizedGrassGreen settings are missing.");

        var decoration = Object.Instantiate(source);
        decoration.name = "Sofik Meadow";
        decoration.proceduralMaterial = demo.proceduralMaterial;
        decoration.spacingAtMaxDensity = demo.spacingAtMaxDensity;
        decoration.jitterAmount = 0.90f;
        var bladeSettings = Object.Instantiate((ProceduralGrassSettingsSO)demo.proceduralSettings);
        bladeSettings.name = "Sofik Meadow Blades";
        bladeSettings.renderSettings = ((ProceduralGrassSettingsSO)source.proceduralSettings).renderSettings;
        bladeSettings.grassSegments = 3;
        bladeSettings.bladeInstanceRadius = 0.11f;
        decoration.proceduralSettings = bladeSettings;
        AssetDatabase.CreateAsset(bladeSettings, folder + "/Sofik Meadow Blades.asset");
        AssetDatabase.CreateAsset(decoration, folder + "/Sofik Meadow.asset");

        var sourceClumps = prefab.GetComponentInChildren<GrassRenderer>(true).GetClumps();
        var clumps = new ClumpPorpertiesSO[sourceClumps.Count];
        for (int i = 0; i < clumps.Length; i++)
        {
            var clump = Object.Instantiate(sourceClumps[i].properties);
            clump.name = "Sofik Meadow Clump " + i;
            clump.height = i == 0 ? 0.12f : 0.23f;
            clump.heightRandom = i == 0 ? 0.10f : 0.14f;
            clump.width = i == 0 ? 0.025f : 0.036f;
            clump.moveToCenter = 0; // Keep grass blades close to the checked, jittered spawn point.
            AssetDatabase.CreateAsset(clump, folder + "/" + clump.name + ".asset");
            clumps[i] = clump;
        }
        return (decoration, clumps);
    }

    static void AddTile(GameObject prefab, Scene scene, Transform parent, TerrainDecorationSO settings,
        Rect rect, string tileName, Texture2D height, Texture2D mask, ClumpPorpertiesSO[] clumps, int heightBorder)
    {
        var tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        tile.transform.SetParent(parent, false);
        tile.name = tileName;
        tile.transform.position = new Vector3(rect.center.x, 0, rect.center.y);
        tile.transform.localScale = new Vector3(rect.width / 10f, 1f, rect.height / 10f);
        var baseRenderer = tile.GetComponent<MeshRenderer>();
        if (baseRenderer != null)
            baseRenderer.enabled = false;

        var birdView = tile.GetComponent<BirdViewUVCalculator>();
        birdView.enabled = true;
        birdView.SetTexture(height);
        birdView.SetTerrainHeightForce(HeightForce);
        birdView.CalculateBirdViewUVs();

        var decorated = new SerializedObject(tile.GetComponent<TerrainTileDecorated>());
        var item = decorated.FindProperty("tileDecorations").GetArrayElementAtIndex(0);
        item.FindPropertyRelative("terrainDecorationSO").objectReferenceValue = settings;
        item.FindPropertyRelative("terrainDecorationsMask").objectReferenceValue = mask;
        decorated.ApplyModifiedPropertiesWithoutUndo();

        var grassRenderer = tile.GetComponentInChildren<GrassRenderer>(true);
        var rendererSettings = new SerializedObject(grassRenderer);
        rendererSettings.FindProperty("generatePointsAtRuntime").boolValue = true;
        rendererSettings.FindProperty("heightTextureBorder").intValue = heightBorder;
        if (clumps != null)
        {
            var clumpList = rendererSettings.FindProperty("clumpOriginPoints");
            for (int i = 0; i < clumps.Length; i++)
                clumpList.GetArrayElementAtIndex(i).FindPropertyRelative("properties").objectReferenceValue = clumps[i];
            rendererSettings.FindProperty("checkMaskAfterJitter").boolValue = true;
        }
        rendererSettings.ApplyModifiedPropertiesWithoutUndo();
        grassRenderer.enabled = true;
        foreach (var component in new Component[] { tile.transform, baseRenderer, birdView, grassRenderer })
            if (component != null)
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        PrefabUtility.RecordPrefabInstancePropertyModifications(tile);
    }

    static (List<Bounds> Bounds, int Beds, int Plants, int Trees, int Pavilions) CollectFootprints(
        IEnumerable<Transform> objects, float padding)
    {
        var bounds = new List<Bounds>();
        int beds = 0, plants = 0, trees = 0, pavilions = 0;
        foreach (var item in objects)
        {
            if (IsPavilion(item.name) && (item.parent == null || !IsPavilion(item.parent.name)))
            {
                var structure = item.GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => renderer.enabled && !HasName(renderer.name, "lantern", "lamp")).ToArray();
                if (structure.Length != 0)
                {
                    var pavilionBounds = structure[0].bounds;
                    foreach (var part in structure)
                        pavilionBounds.Encapsulate(part.bounds);
                    bounds.Add(PaddedFootprint(pavilionBounds, padding));
                    pavilions++;
                }
            }
            var kind = GetFootprintKind(item);
            if (kind == FootprintKind.None)
                continue;

            foreach (var collider in item.GetComponents<Collider>())
            {
                if (kind == FootprintKind.Bed && collider.enabled)
                {
                    bounds.Add(PaddedFootprint(collider.bounds, padding));
                    beds++;
                }
            }

            if (!item.TryGetComponent(out Renderer renderer) || !renderer.enabled)
                continue;
            var footprint = renderer.bounds;
            if (kind == FootprintKind.Tree && !HasName(item.name, "trunk", "bark"))
            {
                // A whole-tree mesh includes its canopy. Keep grass out of the base without clearing the canopy's footprint.
                float radius = Mathf.Clamp(Mathf.Min(footprint.extents.x, footprint.extents.z) * 0.30f, 0.35f, 1.6f);
                footprint = new Bounds(item.position, new Vector3(radius * 2, 0, radius * 2));
            }

            bounds.Add(PaddedFootprint(footprint, padding));
            if (kind == FootprintKind.Bed) beds++;
            else if (kind == FootprintKind.Plant) plants++;
            else trees++;
        }

        return (bounds, beds, plants, trees, pavilions);
    }

    static Bounds PaddedFootprint(Bounds bounds, float padding)
    {
        bounds.Expand(new Vector3(padding * 2, 0, padding * 2));
        return bounds;
    }

    static FootprintKind GetFootprintKind(Transform item)
    {
        bool isTree = false;
        for (var current = item; current != null; current = current.parent)
        {
            string name = current.name;
            if (HasName(name, "flowerbed", "flower bed", "plantingarea", "planting area"))
                return FootprintKind.Bed;
            if (HasName(name, "tree", "willow", "trunk", "bark", "cherryblossom", "redwood", "fir_", "pine", "cypress"))
                isTree = true;

            // Cluster objects organize many separate flowers, so classify their individual renderers.
            if (!HasName(name, "flowercluster", "flower cluster") &&
                HasName(name, "flower", "lily", "lilly", "bush", "shrub", "hedge", "fern", "cattail", "lavender", "reed", "viola"))
                return FootprintKind.Plant;
        }

        if (!isTree || HasName(item.name, "leaves", "vine", "light orb", "light_orb"))
            return FootprintKind.None;
        return FootprintKind.Tree;
    }

    static bool IsPathOrWater(Transform item)
    {
        for (var current = item; current != null; current = current.parent)
        {
            string name = current.name;
            if (name == GroundName || HasName(name, "wildflower", "watering can"))
                return false;
            if (IsStoneWalkway(name) || HasName(name, "connecting_paths", "path", "water mesh", "bridge", "road", "riverbank_stones"))
                return true;
        }
        return false;
    }

    static bool IsStoneWalkway(string name) =>
        HasName(name, "path_stone", "path stone", "walkway", "stepping stone");

    static bool IsPavilion(string name) => HasName(name, "japanesegazebo", "pavilion");

    static bool IsOldGrass(Transform item)
    {
        string name = item.name;
        return name == GrassRootName || HasName(name, "grass_lod_tiles") ||
            name.StartsWith("GrassTile", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Grass_", StringComparison.OrdinalIgnoreCase) ||
            (name == "GrassRenderer" && item.parent == null);
    }

    static bool HasAncestor(Transform item, HashSet<Transform> objects)
    {
        for (var parent = item.parent; parent != null; parent = parent.parent)
            if (objects.Contains(parent))
                return true;
        return false;
    }

    static bool HasName(string name, params string[] fragments) =>
        fragments.Any(fragment => name.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0);

    static bool OverlapsXZ(Rect rect, Bounds bounds) =>
        rect.xMin <= bounds.max.x && rect.xMax >= bounds.min.x &&
        rect.yMin <= bounds.max.z && rect.yMax >= bounds.min.z;

    static bool ContainsXZ(Bounds bounds, float x, float z) =>
        x >= bounds.min.x && x <= bounds.max.x && z >= bounds.min.z && z <= bounds.max.z;

    enum FootprintKind { None, Bed, Plant, Tree }

    readonly struct SurfaceMask
    {
        public readonly Collider Collider;
        public readonly Bounds Bounds;

        public SurfaceMask(Collider collider)
        {
            Collider = collider;
            Bounds = collider.bounds;
        }
    }
}
