using PearlWater;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlWater
{
    // GoodWater assigns shore history to the sand material slot. The luminous
    // overlay occupies another slot and extends the lifetime of deposited motes.
    [ExecuteAlways, DefaultExecutionOrder(500)]
    public sealed class FireflyStrandHistory : MonoBehaviour
    {
        public GoodWaterSurface water;
        public MeshRenderer sand;
        public int sandSlot, overlaySlot;
        MaterialPropertyBlock properties;
        MaterialPropertyBlock waveProperties;
        MeshRenderer ocean, boundSand;
        GoodWaterSurface boundWater;
        int baseSlot, glowSlot;
        bool bindingsDirty;
        Material updater;
        FireflyCrestMotion crestMotion;
        RenderTexture current, next;
        double lastUpdate = double.NegativeInfinity;
        int pass;
        Vector4 historyRegion;

#if UNITY_EDITOR
        void OnValidate() => bindingsDirty = true;

        // Set up a newly added component once, including in prefab editing mode.
        // Multiple oceans require an explicit inspector assignment.
        void Reset()
        {
            sand = GetComponent<MeshRenderer>();
            if (!water)
            {
                var oceans = transform.root.GetComponentsInChildren<GoodWaterSurface>(true);
                if (oceans.Length==1) water=oceans[0];
                else if (oceans.Length==0 && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
                {
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                    {
                        oceans=root.GetComponentsInChildren<GoodWaterSurface>(true);
                        if (oceans.Length==0) continue;
                        if (water || oceans.Length>1) { water=null; break; }
                        water=oceans[0];
                    }
                }
            }
            if (sand)
            {
                var materials=sand.sharedMaterials;
                sandSlot=FindPassSlot(materials,sandSlot,"SandElevation");
                overlaySlot=FindPassSlot(materials,overlaySlot,"AgeAfterglow");
            }
        }
#endif
        static int FindPassSlot(Material[] materials,int preferred,string passName)
        {
            if (preferred>=0 && preferred<materials.Length && materials[preferred] && materials[preferred].FindPass(passName)>=0)
                return preferred;
            for (int i=0;i<materials.Length;i++)
                if (materials[i] && materials[i].FindPass(passName)>=0) return i;
            return -1;
        }
        void OnEnable()
        {
            properties = new MaterialPropertyBlock();
            waveProperties = new MaterialPropertyBlock();
            BindMaterials();
            RenderPipelineManager.beginCameraRendering += BeforeRender;
        }

        void BindMaterials()
        {
            bindingsDirty = false;
            boundWater = water;
            boundSand = sand;
            ocean = water ? water.GetComponent<MeshRenderer>() : null;
            if (ocean && water.shoreElevations)
            {
                foreach (var material in ocean.sharedMaterials)
                {
                    if (!material || material.shader.name != "PearlTide/Firefly Cove/Luminous tide") continue;
                    crestMotion = new FireflyCrestMotion(water, material);
                    water.WadingFrontVelocity = crestMotion.Velocity;
                    break;
                }
            }
            if (!sand) return;
            var materials = sand.sharedMaterials;
            baseSlot = FindPassSlot(materials,sandSlot,"SandElevation");
            glowSlot = FindPassSlot(materials,overlaySlot,"AgeAfterglow");
            if (baseSlot<0 || glowSlot<0) return;
            updater = new Material(materials[glowSlot]) { hideFlags = HideFlags.HideAndDontSave };
            pass = updater.FindPass("AgeAfterglow");
        }

        void BeforeRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            if (camera.cameraType == CameraType.Game && camera.gameObject.scene != gameObject.scene) return;
            if (bindingsDirty || boundWater!=water || boundSand!=sand)
            {
                UnbindMaterials();
                BindMaterials();
            }
            if (!water || !ocean || !sand || !updater) return;
            sand.GetPropertyBlock(properties,baseSlot);
            var history = properties.GetTexture("_ShoreHistory");
            if (!history || properties.GetFloat("_HasSandHistory") < .5f) return;
            var region = properties.GetVector("_ShoreRegion");
            if (region.z <= 0 || region.w <= 0) return;
            if (!current || !current.IsCreated() || current.width != history.width || current.height != history.height || region != historyRegion)
            {
                ReleaseTextures();
                current = NewHistory(history);
                next = NewHistory(history);
                var previous = RenderTexture.active;
                RenderTexture.active = current;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = previous;
                lastUpdate = double.NegativeInfinity;
                historyRegion = region;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (Application.IsPlaying(gameObject)) now = Time.timeAsDouble;
            double delta = now-lastUpdate;
            ocean.GetPropertyBlock(waveProperties);
            if (delta >= 1.0/24 || delta < 0)
            {
                updater.SetTexture("_ShoreHistory",history);
                updater.SetTexture("_LocalFoam",properties.GetTexture("_LocalFoam"));
                updater.SetVector("_LocalFoamWindow",properties.GetVector("_LocalFoamWindow"));
                updater.SetVector("_ShoreRegion",region);
                updater.SetTexture("_BeachHeight",water.shoreElevations);
                updater.SetVector("_BeachOrigin",waveProperties.GetVector("_BeachOrigin"));
                updater.SetFloat("_BreakerScale",waveProperties.GetFloat("_WaveScale"));
                updater.SetFloat("_FlowTime",water.WaveTime);
                updater.SetFloat("_FlowStep",double.IsInfinity(delta) || delta < 0 ? 0 : Mathf.Min((float)delta,8));
                updater.SetFloat("_LifeStep",Mathf.Clamp01((float)delta / (1.5f*water.strandedFoamLifetime)));
                var previous = RenderTexture.active;
                Graphics.Blit(current,next,updater,pass);
                RenderTexture.active = previous;
                (current,next) = (next,current);
                lastUpdate = now;
            }
            properties.SetTexture("_FireflyAfterglow",current);
            sand.SetPropertyBlock(properties,glowSlot);
            waveProperties.SetTexture("_FireflySurfHistory",current);
            ocean.SetPropertyBlock(waveProperties);
        }

        static RenderTexture NewHistory(Texture source)
        {
            var rt = new RenderTexture(source.width,source.height,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear)
            {
                name = "Firefly strand and surf",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();
            return rt;
        }

        void ReleaseTextures()
        {
            Release(current);
            Release(next);
            current = next = null;
        }

        static void Release(Object value)
        {
            if (!value) return;
            if (value is RenderTexture rt) rt.Release();
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            UnbindMaterials();
        }

        void UnbindMaterials()
        {
            if (boundWater && crestMotion != null && boundWater.WadingFrontVelocity == crestMotion.Velocity)
                boundWater.WadingFrontVelocity = null;
            crestMotion = null;
            if (boundSand && updater && glowSlot<boundSand.sharedMaterials.Length) boundSand.SetPropertyBlock(null,glowSlot);
            if (ocean)
            {
                ocean.GetPropertyBlock(waveProperties);
                waveProperties.SetTexture("_FireflySurfHistory",Texture2D.blackTexture);
                ocean.SetPropertyBlock(waveProperties);
            }
            ReleaseTextures();
            Release(updater);
            updater = null;
        }
    }
}
