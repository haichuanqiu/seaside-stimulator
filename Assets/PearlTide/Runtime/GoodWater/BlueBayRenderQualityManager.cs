using System.Collections.Generic;
using UnityEngine;

namespace PearlWater
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Good Water/Blue Bay Render Quality Manager")]
    public sealed class BlueBayRenderQualityManager : MonoBehaviour
    {
        readonly Dictionary<Material, Material> denseGrass = new();
        bool denseGrassActive;

        void LateUpdate()
        {
            if (PearlTide.Presentation.IslandWalkMode.DenseGrass != denseGrassActive)
                SetDenseGrass(PearlTide.Presentation.IslandWalkMode.DenseGrass);
        }

        void OnDisable()
        {
            if (denseGrassActive) SetDenseGrass(false);
        }

        void SetDenseGrass(bool enabledTier)
        {
            denseGrassActive = enabledTier;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var first = renderer.sharedMaterial;
                if (!first || first.shader.name != "PearlTide/GoodWater/Island Meadow") continue;
                var layers = renderer.sharedMaterials;
                if (enabledTier && layers.Length == 2 && layers[1] && layers[1].GetFloat("_CompanionTufts") == 1)
                    renderer.sharedMaterials = new[] { first, layers[1], ExtraLayer(first), ExtraLayer(layers[1]) };
                else if (!enabledTier && layers.Length == 4 && denseGrass.TryGetValue(first, out var extra) && layers[2] == extra)
                    renderer.sharedMaterials = new[] { first, layers[1] };
            }
            if (enabledTier) return;
            foreach (var material in denseGrass.Values) Destroy(material);
            denseGrass.Clear();
        }

        Material ExtraLayer(Material source)
        {
            if (denseGrass.TryGetValue(source, out var layer)) return layer;
            layer = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            layer.SetFloat("_CompanionTufts", source.GetFloat("_CompanionTufts") + 2);
            const float extraLayerHeightScale = .95f;
            layer.SetFloat("_Height", source.GetFloat("_Height") * extraLayerHeightScale);
            denseGrass.Add(source, layer);
            return layer;
        }

        [Header("Environment rendering budget")]
        [Range(.125f,1f), Tooltip("Fraction of the original reflection pixel count and environment update/sample budgets.")]
        public float renderBudget = 1f;
        [Header("Water reflections")]
        [Range(0,1)] public float reflectionStylization = .8f;
        [Range(.05f,.85f)] public float reflectionThreshold = .23f;

        [Header("Overview")]
        public GoodWaterSurface.AtlasResolution causticAtlas = GoodWaterSurface.AtlasResolution.Medium1024;
        [Range(8, 60)] public int causticUpdatesPerSecond = 18;
        [Range(0, 8), Tooltip("Sun-shadow samples along the underwater light path. Zero uses uniform scattering.")]
        public int overviewScatterSamples = 1;

        [Header("Walk In")]
        public GoodWaterSurface.ClosePrecision visibleCaustics = GoodWaterSurface.ClosePrecision.High;
        [Range(1, 8)] public int walkScatterSamples = 4;
        [Range(0, 2)] public float foamRelief = 1;
        [Tooltip("Extra shore history around the walk camera. The island-wide foam history continues in both modes.")]
        public bool detailedStrandedFoam = true;
        public GoodWaterSurface.AtlasResolution foamResolution = GoodWaterSurface.AtlasResolution.Medium1024;
        [Range(8, 40)] public int foamCoverageMetres = 16;
        [Range(12, 60)] public int foamUpdatesPerSecond = 30;
    }
}
