using Object=UnityEngine.Object;
using PearlTide.Presentation;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PearlWater
{
    /// <summary>Self-contained surface. No project settings, shared materials or global shader state are changed.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
    public sealed class GoodWaterSurface : MonoBehaviour, PearlTide.Presentation.IHolidayTide, PearlTide.Presentation.IIslandSeaSurface, PearlTide.Presentation.ISandTrackSource, PearlTide.Presentation.ISurfaceTagSource, PearlTide.Presentation.IIslandEnvironmentConsumer
    {
        float islandWaveHeight = 1f, islandWaveSpeed = 1f;
        // Optional authored shoreline front, sampled in beach-local world metres and wave-clock seconds.
        public System.Func<Vector2, Vector4, float, float, Vector2> WadingFrontVelocity { get; set; }
        float EffectiveWaveScale => waveScale * islandWaveHeight;
        public void ApplyEnvironment(PearlTide.Presentation.IslandEnvironmentSettings settings)
        {
            islandWaveHeight = settings.waveHeight;
            islandWaveSpeed = settings.waveSpeed;
        }

        public bool HasTag(string tag) => string.Equals(tag, "transparent", System.StringComparison.OrdinalIgnoreCase);
        public enum CausticView { Automatic, Overview, CloseOrFirstPerson }
        public enum AtlasResolution
        {
            [InspectorName("512 × 512")] Low512 = 512,
            [InspectorName("1024 × 1024")] Medium1024 = 1024,
            [InspectorName("2048 × 2048")] High2048 = 2048,
            [InspectorName("4096 × 4096")] Ultra4096 = 4096
        }
        public enum ClosePrecision { Fast = 1, Balanced = 2, High = 3 }
        [Range(0, 2)] public float waveScale = 1f;
        [Range(0, 2)] public float waveSpeed = 0.85f;
        public bool planarReflection = true;
        [Tooltip("Minimum long-edge resolution for planar reflections.")]
        [Range(256, 2048)] public int reflectionResolution = 768;
        [Tooltip("Water must occupy its own layer, excluded from the reflection.")]
        public LayerMask reflectionLayers = ~(1 << 4);
        public bool followCamera = true;
        public Texture2D shoreElevations;
        [Header("Swimming wake")]
        [Tooltip("Minimum seconds between strong swimming ripples. Zero uses continuous forcing.")]
        [Min(0f)] public float swimRippleInterval;
        [Tooltip("Minimum immersed stroke or body travel relative to the water between strong ripples (metres).")]
        [Min(0f)] public float swimRippleSpacing;
        [Header("Shallow water caustics")]
        public CausticView causticView = CausticView.Automatic;
        [Tooltip("World spacing of the seabed light pattern. 2 doubles the spacing between neighbouring bands.")]
        [Range(.5f, 6f)] public float causticPatternScale = 1f;
        [Tooltip("Optional camera that always computes caustics only for visible water pixels.")]
        public Camera firstPersonCamera;
        [Min(1)] public float closeCameraHeight = 14;
        [Tooltip("Fast uses one-sided beam differences. Balanced and High use central differences and refine the sun-ray entry point.")]
        public ClosePrecision closePrecision = ClosePrecision.High;
        public AtlasResolution overviewResolution = AtlasResolution.High2048;
        [Range(8,60)] public int overviewUpdatesPerSecond = 40;
        [Tooltip("Optional terrain transform for islands that resize or offset the original lagoon in X/Z.")]
        public Transform shorelineTerrain;
        [Tooltip("Use the baked shore elevations for breakers and cover the transformed elevation map with sand history.")]
        public bool terrainDrivenShore;

        Vector4 ShoreMapping(Vector3 anchor)
        {
            if (!shorelineTerrain) return new Vector4(0,0,1,1);
            Vector3 origin = shorelineTerrain.position - anchor;
            Vector3 scale = shorelineTerrain.lossyScale;
            return new Vector4(origin.x,origin.z,1f/Mathf.Max(.001f,scale.x),1f/Mathf.Max(.001f,scale.z));
        }

        // Centre, aspect correction and shoreline radius in island-local metres.
        static readonly Vector4 Footprint = new Vector4(.1f,28.34f,1.36f,27.2f);
        static readonly Vector4[] LagoonSwells = {
            new Vector4(.985f,.174f,.37f,14.6f), new Vector4(.574f,.819f,.34f,9.7f),
            new Vector4(-.259f,.966f,.43f,12.8f), new Vector4(-.839f,.545f,.33f,10.2f),
            new Vector4(-.998f,-.070f,.46f,15.4f), new Vector4(-.695f,-.719f,.36f,9.2f),
            new Vector4(.087f,-.996f,.41f,12.1f), new Vector4(.743f,-.669f,.33f,10.8f)
        };
        [Header("Shore and sand")]
        [Range(0f, 0.8f)] public float shoreRunup = 0.35f;
        [Tooltip("Seconds for stranded foam to break up after the sand is exposed.")]
        [Range(0.5f, 8f)] public float strandedFoamLifetime = 3.4f;
        [Tooltip("Seconds for saturated exposed sand to dry."), Min(1f)] public float sandDryTime = 32f;
        [Tooltip("Seconds for a fresh surface film to drain."), Min(0.1f)] public float filmDryTime = 4.5f;
        [Tooltip("Game seconds for a footprint to flatten, independent of the island clock."), Min(0.1f)]
        public float footprintLifetime = 30f;

        /// <summary>Deposit moisture and optional film at a world point. Radius is in metres.
        /// Returns false until initialized or when the centre is outside the shoreline atlas.</summary>
        public bool WriteSandWetness(Vector3 position, float radius, float wetness, float film = 0f)
            => shoreHistory != null && shoreHistory.WriteWetness(position, radius, wetness, film);

        readonly Dictionary<Collider,GoodWaterFootprintAtlas> footprintAtlases = new Dictionary<Collider,GoodWaterFootprintAtlas>();
        Vector2 SandDryTimes => new Vector2(Mathf.Max(1f,sandDryTime),Mathf.Max(.1f,filmDryTime));
        internal bool WriteSandStep(RaycastHit hit, float radius, float depth, float wetness, Vector2 heading, float side)
        {
            if (PearlWebProfile.LowMemory || !hit.collider || radius<=0) return false;
            if (!footprintAtlases.TryGetValue(hit.collider,out var atlas) || !atlas.Valid)
            {
                atlas?.Release();
                atlas = GoodWaterFootprintAtlas.ForGround(hit.collider);
                if (atlas == null) return false;
                footprintAtlases[hit.collider] = atlas;
            }
            atlas.Stamp(hit.point,radius,depth,Mathf.Clamp01(wetness),Time.time,SandDryTimes,heading,side);
            return true;
        }

        void ReleaseFootprints()
        {
            foreach (var atlas in footprintAtlases.Values) atlas.Release();
            footprintAtlases.Clear();
        }

        bool reflectionWasUltra;
        Camera reflectionCamera;
        internal RenderTexture DayNightSky { get; set; }
        Skybox reflectionSky;
        RenderTexture reflectionTexture;
        MeshRenderer surface;
        MaterialPropertyBlock block;
        bool renderingReflection;
        GoodWaterContacts contacts;
        GoodWaterObstacles obstacles;
        GoodWaterShoreHistory shoreHistory;
        BlueBayRenderQualityManager qualityManager;
        Vector4 offshoreReflection;

        float voyageTimeLag;
        public void SetVoyageTimeLag(float seconds) => voyageTimeLag = seconds;

        public void ConfigureOpenSea(PearlTide.Presentation.IIslandSeaSurface source)
        {
            // A detached ocean has no terrain or parent quality manager.
            shorelineTerrain = null;
            terrainDrivenShore = false;
            shoreElevations = null;
            firstPersonCamera = null;
            var settings = ((GoodWaterSurface)source).GetComponentInParent<BlueBayRenderQualityManager>(true);
            offshoreReflection = settings && settings.enabled
                ? new Vector4(settings.reflectionStylization, settings.reflectionThreshold, 0, 0)
                : Vector4.zero;
        }
        internal static bool Ultra => PearlTide.Presentation.IslandWalkMode.UltraQuality;
        internal float Budget => !Ultra && qualityManager && qualityManager.isActiveAndEnabled ? Mathf.Clamp(qualityManager.renderBudget,.125f,1f) : 1f;
        GoodWaterCaustics caustics;
        bool searchedForSand;
        internal Camera PreviewCamera { get; set; }
        Camera walkingCamera;
        GoodWaterCutouts cutouts;
        GoodWaterDivePass divePass;
        Material diveMaterial;
        CharacterController resortWalker;
        PearlTide.Presentation.IslandWalkPlayer resortPlayer;
        readonly GoodWaterSandTracks resortTracks = new GoodWaterSandTracks();
        public PearlTide.Presentation.ISandWalkerTracks CreateWalkerTracks(PhysicsScene physics, float bodyRadius) =>
            new GoodWaterSandTracks.Resident(this, physics, bodyRadius);
        Vector3 previousFoot;
        GoodWaterWadingPatch wadingPatch;
        public float MeanSeaLevel => transform.position.y;
        public float WaveOffset(Vector3 point) => SampleHeight(point) - transform.position.y;

        public void BeginWalk(CharacterController walker, Camera camera)
        {
            resortWalker = walker;
            resortPlayer = walker.GetComponent<PearlTide.Presentation.IslandWalkPlayer>();
            walkingCamera = camera;
            previousFoot = walker.transform.position;
            resortTracks.Reset();
        }

        public void ResetInteraction(PearlTide.Presentation.InteractionReset reason)
        {
            EndWalk();
            if (reason == PearlTide.Presentation.InteractionReset.LayoutRestored)
            {
                ReleaseFootprints();
                contacts = null;
                shoreHistory?.Release();
                shoreHistory = null;
                searchedForSand = false;
            }
        }

        public void EndWalk()
        {
            wadingPatch?.Release();
            wadingPatch = null;
            resortWalker = null;
            resortPlayer = null;
            walkingCamera = null;
            shoreHistory?.ReleaseDetail();
        }

        void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject) || PreviewCamera) return;
            if (contacts == null) contacts = new GoodWaterContacts();
            contacts.Tick(this);
            UpdateSandTracks(Time.deltaTime);
        }

        void UpdateSandTracks(float dt)
        {
            if (resortWalker)
            {
                Vector3 foot = resortWalker.transform.position;
                resortTracks.Record(this, resortWalker, previousFoot, foot, !resortPlayer || !resortPlayer.IsSwimming,
                    waterSteps: resortPlayer != null);
                if (resortWalker.enabled)
                {
                    resortTracks.UpdateMoisture(SampleHeight(foot) - resortWalker.bounds.min.y, dt);
                    var bounds = resortWalker.bounds;
                    float depth = UndisturbedHeight(foot)-bounds.min.y;
                    bool swimming = resortPlayer && resortPlayer.IsSwimming;
                    bool wet = resortPlayer && depth>.012f && depth<bounds.size.y+(swimming ? .12f : 0);
                    Vector2 end = new Vector2(bounds.center.x,bounds.center.z);
                    Vector2 travel = new Vector2(foot.x-previousFoot.x,foot.z-previousFoot.z);
                    if (wet && wadingPatch==null)
                        wadingPatch = new GoodWaterWadingPatch();
                    if (wadingPatch!=null)
                    {
                        float radius = Mathf.Min(bounds.extents.x,bounds.extents.z);
                        float surface = bounds.min.y+depth;
                        Vector3 left = Vector3.zero, right = Vector3.zero;
                        float torso = 0;
                        if (wet && swimming)
                        {
                            left = SwimmingHand(true,surface);
                            right = SwimmingHand(false,surface);
                            torso = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.15f,bounds.max.y-surface))
                                * Mathf.InverseLerp(0,radius,depth);
                        }
                        else if (wet)
                        {
                            left = WadingLeg(true,bounds,radius,surface);
                            right = WadingLeg(false,bounds,radius,surface);
                        }
                        float sampleTime = WaveTime-.5f*dt*waveSpeed*islandWaveSpeed;
                        wadingPatch.Advance(end-travel,end,left,right,dt,radius,depth,wet,swimming,torso,this,sampleTime);
                    }
                }
                else if (wadingPatch!=null)
                {
                    wadingPatch.Release();
                    wadingPatch=null;
                }
                previousFoot = foot;
            }
            foreach (var atlas in footprintAtlases.Values)
                atlas.Display(Time.time,Mathf.Max(.1f,footprintLifetime),SandDryTimes);
        }
        Vector3 SwimmingHand(bool left, float surface)
        {
            if (!resortPlayer.TryGetWaterContactLimb(left,out var point)) return Vector3.zero;
            float depth = surface-point.y;
            point.y = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.055f,.055f,depth))
                * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.48f,depth)));
            return point;
        }
        // XZ locates the leg at the waterline. Y stores how much of its cross-section is immersed.
        Vector3 WadingLeg(bool left, Bounds bounds, float radius, float surface)
        {
            if (!resortPlayer.TryGetWadingLeg(left,surface,out var point,out float sole))
            {
                float phase = resortTracks.StridePhase + (left ? 0 : Mathf.PI);
                var body = resortWalker.transform;
                point = bounds.center + body.right*((left ? -1 : 1)*radius*.53f)
                        + body.forward*(Mathf.Cos(phase)*radius*.75f);
                sole = bounds.min.y + Mathf.Max(0,Mathf.Sin(phase))*.13f;
            }
            point.y = Mathf.InverseLerp(0,.12f,surface-sole);
            return point;
        }
        static readonly int GlassView = Shader.PropertyToID("_GWGlassView");
        struct CameraState { public UniversalAdditionalCameraData data; public CameraOverrideOption depth, color; public Vector4 previousGlassView; }
        readonly Dictionary<Camera, CameraState> cameraStates = new Dictionary<Camera, CameraState>();
        public float WaveTime {
            get {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    return (float)(UnityEditor.EditorApplication.timeSinceStartup * waveSpeed * islandWaveSpeed);
#endif
                return (float)((Time.timeAsDouble - voyageTimeLag) * waveSpeed * islandWaveSpeed);
            }
        }
#if UNITY_EDITOR
        double nextRepaint;
        void PreviewWaves()
        {
            if (!this)
            {
                UnityEditor.EditorApplication.update -= PreviewWaves;
                return;
            }
            if (Application.isPlaying || !gameObject.scene.isLoaded || UnityEditor.EditorApplication.timeSinceStartup < nextRepaint) return;
            nextRepaint = UnityEditor.EditorApplication.timeSinceStartup + 1.0 / 24;
            UnityEditor.SceneView.RepaintAll();
        }
#endif

        void OnEnable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += PreviewWaves;
#endif
            surface = GetComponent<MeshRenderer>();
            qualityManager = GetComponentInParent<BlueBayRenderQualityManager>();
            block = new MaterialPropertyBlock();
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void OnDisable()
        {
            ClearHolidayTide();
            EndWalk();
            ReleaseFootprints();
            cutouts?.Release();
            cutouts=null;
            divePass = null;
            diveMaterial = null;
            caustics?.Release();
            caustics = null;
            shoreHistory?.Release();
            shoreHistory = null;
            searchedForSand = false;
            contacts = null;
            obstacles?.Release();
            obstacles = null;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= PreviewWaves;
#endif
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            foreach (var entry in cameraStates) Restore(entry.Value);
            cameraStates.Clear();
            if (surface) surface.SetPropertyBlock(null);
            if (reflectionCamera) DestroyOwned(reflectionCamera.gameObject);
            ReleaseTexture();
        }

        static void DestroyOwned(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }

        void ReleaseTexture()
        {
            if (!reflectionTexture) return;
            reflectionTexture.Release();
            DestroyOwned(reflectionTexture);
            reflectionTexture = null;
        }

        static void Restore(CameraState state)
        {
            Shader.SetGlobalVector(GlassView, state.previousGlassView);
            if (!state.data) return;
            state.data.requiresDepthOption = state.depth;
            state.data.requiresColorOption = state.color;
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!cameraStates.TryGetValue(camera, out var state)) return;
            Restore(state);
            cameraStates.Remove(camera);
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if ((PreviewCamera && camera != PreviewCamera) || renderingReflection || !surface || !surface.enabled || !surface.sharedMaterial || camera == reflectionCamera ||
                (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) ||
                (camera.cameraType == CameraType.Game && camera.gameObject.scene != gameObject.scene) ||
                (camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            // Only use existing camera data; don't add components to unrelated scenes/cameras.
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data && !cameraStates.ContainsKey(camera))
            {
                cameraStates.Add(camera, new CameraState { data = data, depth = data.requiresDepthOption, color = data.requiresColorOption,
                    previousGlassView = Shader.GetGlobalVector(GlassView) });
                data.requiresDepthOption = CameraOverrideOption.On;
                data.requiresColorOption = CameraOverrideOption.On;
            }
            if (followCamera)
            {
                var p = transform.position;
                var center = (transform.parent ? transform.parent.position : Vector3.zero) + Vector3.forward*32f;
                var offset = camera.transform.position-center;
                // Keep the finely spaced grid under nearby glazing even far from the island.
                float margin = HullDistance(camera.transform.position, 16f) < 16f ? 0f : 110f;
                p.x = Mathf.Floor((center.x+offset.x-Mathf.Clamp(offset.x,-margin,margin))/2f)*2f;
                p.z = Mathf.Floor((center.z+offset.z-Mathf.Clamp(offset.z,-margin,margin))/2f)*2f;
                transform.position = p;
            }
            surface.GetPropertyBlock(block);
            bool managed = qualityManager && qualityManager.isActiveAndEnabled;
            block.SetVector("_ReflectionStyle",managed ? new Vector4(qualityManager.reflectionStylization,
                qualityManager.reflectionThreshold,0,0) : offshoreReflection);
            bool mapped = terrainDrivenShore && shoreElevations && shorelineTerrain;
            bool walkView = camera == walkingCamera || camera == firstPersonCamera ||
                (mapped && Mathf.Abs(camera.transform.position.y-transform.position.y) < closeCameraHeight);
            block.SetFloat("_FoamRelief", !PearlWebProfile.LowMemory && managed && walkView ? qualityManager.foamRelief : 0);
            block.SetFloat("_ScatterSamples", PearlWebProfile.LowMemory ? 0 : Ultra ? 8 : managed
                ? Mathf.Clamp(Mathf.RoundToInt((walkView ? qualityManager.walkScatterSamples : qualityManager.overviewScatterSamples)*Budget), 0, 8) : 0);
            block.SetFloat("_GWTime", WaveTime);
            var anchor = transform.parent ? transform.parent.position : Vector3.zero;
            block.SetVector("_BeachOrigin", new Vector4(anchor.x, anchor.z, 0, 0));
            block.SetFloat("_Runup", shoreElevations ? shoreRunup : 0);
            if (shoreElevations) block.SetTexture("_BeachHeight", shoreElevations);
            block.SetFloat("_WaveScale", EffectiveWaveScale);
            block.SetVector("_IslandFootprint",Footprint);
            var mapping = ShoreMapping(anchor);
            block.SetVector("_ShoreMapping",mapping);
            block.SetFloat("_TerrainDrivenShore",mapped ? 1 : 0);
            var region = mapped ? new Vector4(anchor.x+mapping.x,anchor.z+mapping.y,mapping.z/128,mapping.w/128)
                : new Vector4(anchor.x,anchor.z,1f/128,1f/128);
            block.SetVector("_ShoreRegion",region);
            block.SetVectorArray("_LagoonSwells",LagoonSwells);
            block.SetFloat("_SeaLevel", transform.position.y);
            block.SetFloat("_CrestLimit",CrestLimit);
            var eye = camera.transform.position;
            bool nearWater = !camera.orthographic && eye.y < MeanSeaLevel + 2 + camera.nearClipPlane;
            float eyeWaterLevel = nearWater ? SampleHeight(eye) : MeanSeaLevel;
            var scene = gameObject.scene;
            var volumes = PearlTide.Presentation.WalkDryVolume.InScene(scene);
            if (volumes.Count > 0)
                (cutouts ??= new GoodWaterCutouts()).Bind(volumes, block);
            else if (cutouts != null)
            {
                block.SetInt("_GWCutCount", 0);
                cutouts.Release();
                cutouts = null;
            }
            block.SetFloat("_DiveCameraLevel", eyeWaterLevel);
            block.SetInt("_ContactCount", 0);
            if (wadingPatch!=null && wadingPatch.Active) wadingPatch.Bind(block);
            else block.SetVector("_WadingGrid", Vector4.zero);
            contacts?.Bind(block);
            if (PearlWebProfile.LowMemory) block.SetVector("_ObjectRegion", Vector4.zero);
            else
            {
                obstacles ??= new GoodWaterObstacles(surface);
                obstacles.Update(camera,surface,block,Time.realtimeSinceStartupAsDouble,Budget);
            }
            block.SetFloat("_HasReflection", 0);
            var sky = camera.TryGetComponent<Skybox>(out var localSky) && localSky.enabled && localSky.material
                ? localSky.material : RenderSettings.skybox;
            bool panorama = camera.clearFlags == CameraClearFlags.Skybox && sky && sky.shader.name == "Skybox/Panoramic"
                && !sky.IsKeywordEnabled("_MAPPING_6_FRAMES_LAYOUT") && sky.GetFloat("_Layout") == 0
                && sky.GetFloat("_ImageType") == 0 && sky.GetTexture("_MainTex");
            block.SetFloat("_HasWaterPanorama", panorama ? 1 : 0);
            bool useDayNightSky = DayNightSky && sky == RenderSettings.skybox && camera.clearFlags == CameraClearFlags.Skybox;
            block.SetFloat("_HasDayNightSky", useDayNightSky ? 1 : 0);
            if (useDayNightSky) block.SetTexture("_DayNightSky", DayNightSky);
            if (panorama)
            {
                float angle = sky.GetFloat("_Rotation") * Mathf.Deg2Rad;
                var tint = sky.GetColor("_Tint");
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                if (linear) tint = tint.linear;
                block.SetTexture("_WaterPanorama", sky.GetTexture("_MainTex"));
                block.SetVector("_WaterSkyTint", (Vector4)tint * (linear ? 4.5947938f : 2f) * sky.GetFloat("_Exposure"));
                block.SetVector("_WaterSkyRotation", new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), 0, 0));
            }
            if (!PearlWebProfile.LowMemory && shoreElevations)
            {
                if (!searchedForSand)
                {
                    shoreHistory = GoodWaterShoreHistory.Find(surface);
                    searchedForSand = true;
                }
                double now = Time.timeAsDouble;
#if UNITY_EDITOR
                if (!Application.IsPlaying(gameObject)) now = UnityEditor.EditorApplication.timeSinceStartup;
#endif
                shoreHistory?.Update(surface.sharedMaterial, block, anchor, transform.position.y,
                    now, Mathf.Max(0.5f, strandedFoamLifetime), Mathf.Max(1f, sandDryTime),
                    Mathf.Max(0.1f, filmDryTime));
                if (managed && walkView && qualityManager.detailedStrandedFoam)
                    shoreHistory?.UpdateDetail(camera, qualityManager, surface.sharedMaterial, block,
                        anchor, transform.position.y, now, Mathf.Max(.5f, strandedFoamLifetime));
            }
            else if (shoreHistory != null)
            {
                shoreHistory.Release();
                shoreHistory = null;
                searchedForSand = false;
            }
            block.SetFloat("_HasSandElevation", shoreHistory != null && block.GetTexture("_SandElevation") ? 1 : 0);
            block.SetFloat("_HasFocusedSun",0);
            block.SetFloat("_CausticPatternFrequency", 1f / Mathf.Max(.5f, causticPatternScale));
            block.SetFloat("_CloseFocusQuality",0);
            var sun = RenderSettings.sun;
            Vector3 solarDirection = sun ? -sun.transform.forward : Vector3.down;
            if (Shader.GetGlobalVector("_PearlTideDaylight").y > .5f)
                solarDirection = Shader.GetGlobalVector("_PearlTideSunDirection");
            else if (!Application.isPlaying && sky && sky.HasProperty("_SunDirection"))
                solarDirection = ((Vector3)sky.GetVector("_SunDirection")).normalized;
            // The clock controls daylight availability; the shadow-casting light sets the atlas direction.
            Vector3 sunlight = sun && sun.isActiveAndEnabled && sun.type == LightType.Directional
                ? -sun.transform.forward : solarDirection;
            if (!PearlWebProfile.LowMemory && solarDirection.y > .025f && sunlight.y > .025f && (Ultra || block.GetFloat("_HasSandElevation") > 0) &&
                surface.sharedMaterial.GetFloat("_Caustics") > 0)
            {
                bool close = walkView || (!managed && (causticView == CausticView.CloseOrFirstPerson ||
                    (causticView == CausticView.Automatic && Mathf.Abs(camera.transform.position.y-transform.position.y)<closeCameraHeight)));
                block.SetVector("_FocusSunDir",sunlight);
                // The overview atlas spans the original lagoon. On a mapped island
                // resolve visible receivers directly, with one forward difference at distance.
                if (Ultra || close || mapped)
                {
                    int precision = Ultra ? 3 : close ? Mathf.Clamp(Mathf.RoundToInt((int)(managed ? qualityManager.visibleCaustics : closePrecision)*Budget),1,3) : 1;
                    block.SetFloat("_CloseFocusQuality",precision);
                    block.SetFloat("_HasFocusedSun",1);
                }
                else
                {
                    int pass = surface.sharedMaterial.FindPass("FocusSunlight");
                    int sourcePass = surface.sharedMaterial.FindPass("SunlightSurface");
                    if (pass >= 0 && sourcePass >= 0)
                    {
                        int resolution = Ultra ? 4096 : Mathf.Clamp((int)(managed ? qualityManager.causticAtlas : overviewResolution),512,4096);
                        if (caustics == null || caustics.Resolution != resolution)
                        {
                            caustics?.Release();
                            caustics = new GoodWaterCaustics(GetComponent<MeshFilter>().sharedMesh,resolution);
                        }
                        caustics.Render(surface.sharedMaterial,block,new Vector3(anchor.x,transform.position.y,anchor.z),
                            sunlight,sourcePass,pass,Ultra ? 60 : Mathf.Clamp(Mathf.RoundToInt((managed ? qualityManager.causticUpdatesPerSecond : overviewUpdatesPerSecond)*Budget),1,60));
                    }
                }
            }
            if (!PearlWebProfile.LowMemory && planarReflection && camera.transform.position.y > transform.position.y + 0.05f)
            {
                RenderReflection(context, camera, sky, panorama || useDayNightSky);
                block.SetTexture("_PlanarReflection", reflectionTexture);
                block.SetFloat("_HasReflection", 1);
            }
            surface.SetPropertyBlock(block);
            bool dryView = volumes.Count > 0 && (PearlTide.Presentation.WalkDryVolume.Contains(scene, eye) ||
                (camera == walkingCamera && resortWalker && PearlTide.Presentation.WalkDryVolume.Contains(scene, resortWalker.transform.position)));
            if (data) Shader.SetGlobalVector(GlassView, new Vector4(dryView ? 1 : 0, MeanSeaLevel, WaveTime, 0));
            var diveRenderer = data && data.renderType == CameraRenderType.Base ? data.scriptableRenderer : null;
#if UNITY_EDITOR
            // Scene View uses URP's default renderer without an additional camera data component.
            if (!data && camera.cameraType == CameraType.SceneView &&
                gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene() &&
                GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                diveRenderer = urp.scriptableRenderer;
#endif
            if (!dryView && nearWater && eye.y < eyeWaterLevel + camera.nearClipPlane * 2 && diveRenderer != null)
            {
                if (divePass == null || diveMaterial != surface.sharedMaterial)
                {
                    diveMaterial = surface.sharedMaterial;
                    divePass = new GoodWaterDivePass(diveMaterial, block);
                }
                diveRenderer.EnqueuePass(divePass);
            }
        }

        void RenderReflection(ScriptableRenderContext context, Camera source, Material sky, bool separateSky)
        {
            if (!reflectionCamera)
            {
                var go = new GameObject("GoodWater reflection (temporary)") { hideFlags = HideFlags.HideAndDontSave };
                reflectionCamera = go.AddComponent<Camera>();
                reflectionSky = go.AddComponent<Skybox>();
                reflectionCamera.enabled = false;
                go.AddComponent<UniversalAdditionalCameraData>();
            }
            int viewportWidth = Mathf.Max(1, source.pixelWidth);
            int viewportHeight = Mathf.Max(1, source.pixelHeight);
            int longEdge = Mathf.Max(viewportWidth, viewportHeight);
            float scale = Mathf.Min(Mathf.Min(SystemInfo.maxTextureSize,Ultra ? 8192 : 4096) / (float)longEdge, Mathf.Max(Ultra ? 2f : 1.5f, reflectionResolution / (float)longEdge));
            int width = Mathf.Max(1, Mathf.CeilToInt(viewportWidth * scale));
            int height = Mathf.Max(1, Mathf.CeilToInt(viewportHeight * scale));
            // A smaller Scene view can share the larger target without reallocating it every frame.
            if (!reflectionTexture || reflectionWasUltra != Ultra || reflectionTexture.width < width || reflectionTexture.height < height)
            {
                if (reflectionTexture && reflectionWasUltra == Ultra)
                {
                    width = Mathf.Max(width, reflectionTexture.width);
                    height = Mathf.Max(height, reflectionTexture.height);
                }
                ReleaseTexture();
                reflectionWasUltra = Ultra;
                reflectionTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf) {
                    name = "GoodWater planar HDR", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, useMipMap = true, autoGenerateMips = true
                };
                reflectionTexture.Create();
            }
            reflectionCamera.CopyFrom(source);
            reflectionCamera.enabled = false;
            reflectionCamera.cameraType = CameraType.Reflection;
            reflectionCamera.targetTexture = reflectionTexture;
            reflectionCamera.rect = new Rect(0, 0, 1, 1);
            reflectionSky.enabled = !separateSky && sky;
            reflectionSky.material = reflectionSky.enabled ? sky : null;
            if (separateSky)
            {
                reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
                reflectionCamera.backgroundColor = Color.clear;
            }
            reflectionCamera.cullingMask = source.cullingMask & reflectionLayers & ~(1 << gameObject.layer);
            reflectionCamera.allowMSAA = false;
            reflectionCamera.useOcclusionCulling = false;
            var rd = reflectionCamera.GetUniversalAdditionalCameraData();
            rd.renderPostProcessing = false;
            rd.renderShadows = false;
            rd.requiresColorOption = CameraOverrideOption.Off;
            rd.requiresDepthOption = CameraOverrideOption.Off;
            var reflection = Matrix4x4.identity;
            reflection.m11 = -1;
            reflection.m13 = 2f * transform.position.y;
            var position = reflection.MultiplyPoint(source.transform.position);
            reflectionCamera.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(reflection.MultiplyVector(source.transform.forward), -reflection.MultiplyVector(source.transform.up)));
            // Reflect the camera basis into a proper rotation. This camera renders upright
            // into its own target, including sky shaders that read the camera transform.
            reflectionCamera.ResetWorldToCameraMatrix();
            var flipY = Matrix4x4.Scale(new Vector3(1, -1, 1));
            reflectionCamera.projectionMatrix = flipY * source.nonJitteredProjectionMatrix * flipY;
            var clipPosition = reflectionCamera.worldToCameraMatrix.MultiplyPoint(transform.position + Vector3.up * 0.04f);
            var clipNormal = reflectionCamera.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(new Vector4(clipNormal.x, clipNormal.y, clipNormal.z, -Vector3.Dot(clipPosition, clipNormal)));
            block.SetMatrix("_WaterMirrorVP", reflectionCamera.projectionMatrix * reflectionCamera.worldToCameraMatrix);
            try
            {
                renderingReflection = true;
#pragma warning disable CS0618
                UniversalRenderPipeline.RenderSingleCamera(context, reflectionCamera);
#pragma warning restore CS0618
            }
            finally { renderingReflection = false; }
        }

        // Reserve 20 cm below the nominal deck. Only extreme constructive
        // interference enters the soft knee. Keep in sync with GoodWaterWaves.
        const float CrestLimit=WalkWater.DeckFreeboard-.2f;
        static float LimitCrest(float rise)
        {
            float excess=Mathf.Max(0,rise-(CrestLimit-.2f));
            return rise-excess*excess/(.2f+excess);
        }

        /// <summary>Upper water surface at a world position, including local contact waves.</summary>
        public float SampleHeight(Vector3 worldPosition)
        {
            var p = new Vector2(worldPosition.x,worldPosition.z);
            return MeanSeaLevel+LimitCrest(SurfaceRise(worldPosition) + (contacts?.Height(p) ?? 0) + (wadingPatch?.Height(p) ?? 0));
        }

        internal float UndisturbedHeight(Vector3 worldPosition)=>MeanSeaLevel+LimitCrest(SurfaceRise(worldPosition));

        float SurfaceRise(Vector3 worldPosition)
        {
            var target = new Vector2(worldPosition.x, worldPosition.z);
            float time = WaveTime;
            float lap = 0;
            var volumes = PearlTide.Presentation.WalkDryVolume.NearWaterline(gameObject.scene,worldPosition);
            if (volumes.Count > 0)
            {
                const float width = 1.5f;
                float gap = (cutouts ??= new GoodWaterCutouts()).WaterlineDistance(volumes,
                    new Vector3(target.x, MeanSeaLevel, target.y), width);
                if (gap < width)
                    lap = .18f*EffectiveWaveScale*(1-Ramp(0,width,gap))*Mathf.Cos(1.14f*time) *
                        Mathf.Sin(.52f*target.x+.82f*target.y+.48f*Mathf.Sin(.91f*time));
            }
            var anchor = transform.parent ? transform.parent.position : Vector3.zero;
            var origin = new Vector2(anchor.x,anchor.z);
            var mapping=ShoreMapping(anchor);
            if (terrainDrivenShore && shorelineTerrain && shoreElevations)
            {
                Vector2 p=target-origin;
                float h=ShoreElevation(p,mapping);
                float coast=Ramp(-4,-.6f,h)*(1-Ramp(.6f,2,h));
                return lap+EffectiveWaveScale*Mathf.Lerp(QuietHeight(target,time),
                    BreakerElevation(p,h,time),coast);
            }
            var rest=SwellRestPosition(target,origin,mapping,time);
            return lap+SwellHeight(rest,origin,mapping,time,out _);
        }

        float ShoreElevation(Vector2 p, Vector4 mapping) => shoreElevations.GetPixelBilinear(
            ((p.x-mapping.x)*mapping.z+64)/128,((p.y-mapping.y)*mapping.w+32)/128).r;

        float BreakerElevation(Vector2 p, float bed, float time)
        {
            float phase=bed*2.3f+.052f*p.x+.023f*p.y-1.48f*time+.65f*Mathf.Sin(.071f*p.y);
            return (.22f+shoreRunup*.48f)*Mathf.Sin(phase)+.065f*Mathf.Sin(2*phase-.6f);
        }

        Vector2 SwellRestPosition(Vector2 target, Vector2 origin, Vector4 mapping, float time)
        {
            Vector2 rest=target;
            for (int i=0;i<2;i++)
            {
                SwellHeight(rest,origin,mapping,time,out var shift);
                rest=target-shift;
            }
            return rest;
        }

        // World metres per game second in the local frame used by the wading simulation.
        internal Vector2 WaveFlow(Vector2 target, float time)
        {
            float rate = waveSpeed*islandWaveSpeed;
            if (rate==0 || (EffectiveWaveScale==0 && WadingFrontVelocity==null)) return Vector2.zero;
            Vector3 anchor = transform.parent ? transform.parent.position : Vector3.zero;
            var origin = new Vector2(anchor.x,anchor.z);
            var mapping = ShoreMapping(anchor);
            if (terrainDrivenShore && shorelineTerrain && shoreElevations)
            {
                Vector2 p=target-origin;
                if (WadingFrontVelocity != null) return WadingFrontVelocity(p,mapping,time,rate);
                float bed=ShoreElevation(p,mapping);
                float coast=Ramp(-4,-.6f,bed)*(1-Ramp(.6f,2,bed));
                if (coast<=0) return Vector2.zero;
                // Central differences in world metres include both axes of the authored terrain scaling.
                float dx=ShoreElevation(p+.5f*Vector2.right,mapping)-ShoreElevation(p-.5f*Vector2.right,mapping);
                float dz=ShoreElevation(p+.5f*Vector2.up,mapping)-ShoreElevation(p-.5f*Vector2.up,mapping);
                Vector2 gradient=2.3f*new Vector2(dx,dz)+new Vector2(.052f,.023f+.65f*.071f*Mathf.Cos(.071f*p.y));
                float eta=EffectiveWaveScale*coast*BreakerElevation(p,bed,time);
                // Long-wave orbital velocity reverses under the trough; regularize swash at the dry edge.
                return gradient.normalized*(rate*eta*Mathf.Sqrt(9.81f/Mathf.Max(.25f,-bed))*Ramp(0,.08f,eta-bed));
            }
            // Differentiate the rendered horizontal displacement at the same water parcel.
            var rest=SwellRestPosition(target,origin,mapping,time);
            const float halfInterval=.025f;
            SwellHeight(rest,origin,mapping,time-halfInterval,out var before);
            SwellHeight(rest,origin,mapping,time+halfInterval,out var after);
            return (after-before)*(rate/(2*halfInterval));
        }

        float HullDistance(Vector3 point, float range)
        {
            float squared = range*range;
            var volumes = PearlTide.Presentation.WalkDryVolume.InScene(gameObject.scene);
            for (int i=0; i<volumes.Count; i++)
            {
                if (volumes[i].TryGetWorldBounds(out var bounds))
                    squared = Mathf.Min(squared, bounds.SqrDistance(point));
            }
            return Mathf.Sqrt(squared);
        }

        float SwellHeight(Vector2 rest,Vector2 origin,Vector4 mapping,float time,out Vector2 shift)
        {
            var local=rest-origin-new Vector2(mapping.x,mapping.y);
            var q=new Vector2(local.x*mapping.z-Footprint.x,local.y*mapping.w-Footprint.y);
            q.y*=Footprint.z;
            float shore=q.magnitude-Footprint.w;
            float coast=Ramp(-9,-2,shore)*(1-Ramp(19,53,shore));
            float shoal=Ramp(-1,5,shore);
            float scale=EffectiveWaveScale*coast*Mathf.Lerp(.38f,1,shoal);
            float height=EffectiveWaveScale*(1-coast)*QuietHeight(rest,time);
            float lead=0, totalWeight=0;
            shift=Vector2.zero;
            for (int i=0;i<LagoonSwells.Length;i++)
            {
                var wave=LagoonSwells[i];
                var outward=new Vector2(wave.x,wave.y);
                var tangent=new Vector2(-wave.y,wave.x);
                float along=Vector2.Dot(q,outward), across=Vector2.Dot(q,tangent);
                float lane=across-6*Mathf.Sin(i*2.31f)-4*Mathf.Sin(time*.16f+i*1.73f);
                float packet=Ramp(9,23,along)*(1-Ramp(3.5f,19,Mathf.Abs(lane)));
                float k=2*Mathf.PI/wave.w;
                float omega=Mathf.Sqrt(9.81f*k);
                float skew=.30f*Mathf.Sin(i*1.79f+.8f);
                float bend=.19f*across+i*1.47f;
                float phase=-k*(along+skew*across+1.6f*Mathf.Sin(bend))-omega*time+i*2.19f;
                var gradient=-(outward+tangent*(skew+.304f*Mathf.Cos(bend)));
                gradient.y*=Footprint.z;
                float group=.5f+.5f*Mathf.Cos(.46f*k*along+.22f*omega*time+i*2.8f+.10f*across);
                packet*=.23f+.77f*group*group;
                float s=Mathf.Sin(phase);
                height+=wave.z*scale*packet*s;
                shift+=gradient*(.52f*wave.z*scale*packet*Mathf.Cos(phase));
                lead+=packet*(.5f+.5f*s);
                totalWeight+=packet;
            }
            lead/=Mathf.Max(.35f,totalWeight);
            if(shoreElevations)
                height+=shoreRunup*coast*(1-shoal)*Mathf.Clamp01(totalWeight)*(1.3f*lead*lead-.3f);
            return height;
        }

        static float Ramp(float low,float high,float value) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,value));

        static float QuietHeight(Vector2 p,float time)
        {
            return .018f*Mathf.Sin(.19f*p.x+.041f*p.y)*Mathf.Cos(.147f*p.y-.06f*p.x)*Mathf.Sin(.72f*time+.4f*Mathf.Cos(.13f*p.y))
                +.011f*Mathf.Cos(.12f*p.x-.24f*p.y)*Mathf.Sin(.163f*p.x+.09f*p.y)*Mathf.Cos(.94f*time);
        }
        MeshRenderer rewardSand, rewardOcean;
        Material[] originalWater, originalShore;
        FireflyStrandHistory afterglow;

        // Only touch the current environment instance. Preserve all existing material slots.
        void PearlTide.Presentation.IHolidayTide.SetTide(bool active, Material tide, Material strand)
        {
            if(!active) { ClearHolidayTide(); return; }
            if(rewardOcean || !tide || !strand) return;
            var ocean=GetComponent<MeshRenderer>();
            if(!ocean || Array.IndexOf(ocean.sharedMaterials,tide)>=0)return;
            originalWater=ocean.sharedMaterials;
            rewardOcean=ocean;
            Append(ocean,tide);
            if(!shorelineTerrain)return;
            var beach=shorelineTerrain.GetComponentInChildren<MeshRenderer>();
            if(!beach || beach.GetComponent<FireflyStrandHistory>())return;
            var mats=beach.sharedMaterials;
            int i=Array.FindIndex(mats,m=>m && m.FindPass("SandElevation")>=0);
            if(i<0)return;
            originalShore=mats;
            rewardSand=beach;
            Append(beach,strand);
            afterglow=beach.gameObject.AddComponent<FireflyStrandHistory>();
            afterglow.water=this;
            afterglow.sand=beach;
            afterglow.sandSlot=i;
            afterglow.overlaySlot=mats.Length;
        }

        static void Append(Renderer target,Material overlay)
        {
            var mats=target.sharedMaterials;
            Array.Resize(ref mats,mats.Length+1);
            mats[mats.Length-1]=overlay;
            target.sharedMaterials=mats;
        }
        void ClearHolidayTide()
        {
            if(afterglow){afterglow.enabled=false;Destroy(afterglow);}
            if(rewardSand)rewardSand.sharedMaterials=originalShore;
            if(rewardOcean)rewardOcean.sharedMaterials=originalWater;
            originalShore=originalWater=null;
            afterglow=null;rewardSand=rewardOcean=null;
        }
    }
}
