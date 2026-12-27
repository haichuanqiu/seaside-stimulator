using UnityEngine;

namespace PearlResort
{
    // A map may consist of several independently authored terrain meshes.
    internal sealed class ShoreTerrain
    {
        readonly MeshCollider main;
        readonly ShorePatch[] patches;
        internal ShoreTerrain(MeshCollider main, ShorePatch[] patches)
        {
            this.main=main;
            this.patches=patches;
        }

        internal bool Contains(Collider collider) => collider==main || collider.TryGetComponent<ShorePatch>(out _);

        internal bool Raycast(Ray ray,out RaycastHit hit,float distance)
        {
            bool found=main.Raycast(ray,out hit,distance);
            if(found)distance=hit.distance;
            foreach(var patch in patches)
            {
                if(!patch.isActiveAndEnabled || !patch.Surface.Raycast(ray,out var other,distance))continue;
                found=true;
                hit=other;
                distance=other.distance;
            }
            return found;
        }
    }
}
