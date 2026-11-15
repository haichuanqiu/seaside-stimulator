using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Attach to a pool water surface. Its local X/Z bounds define the swim area.
    public sealed class WalkWater : MonoBehaviour
    {
        public float depth=2.4f;
        static readonly HashSet<WalkWater> surfaces=new HashSet<WalkWater>();
        void OnEnable()=>surfaces.Add(this);
        void OnDisable()=>surfaces.Remove(this);
        public static bool PoolSurface(Vector3 world,out float height)
        {
            foreach(var water in surfaces)
            {
                var local=water.transform.InverseTransformPoint(world);height=water.transform.position.y;
                float scale=water.transform.parent?Mathf.Abs(water.transform.parent.lossyScale.y):1f;
                if(Mathf.Abs(local.x)<.5f&&Mathf.Abs(local.z)<.5f&&world.y<height&&world.y>height-water.depth*scale)return true;
            }
            height=0;return false;
        }
        public static float SeaHeight(Vector3 p,float time,float baseHeight)
        {
            var xz=new Vector2(p.x,p.z);
            return baseHeight+Wave(xz,new Vector2(1,.32f),12,.045f,1.05f,time)+Wave(xz,new Vector2(-.28f,1),7,.025f,1.55f,time)+Wave(xz,new Vector2(.72f,-.69f),3.4f,.012f,2.15f,time);
        }
        static float Wave(Vector2 p,Vector2 direction,float length,float amplitude,float speed,float time)=>Mathf.Sin(Vector2.Dot(p,direction.normalized)*(Mathf.PI*2/length)+time*speed)*amplitude;
    }
}
