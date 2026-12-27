using UnityEngine;

namespace PearlResort
{
    [DisallowMultipleComponent,DefaultExecutionOrder(-10)]
    public sealed class LagoonRenderer : MonoBehaviour
    {
        IslandPlay owner;
        Island island;
        Lagoon shore;
        PearlTide.Presentation.IslandDayNightManager daylight;
        float noon;
        bool advancing;
        internal void Initialize(Island model)
        {
            owner=GetComponent<IslandPlay>();
            island=model;
        }

        void LateUpdate()
        {
            if(!owner||!owner.Ready||island==null)return;
            if(!daylight)
            {
                daylight=owner.land.GetComponentInChildren<PearlTide.Presentation.IslandDayNightManager>();
                if(!daylight)return;
                noon=daylight.daylightIntensity;
                advancing=daylight.advanceTime;
                daylight.advanceTime=false;
                var water=owner.land.GetComponentInChildren<PearlWater.GoodWaterSurface>();
                if(water)shore=new Lagoon(owner,water);
            }
            daylight.daylightIntensity=noon*(island.weather==0?1:island.weather==1?.81f:.6f);
            daylight.SetHour(owner.Outings?.LightHour??island.hour);
            shore?.Present();
        }

        void OnDisable()
        {
            shore?.Dispose();
            shore=null;
            if(daylight){daylight.daylightIntensity=noon;daylight.advanceTime=advancing;}
        }
    }
}
