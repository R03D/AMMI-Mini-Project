using System;
using System.Collections.Generic;
using System.Linq;
using Oculus.Haptics;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

public static class PrepareSofikLighting
{
    const string LightingPath = "Assets/Scenes/Sofik/Sofik Lighting Settings.lighting";

    [MenuItem("Tools/Sofik/Prepare and Bake Lighting")]
    public static void PrepareAndBake()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Sofik" || EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            throw new InvalidOperationException("Open Sofik in Edit Mode and wait for any active bake to finish.");

        var roots = scene.GetRootGameObjects();
        var lights = roots.SelectMany(root => root.GetComponentsInChildren<Light>())
            .Where(light => light.enabled).ToArray();
        var accents = lights.Where(light => (light.type == LightType.Point || light.type == LightType.Spot) &&
            NamedAncestor(light.transform, "weeping willow", "prefab lamppost", "japanesegazebo", "japaneselantern")).ToArray();
        var directional = lights.Where(light => light.type == LightType.Directional).ToArray();
        var keyLight = RenderSettings.sun != null && directional.Contains(RenderSettings.sun)
            ? RenderSettings.sun : directional.OrderByDescending(light => light.intensity).FirstOrDefault();

        var ground = roots.SelectMany(root => root.GetComponentsInChildren<MeshCollider>())
            .Single(collider => collider.enabled && collider.name == "Ground - sculpted riverbed and flat clearing sites");
        var probes = SampleProbes(ground, accents);
        if (accents.Length == 0 || probes.Length == 0 || keyLight == null)
            throw new InvalidOperationException("Missing Sofik lights, ground probe samples, or key light.");

        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
        if (settings == null)
        {
            settings = Object.Instantiate(Lightmapping.lightingSettings);
            settings.name = "Sofik Lighting Settings";
            AssetDatabase.CreateAsset(settings, LightingPath);
        }
        settings.bakedGI = true;
        settings.lightmapMaxSize = 1024;
        Lightmapping.lightingSettings = settings;
        EditorUtility.SetDirty(settings);

        foreach (var light in accents.Concat(directional.Where(light => light != keyLight)))
        {
            Undo.RecordObject(light, "Bake static Sofik lighting");
            light.lightmapBakeType = LightmapBakeType.Baked;
            if (light.type != LightType.Directional && light.shadows != LightShadows.None)
                light.shadows = LightShadows.Soft;
            PrefabUtility.RecordPrefabInstancePropertyModifications(light);
        }
        MarkEnvironmentForBake(roots);

        var probeHost = FindOrCreate(scene, "Sofik Movement Light Probes");
        if (!probeHost.TryGetComponent(out LightProbeGroup group))
            group = Undo.AddComponent<LightProbeGroup>(probeHost);
        Undo.RecordObject(group, "Bake probes for moving objects");
        group.probePositions = probes;
        group.dering = true;

        int batchCandidates = SetupLilyInstances(scene, roots);
        int probeRenderers = SetupMovingRenderers(roots);
        int farControllers = SetupSecondController(roots);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save Sofik.");

        Debug.Log($"Sofik bake started: {accents.Length} fixed accent lights, {directional.Length - 1} baked directional fills, " +
            $"{probes.Length} probes, {probeRenderers} dynamic scene renderers, {batchCandidates} lily instances, " +
            $"{farControllers} far-grab haptics sources.");
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        Lightmapping.bakeCompleted += OnBakeCompleted;
        if (!Lightmapping.BakeAsync())
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            throw new InvalidOperationException("Unity did not start the Sofik bake.");
        }
    }

    static void OnBakeCompleted()
    {
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        var scene = SceneManager.GetSceneByName("Sofik");
        if (!scene.isLoaded || Lightmapping.lightingDataAsset == null || LightmapSettings.lightProbes == null)
        {
            Debug.LogError("Sofik bake completed without saved lighting and probe data.");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Sofik bake verified: {LightmapSettings.lightmaps.Length} lightmaps, " +
            $"{LightmapSettings.lightProbes.count} baked light probes.");
    }

    static Vector3[] SampleProbes(MeshCollider ground, Light[] accents)
    {
        var bounds = ground.bounds;
        var probes = new List<Vector3>();
        var used = new HashSet<Vector2Int>();
        void AddStack(float x, float z)
        {
            var key = new Vector2Int(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(z * 2));
            if (!used.Add(key))
                return;
            var ray = new Ray(new Vector3(x, bounds.max.y + 40, z), Vector3.down);
            if (!ground.Raycast(ray, out var hit, bounds.size.y + 80))
                return;
            probes.Add(hit.point + Vector3.up * 0.35f);
            probes.Add(hit.point + Vector3.up * 1.15f);
            probes.Add(hit.point + Vector3.up * 2.2f);
        }

        for (float x = bounds.min.x + 2.5f; x < bounds.max.x; x += 5)
        for (float z = bounds.min.z + 2.5f; z < bounds.max.z; z += 5)
            AddStack(x, z);

        foreach (var light in accents)
        {
            var center = light.transform.position;
            AddStack(center.x, center.z);
            AddStack(center.x - 1.25f, center.z);
            AddStack(center.x + 1.25f, center.z);
            AddStack(center.x, center.z - 1.25f);
            AddStack(center.x, center.z + 1.25f);
        }
        return probes.ToArray();
    }

    static void MarkEnvironmentForBake(IEnumerable<GameObject> roots)
    {
        foreach (var renderer in roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()))
        {
            if (!renderer.enabled || renderer.sharedMaterial == null ||
                renderer.sharedMaterial.shader.name == "Custom/GlowingLily" ||
                renderer.GetComponentInParent<XRGrabInteractable>() != null ||
                renderer.GetComponentInParent<Rigidbody>() != null ||
                !NamedAncestor(renderer.transform, "sculpted riverbed", "connecting_paths", "path_stone",
                    "prefab lamppost", "japanesegazebo", "weeping willow"))
                continue;

            var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
            if ((flags & StaticEditorFlags.ContributeGI) == 0)
            {
                Undo.RecordObject(renderer.gameObject, "Include scenery in the Sofik bake");
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags | StaticEditorFlags.ContributeGI);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
            }
        }
    }

    static int SetupLilyInstances(Scene scene, IEnumerable<GameObject> roots)
    {
        var lilies = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
            .Where(renderer => renderer.enabled && renderer.sharedMaterials.Length == 1 &&
                renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name == "Custom/GlowingLily" &&
                renderer.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh != null && mesh.sharedMesh.subMeshCount == 1 &&
                renderer.GetComponentInParent<XRGrabInteractable>() == null &&
                renderer.GetComponentInParent<PlantableFlower>() == null &&
                renderer.GetComponentInParent<Animator>() == null)
            .ToArray();

        foreach (var material in lilies.Select(lily => lily.sharedMaterial).Distinct())
        {
            if (material.enableInstancing)
                continue;
            Undo.RecordObject(material, "Instance shared lily material");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }
        var host = FindOrCreate(scene, "Sofik Lily Batches");
        if (!host.TryGetComponent(out SofikLilyInstances batcher))
            batcher = Undo.AddComponent<SofikLilyInstances>(host);
        var serialized = new SerializedObject(batcher);
        var sources = serialized.FindProperty("lilies");
        sources.arraySize = lilies.Length;
        for (int i = 0; i < lilies.Length; i++)
            sources.GetArrayElementAtIndex(i).objectReferenceValue = lilies[i];
        serialized.ApplyModifiedProperties();
        return lilies.Length;
    }

    static int SetupMovingRenderers(IEnumerable<GameObject> roots)
    {
        var renderers = roots.SelectMany(root => root.GetComponentsInChildren<XRGrabInteractable>())
            .SelectMany(item => item.GetComponentsInChildren<Renderer>(true))
            .Concat(roots.SelectMany(root => root.GetComponentsInChildren<PlantableFlower>())
                .SelectMany(item => item.GetComponentsInChildren<Renderer>(true))).Distinct().ToArray();
        foreach (var renderer in renderers)
        {
            if (renderer.lightProbeUsage == LightProbeUsage.BlendProbes)
                continue;
            Undo.RecordObject(renderer, "Sample baked light probes on moving objects");
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        return renderers.Length;
    }

    static int SetupSecondController(IEnumerable<GameObject> roots)
    {
        var rig = roots.SelectMany(root => root.GetComponentsInChildren<XROrigin>()).FirstOrDefault();
        if (rig == null)
            return 0;
        var farSources = rig.GetComponentsInChildren<NearFarInteractableHaptics>(true);
        var template = farSources.Select(source => source.GetComponent<HapticSource>()).FirstOrDefault(source => source != null);
        if (template == null)
            return 0;

        int count = 0;
        foreach (var interactor in rig.GetComponentsInChildren<NearFarInteractor>(true))
        {
            if (!NamedAncestor(interactor.transform, "left controller", "right controller",
                    "left near-far", "right near-far", "left_nearfarinteractor", "right_nearfarinteractor"))
                continue;
            bool matched = farSources.Any(source =>
                new SerializedObject(source).FindProperty("interactor").objectReferenceValue == interactor);
            if (!matched)
            {
                var host = new GameObject("Far Grab Haptics");
                Undo.RegisterCreatedObjectUndo(host, "Add far grab haptics");
                host.transform.SetParent(interactor.transform, false);
                var haptics = Undo.AddComponent<HapticSource>(host);
                EditorUtility.CopySerialized(template, haptics);
                var output = new SerializedObject(haptics);
                output.FindProperty("_controller").enumValueIndex = NamedAncestor(interactor.transform, "left")
                    ? (int)Controller.Left : (int)Controller.Right;
                output.FindProperty("_loop").boolValue = false;
                output.ApplyModifiedProperties();

                var driver = Undo.AddComponent<NearFarInteractableHaptics>(host);
                var driverSettings = new SerializedObject(driver);
                driverSettings.FindProperty("interactor").objectReferenceValue = interactor;
                driverSettings.FindProperty("haptics").objectReferenceValue = haptics;
                driverSettings.ApplyModifiedProperties();
            }
            count++;
        }
        return count;
    }

    static GameObject FindOrCreate(Scene scene, string name)
    {
        var host = scene.GetRootGameObjects().SingleOrDefault(item => item.name == name);
        if (host != null)
            return host;
        host = new GameObject(name);
        SceneManager.MoveGameObjectToScene(host, scene);
        Undo.RegisterCreatedObjectUndo(host, "Prepare Sofik scene");
        return host;
    }

    static bool NamedAncestor(Transform transform, params string[] labels)
    {
        for (var item = transform; item != null; item = item.parent)
            if (labels.Any(label => item.name.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
        return false;
    }
}
