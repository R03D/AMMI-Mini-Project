using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlaceValleyMountains
{
    const string GroundName = "Ground - sculpted riverbed and flat clearing sites";
    const string CliffFolder = "Assets/Idyllic Fantasy Nature/Prefabs/";
    const string RootName = "Mountain Ring - Valley Surround";
    const int MainRidgeCount = 16;
    const int BackRidgeCount = 8;

    static readonly string[] CliffPaths =
    {
        CliffFolder + "Cliff_01.prefab", CliffFolder + "Cliff_02.prefab",
        CliffFolder + "Cliff_03.prefab", CliffFolder + "Cliff_04.prefab",
        CliffFolder + "Cliff_05.prefab"
    };

    [MenuItem("Tools/Valley/Place Mountain Ring")]
    public static void Place()
    {
        var ground = GameObject.Find(GroundName);
        if (ground == null) throw new Exception("Could not find the sculpted ground in the open scene.");
        var groundCollider = ground.GetComponent<MeshCollider>();
        if (groundCollider == null) throw new Exception("The sculpted ground needs its MeshCollider.");

        var prefabs = new GameObject[CliffPaths.Length];
        for (int i = 0; i < CliffPaths.Length; i++)
        {
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(CliffPaths[i]);
            if (prefabs[i] == null) throw new Exception("Could not load cliff prefab: " + CliffPaths[i]);
        }

        var scene = ground.scene;
        var prior = GameObject.Find(RootName);
        if (prior != null) UnityEngine.Object.DestroyImmediate(prior);
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Place mountain ring");

        Bounds field = groundCollider.bounds;
        float baseRadius = field.extents.magnitude + 10f;
        PlaceRidge(prefabs, root.transform, field, baseRadius, MainRidgeCount, 2.7f, 3.8f, 0);
        PlaceRidge(prefabs, root.transform, field, baseRadius + 23f, BackRidgeCount, 3.2f, 4.6f, 7);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;
        Debug.Log($"Placed {MainRidgeCount + BackRidgeCount} low-poly cliff pieces in two staggered ridges around the valley.");
    }

    static void PlaceRidge(GameObject[] prefabs, Transform root, Bounds field, float radius,
        int count, float minScale, float maxScale, int offset)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (i + offset * 0.5f) * Mathf.PI * 2f / count;
            float jitter = Mathf.Sin((i + offset) * 2.31f) * 3.5f;
            float r = radius + jitter;
            int prefabIndex = (i * 3 + offset) % prefabs.Length;
            var cliff = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prefabIndex], root.gameObject.scene);
            cliff.name = $"ValleyCliff_{offset}_{i + 1:00}";
            cliff.transform.SetParent(root, true);
            float scale = Mathf.Lerp(minScale, maxScale, Mathf.Repeat(i * 0.618f + offset * 0.173f, 1f));
            cliff.transform.localScale = Vector3.one * scale;
            cliff.transform.rotation = Quaternion.Euler(0f, 360f * i / count + i * 23f + offset * 11f, 0f);
            cliff.transform.position = new Vector3(
                field.center.x + Mathf.Sin(angle) * r,
                field.min.y - 1.5f + Mathf.Sin(i * 1.9f + offset) * 1.2f,
                field.center.z + Mathf.Cos(angle) * r);
        }
    }
}
