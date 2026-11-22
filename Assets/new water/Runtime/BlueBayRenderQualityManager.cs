using UnityEngine;

namespace GoodWater
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Good Water/Blue Bay Render Quality Manager")]
    public sealed class BlueBayRenderQualityManager : MonoBehaviour
    {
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
