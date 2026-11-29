using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoodWater
{
    // The standalone beach scene has no resort island loader to activate its clock.
    [RequireComponent(typeof(IslandEnvironmentManager))]
    public sealed class GoodWaterDayNight : MonoBehaviour, IIslandPreviewEnvironment
    {
        [SerializeField] GoodWaterSurface ocean;
        [Tooltip("Open the clock in a standalone scene. Arrival opens it when entering the island.")]
        [SerializeField] bool standaloneClock = true;
        IslandEnvironmentManager environment;
        Camera skyCamera;
        RenderTexture skyCube;
        float capturedHour;
        float lastSkyCapture;
        bool captured;

        void OnEnable()
        {
            environment = GetComponent<IslandEnvironmentManager>();
            if (environment.DayNight == null || !environment.DayNight.Sun || !environment.DayNight.Moon)
            {
                Debug.LogError("Assign the beach day/night controller, sun and moon before enabling the clock.", this);
                enabled = false;
                return;
            }
            if (standaloneClock) environment.ActivateLighting();
        }

        public void ConfigurePreview(Camera camera)
        {
            if (ocean) ocean.PreviewCamera = camera;
        }

        void LateUpdate()
        {
            if (!environment.LightingActive) return;
            var clock = environment.DayNight;
            var mainLight = clock.Sun.intensity > 0f ? clock.Sun : clock.Moon;
            if (RenderSettings.sun != mainLight) RenderSettings.sun = mainLight;
            var sky = RenderSettings.skybox;
            float budget = ocean ? ocean.Budget : 1f;
            bool cloudsMoved = clock.Hour != capturedHour && sky && sky.IsKeywordEnabled("_ISLAND_CUMULUS") &&
                Time.unscaledTime - lastSkyCapture >= 0.75f/budget &&
                (sky.GetFloat("_CloudSpeed") > 0 || sky.GetFloat("_CloudLifeSeconds") > 0);
            if (!ocean || (captured && !cloudsMoved && Mathf.Abs(Mathf.DeltaAngle(capturedHour * 15f, clock.Hour * 15f)) < 1.5f/budget))
                return;

            if (!skyCamera)
            {
                var go = new GameObject("GoodWater sky capture") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(transform, false);
                skyCamera = go.AddComponent<Camera>();
                skyCamera.enabled = false;
                skyCamera.clearFlags = CameraClearFlags.Skybox;
                skyCamera.cullingMask = 0;
                skyCamera.allowMSAA = false;
                skyCamera.allowHDR = true;
                skyCube = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) {
                    name = "GoodWater day-night sky", hideFlags = HideFlags.HideAndDontSave,
                    dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
                };
                skyCube.Create();
            }

            if (skyCamera.RenderToCubemap(skyCube))
            {
                skyCube.GenerateMips();
                ocean.DayNightSky = skyCube;
                capturedHour = clock.Hour;
                lastSkyCapture = Time.unscaledTime;
                captured = true;
            }
        }

        void OnDisable()
        {
            if (standaloneClock && environment) environment.DeactivateLighting();
            if (ocean) ocean.DayNightSky = null;
            if (skyCamera) Destroy(skyCamera.gameObject);
            if (skyCube)
            {
                skyCube.Release();
                Destroy(skyCube);
            }
            skyCamera = null;
            skyCube = null;
            captured = false;
        }
    }
}
