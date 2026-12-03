using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProceduralGrass;
using TerrainTesselationTools;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

static class BuildSofikQuest
{
    const string ScenePath = "Assets/Scenes/Sofik.unity";
    const string TrunkMeshesPath = "Assets/Scenes/Sofik/Sofik Tree Trunk Colliders.asset";
    const string DemoGrassPath = "Assets/ProceduralGrass/Demos/DemoAssets/GrassSOs/StylizedGrassExamples/2_Stylized/StylizedGrassGreen.asset";
    const string PendingKey = "SofikQuest.PendingBuild";
    const string Archive = @"C:\Users\Lukas\Documents\Codex\2026-12-03\he\outputs\Sofik-Quest3S-Haptics.apk";
    const string Staging = @"C:\Users\Lukas\Documents\Codex\2026-12-03\he\work\Sofik-Quest3S-Haptics-staging.apk";

    [MenuItem("Tools/Sofik/Prepare Trees, Bake and Build Quest APK")]
    static void Prepare()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || Lightmapping.isRunning || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open Sofik in Edit Mode and wait for any active bake.");
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            throw new InvalidOperationException("Android build support is unavailable.");

        AddMissingTreeColliders(scene);
        ApplyDemoDensity(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save Sofik before baking.");

        PrepareSofikLighting.PrepareAndBake();
        Lightmapping.bakeCompleted += QueueBuild;
        Lightmapping.bakeCancelled += CancelBuild;
    }

    static void AddMissingTreeColliders(Scene scene)
    {
        var trees = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>())
            .Where(item => TreeName(item.name) && !HasTreeParent(item)).ToArray();
        if (trees.Length == 0)
            throw new InvalidOperationException("No trees found in Sofik.");

        var barkMeshes = new Dictionary<Mesh, Vector3[]>();
        int exact = 0;
        int proxies = 0;
        int existing = 0;
        Mesh firstAsset = AssetDatabase.LoadAssetAtPath<Mesh>(TrunkMeshesPath);
        foreach (var tree in trees)
        {
            if (tree.GetComponentsInChildren<MeshCollider>().Any(item => item.enabled && !item.isTrigger && item.sharedMesh != null))
            {
                existing++;
                continue;
            }

            var filters = tree.GetComponentsInChildren<MeshFilter>()
                .Where(filter => filter.sharedMesh != null && filter.TryGetComponent(out MeshRenderer renderer) && renderer.enabled)
                .ToArray();
            if (filters.Length == 0)
                throw new InvalidOperationException($"Could not find a mesh on {tree.name}.");

            // Prefer a separate trunk mesh. Keep canopies on fused models out of the collider.
            var bark = filters.FirstOrDefault(filter =>
                (HasName(filter.name, "trunk", "bark") || HasName(filter.sharedMesh.name, "trunk", "bark")) &&
                EditorUtility.IsPersistent(filter.sharedMesh));
            if (bark != null)
            {
                var collider = Undo.AddComponent<MeshCollider>(bark.gameObject);
                collider.sharedMesh = bark.sharedMesh;
                exact++;
                continue;
            }

            var trunkMesh = MakeTrunkProxy(tree, filters, barkMeshes);
            if (firstAsset == null)
            {
                AssetDatabase.CreateAsset(trunkMesh, TrunkMeshesPath);
                firstAsset = trunkMesh;
            }
            else
                AssetDatabase.AddObjectToAsset(trunkMesh, firstAsset);

            var host = new GameObject("Tree Trunk Collider") { layer = tree.gameObject.layer };
            Undo.RegisterCreatedObjectUndo(host, "Add tree mesh collider");
            host.transform.SetParent(tree, false);
            var proxyCollider = Undo.AddComponent<MeshCollider>(host);
            proxyCollider.sharedMesh = trunkMesh;
            proxies++;
        }

        int covered = trees.Count(tree => tree.GetComponentsInChildren<MeshCollider>()
            .Any(collider => collider.enabled && !collider.isTrigger && collider.sharedMesh != null));
        if (covered != trees.Length)
            throw new InvalidOperationException($"Only {covered} of {trees.Length} trees have working mesh colliders.");
        Debug.Log($"Sofik collision coverage: {covered}/{trees.Length} trees; {existing} existing, {exact} trunk meshes and {proxies} low-poly trunk proxies added.");
    }

    static Mesh MakeTrunkProxy(Transform tree, MeshFilter[] filters, Dictionary<Mesh, Vector3[]> cache)
    {
        var vertices = new List<Vector3>();
        var barkFilters = filters.Where(filter => HasName(filter.name, "trunk", "bark") ||
            HasName(filter.sharedMesh.name, "trunk", "bark")).ToArray();
        foreach (var filter in barkFilters.Length > 0 ? barkFilters : filters)
        {
            var mesh = filter.sharedMesh;
            if (!cache.TryGetValue(mesh, out var positions))
            {
                using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var native = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
                data[0].GetVertices(native);
                positions = native.ToArray();
                cache.Add(mesh, positions);
            }
            foreach (var point in positions)
                vertices.Add(filter.transform.TransformPoint(point));
        }

        float bottom = vertices.Min(point => point.y);
        float height = vertices.Max(point => point.y) - bottom;
        var ring = vertices.Where(point => point.y <= bottom + Mathf.Clamp(height * 0.025f, 0.025f, 0.12f)).ToArray();
        var center = new Vector3(ring.Average(point => point.x), bottom - 0.02f, ring.Average(point => point.z));
        var radii = vertices.Where(point => point.y > bottom + 0.08f && point.y <= bottom + Mathf.Min(1.25f, height * 0.24f))
            .Select(point => new Vector2(point.x - center.x, point.z - center.z).magnitude)
            .OrderBy(radius => radius).ToArray();
        float baseRadius = radii.Length == 0
            ? ring.Max(point => new Vector2(point.x - center.x, point.z - center.z).magnitude)
            : radii[Mathf.FloorToInt((radii.Length - 1) * 0.70f)];
        baseRadius = Mathf.Clamp(baseRadius, 0.08f, 0.85f);
        float colliderHeight = Mathf.Clamp(height * 0.44f, 0.75f, 4f);

        const int sides = 8;
        var points = new Vector3[sides * 2 + 2];
        var indices = new List<int>(sides * 12);
        points[points.Length - 2] = tree.InverseTransformPoint(center);
        points[points.Length - 1] = tree.InverseTransformPoint(center + Vector3.up * colliderHeight);
        for (int i = 0; i < sides; i++)
        {
            float angle = i * 2 * Mathf.PI / sides;
            var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            points[i] = tree.InverseTransformPoint(center + direction * baseRadius);
            points[i + sides] = tree.InverseTransformPoint(center + Vector3.up * colliderHeight + direction * baseRadius * 0.72f);
            int next = (i + 1) % sides;
            indices.AddRange(new[] { i, i + sides, next, next, i + sides, next + sides,
                points.Length - 2, i, next, points.Length - 1, next + sides, i + sides });
        }

        var meshAsset = new Mesh { name = tree.name + " Trunk Collider" };
        meshAsset.vertices = points;
        meshAsset.SetTriangles(indices, 0);
        meshAsset.RecalculateBounds();
        return meshAsset;
    }

    static void ApplyDemoDensity(Scene scene)
    {
        var demo = AssetDatabase.LoadAssetAtPath<TerrainDecorationSO>(DemoGrassPath);
        if (demo == null)
            throw new InvalidOperationException("Could not find the green grass demo preset.");
        var demoBlades = (ProceduralGrassSettingsSO)demo.proceduralSettings;
        var parent = scene.GetRootGameObjects().Single(root => root.name == "Grass - Generated on Sculpted Ground");
        var tiles = parent.GetComponentsInChildren<TerrainTileDecorated>();
        var sources = new HashSet<TerrainDecorationSO>();
        foreach (var tile in tiles)
        {
            var item = new SerializedObject(tile).FindProperty("tileDecorations").GetArrayElementAtIndex(0);
            sources.Add((TerrainDecorationSO)item.FindPropertyRelative("terrainDecorationSO").objectReferenceValue);
        }

        foreach (var source in sources)
        {
            var blades = (ProceduralGrassSettingsSO)source.proceduralSettings;
            Undo.RecordObject(source, "Match demo grass spacing");
            Undo.RecordObject(blades, "Match demo blades per point");
            source.spacingAtMaxDensity = demo.spacingAtMaxDensity;
            blades.grassBladesPerPoint = demoBlades.grassBladesPerPoint;
            EditorUtility.SetDirty(source);
            EditorUtility.SetDirty(blades);
        }
        Debug.Log($"Sofik grass density: {tiles.Length} tiles, {demoBlades.grassBladesPerPoint} blades per point at {demo.spacingAtMaxDensity:F2} m spacing.");
    }

    static void QueueBuild()
    {
        Lightmapping.bakeCompleted -= QueueBuild;
        Lightmapping.bakeCancelled -= CancelBuild;
        if (Lightmapping.lightingDataAsset == null || LightmapSettings.lightProbes == null)
        {
            Debug.LogError("Sofik Quest build stopped because the bake produced no lighting data.");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        WatchForBuild();
    }

    static void CancelBuild()
    {
        Lightmapping.bakeCompleted -= QueueBuild;
        Lightmapping.bakeCancelled -= CancelBuild;
        Debug.LogError("Sofik Quest build stopped because the bake was cancelled.");
    }

    [InitializeOnLoadMethod]
    static void WatchForBuild()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            EditorApplication.update -= BuildWhenReady;
            EditorApplication.update += BuildWhenReady;
        }
    }

    static void BuildWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || Lightmapping.isRunning)
            return;

        EditorApplication.update -= BuildWhenReady;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Debug.Log("Sofik Quest build: switching Unity to Android.");
            if (!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android, BuildTarget.Android))
            {
                SessionState.EraseBool(PendingKey);
                Debug.LogError("Sofik Quest build could not switch to Android.");
            }
            return;
        }

        SessionState.EraseBool(PendingKey);
        BuildApk();
    }

    [MenuItem("Tools/Sofik/Build Quest APK From Saved Lighting")]
    static void BuildApk()
    {
        bool previousBundle = EditorUserBuildSettings.buildAppBundle;
        bool previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            Debug.Log("Sofik Quest build: starting the Android player build.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Staging,
                target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC
            });

            if (report.summary.result != BuildResult.Succeeded || !File.Exists(Staging))
                throw new InvalidOperationException($"Sofik Android build ended with {report.summary.result}.");

            File.Copy(Staging, Archive, false);
            Debug.Log($"Sofik Quest build succeeded: {Archive} ({new FileInfo(Archive).Length:N0} bytes).");
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
        }
    }

    static bool HasTreeParent(Transform item)
    {
        for (var parent = item.parent; parent != null; parent = parent.parent)
            if (TreeName(parent.name))
                return true;
        return false;
    }

    static bool TreeName(string name) =>
        name.StartsWith("tree_", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Fir_", StringComparison.OrdinalIgnoreCase) ||
        HasName(name, "Weeping willow", "WillowTree", "BroadleafTree",
            "BlossomTree", "CherryBlossom", "DawnRedwood", "PineTree", "OakTree", "Cypress", "PalmTree");

    static bool HasName(string name, params string[] labels) => labels.Any(label =>
        name.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0);
}
