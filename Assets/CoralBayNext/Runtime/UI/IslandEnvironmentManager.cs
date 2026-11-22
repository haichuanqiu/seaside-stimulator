using System.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Lives on the environment prefab root; coordinates are world-space for route systems.
    public sealed class IslandEnvironmentManager : MonoBehaviour, IIslandDayNightEnvironment
    {
        [SerializeField] IslandDayNightManager dayNight;

        public IIslandDayNightController DayNight => dayNight;
        public bool LightingActive { get; private set; }
        public void ActivateLighting()
        {
            if (!dayNight) throw new System.InvalidOperationException("The environment has no day/night controller.");
            dayNight.Open(transform);
            LightingActive = true;
        }
        public void DeactivateLighting()
        {
            if (dayNight) dayNight.Clear();
            LightingActive = false;
        }

        public NatureDiscoveryPoint[] GetFishSchools()=>GetComponentsInChildren<NatureDiscoveryPoint>(true).Where(site=>site&&site.enabled&&IsEnabledInEnvironment(site.transform)).ToArray();
        bool IsEnabledInEnvironment(Transform item){for(var t=item;t!=null;t=t.parent){if(!t.gameObject.activeSelf)return false;if(t==transform)return true;}return false;}
        public NatureDiscoveryPoint FindFishSchool(string id)=>GetFishSchools().FirstOrDefault(site=>site.id==id);
        public NatureDiscoveryPoint[] FishSchoolsAt(Vector3 point)=>GetFishSchools().Where(site=>site.Contains(point)).ToArray();
        public NatureDiscoveryPoint[] FishSchoolsAlong(Vector3 start,Vector3 end)=>GetFishSchools().Where(site=>site.IntersectsSegment(start,end)).ToArray();
    }
}
