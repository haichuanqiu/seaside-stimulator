using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PearlTide.Presentation;
using PearlWater;

namespace PearlResort
{
    // CrescentLight contains only the source light rig, water renderer and volume.
    // Terrain, shore planting, reef population, time and weather belong to Moon Island.
    internal sealed class IslandEnvironment : System.IDisposable
    {
        static readonly int Wind=Shader.PropertyToID("_CoralIslandWind");
        static readonly int Waves=Shader.PropertyToID("_CoralIslandWaves");
        readonly Vector4 previousWind=Shader.GetGlobalVector(Wind), previousWaves=Shader.GetGlobalVector(Waves);
        readonly GameObject rig;
        readonly IslandDayNightManager cycle;
        readonly Light sun;
        readonly Renderer ocean;
        readonly Volume oldVolume;
        readonly bool hadSun,hadOcean,hadVolume;
        readonly float fullSun,clouds;
        readonly Lagoon shore;
        readonly Material sky;
        readonly Camera eye;
        readonly float near;
        int weather=-1;

        public IslandEnvironment(IslandPlay owner)
        {
            sun=owner.sun;ocean=owner.ocean;eye=owner.eye;
            near=eye.nearClipPlane;eye.nearClipPlane=.08f;
            var camera=eye.GetUniversalAdditionalCameraData();
            camera.renderPostProcessing=true;
            camera.antialiasing=PearlWebProfile.LowMemory ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            oldVolume=ocean.GetComponentInParent<Volume>();
            hadSun=sun.enabled;hadOcean=ocean.enabled;hadVolume=oldVolume&&oldVolume.enabled;
            sun.enabled=ocean.enabled=false;
            if(oldVolume)oldVolume.enabled=false;
            rig=Object.Instantiate(Resources.Load<GameObject>("PearlResort/CrescentLight"));
            // Cap HDR outliers before the bloom pyramid spreads them across nearby surfaces.
            // Use the rig's runtime profile so the shared desktop profile stays unchanged.
            if(Application.isMobilePlatform && rig.GetComponentInChildren<Volume>() is Volume volume &&
               volume.profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom))
                bloom.clamp.Override(Mathf.Min(bloom.clamp.value,4f));
            cycle=rig.GetComponentInChildren<IslandDayNightManager>();
            fullSun=cycle.daylightIntensity;
            sky=RenderSettings.skybox;
            clouds=sky.GetFloat("_CloudCoverage");
            var water=rig.GetComponentInChildren<GoodWaterSurface>();
            water.shoreElevations=owner.shoreline;
            shore=new Lagoon(owner,water);
            var settings=IslandEnvironmentSettings.Tropical;
            water.ApplyEnvironment(settings);
            Shader.SetGlobalVector(Waves,new Vector4(settings.waveHeight,settings.waveSpeed,0,1));
        }

        public void Present(Island island)
        {
            if(weather!=island.weather)
            {
                weather=island.weather;
                cycle.daylightIntensity=fullSun*(weather==0?1:weather==1?.81f:.6f);
                sky.SetFloat("_CloudCoverage",Mathf.Lerp(clouds,1,weather*.4f));
                Shader.SetGlobalVector(Wind,new Vector4(.92f,.392f,1+.22f*weather,1+.14f*weather));
            }
            // SetHour applies the original sun, moon, ambient gradients and water tint.
            if(cycle.hour!=island.hour)cycle.SetHour(island.hour);
            sky.SetVector("_IslandCloudClock",new Vector4(Time.unscaledTime,1,0,0));
            shore.Present();
        }

        public void Dispose()
        {
            shore.Dispose();
            if(rig){rig.SetActive(false);Object.Destroy(rig);}
            Shader.SetGlobalVector(Wind,previousWind);Shader.SetGlobalVector(Waves,previousWaves);
            if(eye)eye.nearClipPlane=near;
            if(sun)sun.enabled=hadSun;
            if(ocean)ocean.enabled=hadOcean;
            if(oldVolume)oldVolume.enabled=hadVolume;
        }
    }
}
