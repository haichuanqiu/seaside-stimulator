using UnityEngine;
using UnityEngine.Rendering;

namespace PearlWater
{
    // Coverage, remaining life, latest water depth and the deposited foam shade.
    internal sealed class GoodWaterShoreHistory
    {
        const int Resolution = 768;
        const double Interval = 1.0 / 18.0;
        readonly MeshRenderer sand, ocean;
        Matrix4x4 HistoryMatrix(MaterialPropertyBlock waves, Vector3 center) =>
            waves.GetFloat("_TerrainDrivenShore") > .5f ? ocean.localToWorldMatrix : Matrix4x4.Translate(center);
        readonly Mesh groundMesh, oceanMesh;
        readonly Material groundMaterial;
        readonly int sandSlot, heightPass, historyPass, moisturePass, detailMoisturePass, stampPass;
        readonly MaterialPropertyBlock moistureProperties = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock stampProperties = new MaterialPropertyBlock();
        readonly CommandBuffer commands = new CommandBuffer { name = "GoodWater stranded foam" };
        readonly MaterialPropertyBlock sandProperties = new MaterialPropertyBlock();
        RenderTexture ground, previous, next, moisture, nextMoisture;
        Vector2 dryTimes;
        Matrix4x4 groundMatrix;
        Vector4 previousRegion;
        double lastTime = double.NegativeInfinity;
        readonly Plane[] frustum = new Plane[6];
        RenderTexture localGround, localFoam, localNext, localMoisture, localMoistureNext;
        Vector4 localWindow, priorWindow;
        bool hasIslandPair;
        double lastDetailTime = double.NegativeInfinity;

        public static GoodWaterShoreHistory Find(MeshRenderer ocean)
        {
            var root = ocean.transform.parent;
            if (!root || !ocean.TryGetComponent<MeshFilter>(out var waterFilter) || !waterFilter.sharedMesh) return null;
            var waterMaterial = ocean.sharedMaterial;
            int update = waterMaterial ? waterMaterial.FindPass("ShoreHistory") : -1;
            if (update < 0) return null;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length && slot < filter.sharedMesh.subMeshCount; slot++)
                {
                    int pass = materials[slot] ? materials[slot].FindPass("SandElevation") : -1;
                    if (pass >= 0 && materials[slot].FindPass("SandMoisture") >= 0 && materials[slot].FindPass("SandWetStamp") >= 0) return new GoodWaterShoreHistory(ocean, renderer, filter.sharedMesh,
                        materials[slot], slot, pass, waterFilter.sharedMesh, update);
                }
            }
            return null;
        }

        GoodWaterShoreHistory(MeshRenderer ocean, MeshRenderer sand, Mesh groundMesh, Material groundMaterial,
            int sandSlot, int heightPass, Mesh oceanMesh, int historyPass)
        {
            this.sand = sand;
            this.ocean = ocean;
            this.groundMesh = groundMesh;
            this.groundMaterial = groundMaterial;
            this.sandSlot = sandSlot;
            this.heightPass = heightPass;
            this.oceanMesh = oceanMesh;
            this.historyPass = historyPass;
            moisturePass = groundMaterial.FindPass("SandMoisture");
            detailMoisturePass = groundMaterial.FindPass("LocalSandMoisture");
            stampPass = groundMaterial.FindPass("SandWetStamp");
        }

        static RenderTexture Create(string name, RenderTextureFormat format, int size = Resolution)
        {
            var rt = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) {
                name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();
            return rt;
        }

        public void Update(Material water, MaterialPropertyBlock waves, Vector3 anchor, float seaLevel,
            double time, float lifetime, float sandDryTime, float filmDryTime)
        {
            if (!sand || !sand.enabled || !water) return;
            dryTimes = new Vector2(sandDryTime, filmDryTime);
            Vector4 region = waves.GetVector("_ShoreRegion");
            bool reset = !ground || !ground.IsCreated() || !previous.IsCreated() || !next.IsCreated()
                || !moisture.IsCreated() || !nextMoisture.IsCreated()
                || groundMatrix != sand.localToWorldMatrix || region != previousRegion || time < lastTime;
            double elapsed = time - lastTime;
            if (!reset && elapsed < Interval)
            {
                BindSand(water, waves, region, time);
                return;
            }
            hasIslandPair = !reset && elapsed < lifetime;
            lastTime = time;
            commands.Clear();
            if (reset)
            {
                lastDetailTime = double.NegativeInfinity;
                if (!ground)
                {
                    ground = Create("GoodWater sand heights", RenderTextureFormat.RHalf);
                    previous = Create("GoodWater strand A", RenderTextureFormat.ARGBHalf);
                    next = Create("GoodWater strand B", RenderTextureFormat.ARGBHalf);
                    // RG: wetness and film. BA: accumulated scour and recent ridge flattening.
                    moisture = Create("GoodWater sand moisture A", RenderTextureFormat.ARGBFloat);
                    nextMoisture = Create("GoodWater sand moisture B", RenderTextureFormat.ARGBFloat);
                }
                commands.SetRenderTarget(moisture);
                commands.ClearRenderTarget(false, true, Color.clear);
                groundMatrix = sand.localToWorldMatrix;
                previousRegion = region;
                sandProperties.SetVector("_ShoreRegion", region);
                sandProperties.SetVector("_LocalFoamWindow", Vector4.zero);
                commands.SetRenderTarget(ground);
                commands.ClearRenderTarget(false, true, new Color(60000, 0, 0, 0));
                commands.DrawMesh(groundMesh, groundMatrix, groundMaterial, sandSlot, heightPass, sandProperties);
            }
            if (reset || elapsed >= lifetime)
            {
                commands.SetRenderTarget(previous);
                commands.ClearRenderTarget(false, true, Color.clear);
            }
            var center = new Vector3(Mathf.Floor(anchor.x/2)*2, seaLevel, Mathf.Floor((anchor.z+32)/2)*2);
            waves.SetTexture("_PreviousShore", previous);
            waves.SetVector("_HistoryWindow", Vector4.zero);
            waves.SetTexture("_SandElevation", ground);
            waves.SetFloat("_DryStep", Mathf.Clamp01((float)elapsed / lifetime));
            commands.SetRenderTarget(next);
            commands.DrawMesh(oceanMesh, HistoryMatrix(waves, center), water, 0, historyPass, waves);
            // Read current water depth from the existing displaced-ocean pass.
            float dt = reset ? (float)Interval : (float)elapsed;
            moistureProperties.SetTexture("_ShoreHistory", next);
            moistureProperties.SetTexture("_PriorWashDepth", previous);
            moistureProperties.SetFloat("_WashDelta",reset ? 0f : Mathf.Min(dt,.25f));
            moistureProperties.SetTexture("_PreviousMoisture", moisture);
            moistureProperties.SetVector("_MoistureStep", new Vector4(dt / sandDryTime,
                dt / filmDryTime, 1f - Mathf.Exp(-9f * dt), 1f - Mathf.Exp(-15f * dt)));
            commands.SetRenderTarget(nextMoisture);
            commands.DrawProcedural(Matrix4x4.identity, groundMaterial, moisturePass,
                MeshTopology.Triangles, 3, 1, moistureProperties);
            Graphics.ExecuteCommandBuffer(commands);
            (moisture, nextMoisture) = (nextMoisture, moisture);
            (previous, next) = (next, previous);

            BindSand(water, waves, region, time);
        }


        // This second history covers only the walk camera's near shore. Reproject its overlap
        // in world space and seed newly revealed sand from the persistent island history.
        public void UpdateDetail(Camera camera, BlueBayRenderQualityManager quality, Material water,
            MaterialPropertyBlock waves, Vector3 anchor, float seaLevel, double time, float lifetime)
        {
            if (!previous || !ground) return;
            int size = GoodWaterSurface.Ultra ? 2048 : Mathf.Clamp((int)quality.foamResolution, 512, 4096);
            float width = Mathf.Clamp(quality.foamCoverageMetres, 8, 40);
            Vector3 center = camera.transform.position + camera.transform.forward * (width * .26f);
            float snap = width * 32f / size;
            float x = Mathf.Round((center.x-width*.5f) / snap) * snap;
            float z = Mathf.Round((center.z-width*.5f) / snap) * snap;
            var r=previousRegion;
            if (x+width < r.x-.5f/r.z || x > r.x+.5f/r.z || z+width < r.y-.25f/r.w || z > r.y+.75f/r.w) return;
            var bounds = new Bounds(new Vector3(x+width*.5f,seaLevel,z+width*.5f),new Vector3(width,2.5f,width));
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);
            if (!GeometryUtility.TestPlanesAABB(frustum,bounds) || !sand.bounds.Intersects(bounds)) return;

            var window = new Vector4(x,z,1f/width,0);
            bool allocate = !localGround || localGround.width != size || !localGround.IsCreated()
                || !localFoam.IsCreated() || !localNext.IsCreated() || !localMoisture.IsCreated() || !localMoistureNext.IsCreated();
            if (allocate)
            {
                ReleaseDetail();
                localGround = Create("Walk shore elevation",RenderTextureFormat.RHalf,size);
                localFoam = Create("Walk stranded foam A",RenderTextureFormat.ARGBHalf,size);
                localNext = Create("Walk stranded foam B",RenderTextureFormat.ARGBHalf,size);
                int wetSize = Mathf.Min(size,512);
                localMoisture = Create("Walk sand moisture A",RenderTextureFormat.RGHalf,wetSize);
                localMoistureNext = Create("Walk sand moisture B",RenderTextureFormat.RGHalf,wetSize);
            }
            double interval = GoodWaterSurface.Ultra ? 1.0/60 : 1.0 / (Mathf.Clamp(quality.foamUpdatesPerSecond,12,60)*Mathf.Clamp(quality.renderBudget,.125f,1f));
            double elapsed = time-lastDetailTime;
            bool moved = window != localWindow;
            bool outside = window.z != localWindow.z || Mathf.Abs(x-localWindow.x) >= width*.25f
                || Mathf.Abs(z-localWindow.y) >= width*.25f;
            if (outside || elapsed >= interval || elapsed < 0)
            {
                commands.Clear();
                if (moved || double.IsNegativeInfinity(lastDetailTime))
                {
                    sandProperties.SetVector("_LocalFoamWindow",window);
                    commands.SetRenderTarget(localGround);
                    commands.ClearRenderTarget(false,true,new Color(60000,0,0,0));
                    commands.DrawMesh(groundMesh,groundMatrix,groundMaterial,sandSlot,heightPass,sandProperties);
                }
                waves.SetVector("_HistoryWindow",window);
                waves.SetVector("_OldWindow",elapsed>=lifetime || elapsed<0 ? Vector4.zero : localWindow);
                waves.SetTexture("_PreviousShore",localFoam);
                waves.SetTexture("_IslandShore",previous);
                waves.SetTexture("_SandElevation",localGround);
                waves.SetFloat("_DryStep",Mathf.Clamp01((float)elapsed/lifetime));
                var origin = new Vector3(Mathf.Floor(anchor.x/2)*2,seaLevel,Mathf.Floor((anchor.z+32)/2)*2);
                commands.SetRenderTarget(localNext);
                commands.DrawMesh(oceanMesh,HistoryMatrix(waves, origin),water,0,historyPass,waves);
                float dt = double.IsInfinity(elapsed) || elapsed < 0 ? (float)interval : (float)elapsed;
                moistureProperties.SetTexture("_PreviousMoisture",localMoisture);
                moistureProperties.SetTexture("_SandMoisture",moisture);
                moistureProperties.SetTexture("_ShoreHistory",localNext);
                moistureProperties.SetVector("_MoistureWindow",window);
                moistureProperties.SetVector("_OldMoistureWindow",dt >= Mathf.Max(dryTimes.x,dryTimes.y) || elapsed < 0 || double.IsInfinity(elapsed) ? Vector4.zero : localWindow);
                moistureProperties.SetVector("_ShoreRegion",previousRegion);
                moistureProperties.SetFloat("_LocalWetPixel",1f/localMoisture.width);
                moistureProperties.SetVector("_MoistureStep",new Vector4(dt/dryTimes.x,dt/dryTimes.y,1-Mathf.Exp(-9*dt),1-Mathf.Exp(-15*dt)));
                commands.SetRenderTarget(localMoistureNext);
                commands.DrawProcedural(Matrix4x4.identity,groundMaterial,detailMoisturePass,MeshTopology.Triangles,3,1,moistureProperties);
                Graphics.ExecuteCommandBuffer(commands);
                (localMoisture,localMoistureNext) = (localMoistureNext,localMoisture);
                (localNext,localFoam) = (localFoam,localNext);
                priorWindow = elapsed >= lifetime || elapsed < 0 ? Vector4.zero : localWindow;
                localWindow = window;
                lastDetailTime = time;
                waves.SetVector("_HistoryWindow",Vector4.zero);
                waves.SetTexture("_SandElevation",ground);
            }
            sandProperties.SetVector("_LocalFoamWindow",localWindow);
            sandProperties.SetTexture("_LocalFoam",localFoam);
            sandProperties.SetTexture("_LocalMoisture",localMoisture);
            sandProperties.SetTexture("_PriorDetailFoam",localNext);
            sandProperties.SetVector("_PriorDetailWindow",priorWindow);
            sandProperties.SetFloat("_DetailFoamBlend",Mathf.Clamp01((float)((time-lastDetailTime)/interval)));
            sand.SetPropertyBlock(sandProperties,sandSlot);
        }

        public void ReleaseDetail()
        {
            if (localFoam && sand)
            {
                sand.GetPropertyBlock(sandProperties,sandSlot);
                sandProperties.SetVector("_LocalFoamWindow",Vector4.zero);
                sandProperties.SetTexture("_LocalFoam",Texture2D.blackTexture);
                sand.SetPropertyBlock(sandProperties,sandSlot);
            }
            DestroyTarget(localGround);
            DestroyTarget(localFoam);
            DestroyTarget(localNext);
            DestroyTarget(localMoisture);
            DestroyTarget(localMoistureNext);
            localGround = localFoam = localNext = localMoisture = localMoistureNext = null;
            localWindow = Vector4.zero;
            lastDetailTime = double.NegativeInfinity;
        }

        bool PrepareStamp(Vector3 position, float radius)
        {
            if (!moisture || !moisture.IsCreated() || radius <= 0f) return false;
            var r=previousRegion;
            var uv = new Vector2((position.x-r.x)*r.z+.5f,(position.z-r.y)*r.w+.25f);
            if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return false;
            stampProperties.SetVector("_WetStamp", new Vector4(uv.x, uv.y, radius*r.z, radius*r.w));
            commands.Clear();
            return true;
        }

        public bool WriteWetness(Vector3 position, float radius, float wetness, float film)
        {
            if (!PrepareStamp(position, radius)) return false;
            DrawWetStamp(moisture, wetness, film);
            if (localMoisture && localWindow.z > 0)
            {
                var u = (position.x-localWindow.x)*localWindow.z;
                var v = (position.z-localWindow.y)*localWindow.z;
                float size = radius*localWindow.z;
                if (u+size>0 && v+size>0 && u-size<1 && v-size<1)
                {
                    stampProperties.SetVector("_WetStamp",new Vector4(u,v,size,size));
                    DrawWetStamp(localMoisture,wetness,film);
                }
            }
            Graphics.ExecuteCommandBuffer(commands);
            return true;
        }

        void DrawWetStamp(RenderTexture target, float wetness, float film)
        {
            stampProperties.SetVector("_StampAmount", new Vector4(Mathf.Clamp01(wetness), Mathf.Clamp01(film), 0, 0));
            commands.SetRenderTarget(target);
            commands.DrawProcedural(Matrix4x4.identity, groundMaterial, stampPass,
                MeshTopology.Triangles, 6, 1, stampProperties);
        }

        void BindSand(Material water, MaterialPropertyBlock waves, Vector4 region, double time)
        {
            waves.SetTexture("_SandElevation",ground);
            sand.GetPropertyBlock(sandProperties, sandSlot);
            sandProperties.SetVector("_LocalFoamWindow",Vector4.zero);
            sandProperties.SetFloat("_FoamRelief", waves.GetFloat("_FoamRelief"));
            sandProperties.SetFloat("_SeaLevel", waves.GetFloat("_SeaLevel"));
            sandProperties.SetTexture("_SandMoisture", moisture);
            sandProperties.SetVector("_SandMoisture_TexelSize",new Vector4(1f/moisture.width,1f/moisture.height,moisture.width,moisture.height));
            sandProperties.SetFloat("_HasSandHistory", 1);
            float dayNight = waves.GetFloat("_HasDayNightSky");
            sandProperties.SetFloat("_HasDayNightSky", dayNight);
            if (dayNight > 0) sandProperties.SetTexture("_DayNightSky", waves.GetTexture("_DayNightSky"));
            float hasSky = waves.GetFloat("_HasWaterPanorama");
            sandProperties.SetFloat("_HasWaterPanorama", hasSky);
            if (hasSky > 0)
            {
                sandProperties.SetTexture("_WaterPanorama", waves.GetTexture("_WaterPanorama"));
                sandProperties.SetVector("_WaterSkyRotation", waves.GetVector("_WaterSkyRotation"));
                sandProperties.SetVector("_WaterSkyTint", waves.GetVector("_WaterSkyTint"));
            }
            sandProperties.SetTexture("_ShoreHistory", previous);
            sandProperties.SetTexture("_PriorIslandFoam",next);
            sandProperties.SetFloat("_IslandFoamBlend",hasIslandPair ? Mathf.Clamp01((float)((time-lastTime)/Interval)) : 1f);
            sandProperties.SetVector("_ShoreRegion", region);
            sandProperties.SetFloat("_StrandStrength", water.GetFloat("_FoamStrength"));
            sandProperties.SetFloat("_StrandWidth", water.GetFloat("_FoamWidth"));
            sand.SetPropertyBlock(sandProperties, sandSlot);
        }

        public void Release()
        {
            ReleaseDetail();
            if (sand)
            {
                sand.GetPropertyBlock(sandProperties, sandSlot);
                sandProperties.SetFloat("_StrandStrength", 0);
                sandProperties.SetFloat("_HasSandHistory", 0);
                sandProperties.SetFloat("_HasDayNightSky", 0);
                sandProperties.SetTexture("_SandMoisture", Texture2D.blackTexture);
                sandProperties.SetTexture("_ShoreHistory", Texture2D.blackTexture);
                sand.SetPropertyBlock(sandProperties, sandSlot);
            }
            commands.Release();
            foreach (var rt in new[] { ground, previous, next, moisture, nextMoisture })
                DestroyTarget(rt);
        }

        static void DestroyTarget(RenderTexture rt)
        {
            if (!rt) return;
            rt.Release();
            if (Application.isPlaying) Object.Destroy(rt); else Object.DestroyImmediate(rt);
        }
    }
}
