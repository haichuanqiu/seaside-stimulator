using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class ReefWildlifeStream : MonoBehaviour
    {
        public Collider seabed;
        public MonoBehaviour seaSurface;
        IIslandSeaSurface surface;
        public float backgroundRange=36, wildlifeRange=66, unloadMargin=14;
        ReefSwimSite[] sites;
        ReefFishParticles[] background;
        Camera viewer;
        float nextCheck;

        void Awake()
        {
            surface=seaSurface as IIslandSeaSurface;
            sites=GetComponentsInChildren<ReefSwimSite>(true);
            background=GetComponentsInChildren<ReefFishParticles>(true);
            foreach(var habitat in background) habitat.gameObject.SetActive(false);
        }

        public bool Floor(Vector3 p,out RaycastHit hit)
        {
            hit=default;
            if (!seabed) return false;
            return seabed.Raycast(new Ray(new Vector3(p.x,seabed.bounds.max.y+2,p.z),Vector3.down),
                out hit,seabed.bounds.size.y+4);
        }

        public float Surface(Vector3 p) => surface != null ? surface.MeanSeaLevel + surface.WaveOffset(p) : transform.position.y;

        public void RefreshAt(Vector3 eye)
        {
            foreach(var site in sites)
            {
                float range=wildlifeRange+(site.LoadedCount>0 ? unloadMargin : 0);
                if ((site.transform.position-eye).sqrMagnitude<=range*range) site.Load(this);
                else if(site.LoadedCount>0) site.Unload();
            }
            foreach(var habitat in background)
            {
                var obj=habitat.gameObject;
                float range=backgroundRange+(obj.activeSelf?unloadMargin:0);
                bool near=(habitat.transform.position-eye).sqrMagnitude<=range*range;
                if(obj.activeSelf!=near) obj.SetActive(near);
            }
        }

        void LateUpdate()
        {
            if(Time.unscaledTime>=nextCheck)
            {
                nextCheck=Time.unscaledTime+.25f;
                if(!viewer || !viewer.isActiveAndEnabled) viewer=Camera.main;
                if(viewer) RefreshAt(viewer.transform.position);
            }
            foreach(var site in sites) if(site.LoadedCount>0) site.Pose(Time.time);
        }
    }
}