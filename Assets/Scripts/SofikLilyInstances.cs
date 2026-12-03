using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class SofikLilyInstances : MonoBehaviour
{
    [SerializeField] private MeshRenderer[] lilies;

    // Smaller batches let Unity cull different parts of the flower field independently.
    private const float GroupSize = 10f;
    private const int BatchLimit = 128;
    private readonly List<MeshRenderer> replaced = new();
    private readonly List<Batch> batches = new();

    private void OnEnable()
    {
        if (!SystemInfo.supportsInstancing || lilies == null)
            return;

        var groups = lilies.Where(IsCompatible).GroupBy(renderer =>
        {
            var center = renderer.bounds.center;
            return (mesh: renderer.GetComponent<MeshFilter>().sharedMesh,
                material: renderer.sharedMaterial, layer: renderer.gameObject.layer,
                renderingLayer: renderer.renderingLayerMask, probeUsage: renderer.lightProbeUsage,
                cellX: Mathf.FloorToInt(center.x / GroupSize), cellZ: Mathf.FloorToInt(center.z / GroupSize));
        });

        foreach (var group in groups)
        {
            var renderers = group.ToArray();
            if (renderers.Length < 2)
                continue;

            for (int start = 0; start < renderers.Length; start += BatchLimit)
            {
                int count = Mathf.Min(BatchLimit, renderers.Length - start);
                var transforms = new Matrix4x4[count];
                var bounds = renderers[start].bounds;
                bool cacheProbes = group.Key.probeUsage == LightProbeUsage.BlendProbes &&
                    LightmapSettings.lightProbes != null && LightmapSettings.lightProbes.count > 0;
                var probePositions = cacheProbes ? new Vector3[count] : null;
                for (int i = 0; i < count; i++)
                {
                    var renderer = renderers[start + i];
                    transforms[i] = renderer.localToWorldMatrix;
                    bounds.Encapsulate(renderer.bounds);
                    if (probePositions != null)
                        probePositions[i] = renderer.probeAnchor != null
                            ? renderer.probeAnchor.position : renderer.bounds.center;
                    renderer.enabled = false;
                    replaced.Add(renderer);
                }

                bounds.Expand(0.5f); // Allow for the lily shader's animated sway.
                var parameters = new RenderParams(group.Key.material)
                {
                    layer = group.Key.layer,
                    renderingLayerMask = group.Key.renderingLayer,
                    lightProbeUsage = group.Key.probeUsage,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    worldBounds = bounds
                };
                if (probePositions != null)
                {
                    // The lilies only sway in the shader. Their baked probe positions can be cached.
                    var lighting = new SphericalHarmonicsL2[count];
                    var occlusion = new Vector4[count];
                    LightProbes.CalculateInterpolatedLightAndOcclusionProbes(probePositions, lighting, occlusion);
                    var properties = new MaterialPropertyBlock();
                    properties.CopySHCoefficientArraysFrom(lighting);
                    properties.CopyProbeOcclusionArrayFrom(occlusion);
                    parameters.lightProbeUsage = LightProbeUsage.CustomProvided;
                    parameters.matProps = properties;
                }
                batches.Add(new Batch(parameters, group.Key.mesh, transforms));
            }
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"Sofik lilies: {replaced.Count} renderers batched into {batches.Count} instanced groups.");
#endif
    }

    private static bool IsCompatible(MeshRenderer renderer)
    {
        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
            renderer.sharedMaterial == null || !renderer.sharedMaterial.enableInstancing ||
            renderer.sharedMaterial.shader.name != "Custom/GlowingLily" ||
            (renderer.lightProbeUsage != LightProbeUsage.Off && renderer.lightProbeUsage != LightProbeUsage.BlendProbes))
            return false;

        return renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null &&
            filter.sharedMesh.subMeshCount == 1;
    }

    private void LateUpdate()
    {
        foreach (var batch in batches)
            Graphics.RenderMeshInstanced(batch.Parameters, batch.Mesh, 0, batch.Transforms);
    }

    private void OnDisable()
    {
        foreach (var renderer in replaced)
            if (renderer != null)
                renderer.enabled = true;

        replaced.Clear();
        batches.Clear();
    }

    private readonly struct Batch
    {
        public readonly RenderParams Parameters;
        public readonly Mesh Mesh;
        public readonly Matrix4x4[] Transforms;

        public Batch(RenderParams parameters, Mesh mesh, Matrix4x4[] transforms)
        {
            Parameters = parameters;
            Mesh = mesh;
            Transforms = transforms;
        }
    }
}
