using System.Collections.Generic;
using UnityEngine;
namespace PearlTide.Presentation
{
    public interface ISandTrackSource
    {
        ISandWalkerTracks CreateWalkerTracks(PhysicsScene physics, float bodyRadius);
    }

    public interface ISandWalkerTracks
    {
        void Tick(Vector3 feet, bool walking, float waterDepth, float dt);
    }

    public interface IIslandSeaSurface : IIslandInteraction
    {
        float MeanSeaLevel { get; }
        float WaveOffset(Vector3 point);
        void BeginWalk(CharacterController walker, Camera camera);
        void ConfigureOpenSea(IIslandSeaSurface source);
        void SetVoyageTimeLag(float seconds);

    }

    // Attach to a pool water surface. Its local X/Z bounds define the swim area.
    public sealed class WalkWater : MonoBehaviour
    {
        // Metres above still water, independent of the current wave phase.
        // Existing island layouts put the platform base at +1 m and its surface at +1.24 m.
        public const float DeckFreeboard = 1.24f;
        public static float DeckLevel => MeanSeaLevel + DeckFreeboard;

        // Depth at the walking contact point. The lower exit threshold absorbs waves at the shore.
        internal const float SwimEntryDepth = 1.20f;
        internal const float SwimExitDepth = .95f;
        internal const float SurfaceFloatDepth = 1.45f;
        internal static float DepthAt(UnityEngine.SceneManagement.Scene scene, Vector3 feet, float surface, float floor)
        {
            float depth = surface - floor;
            return depth > 0f && WalkDryVolume.Contains(scene,feet) ? 0f : depth;
        }

        internal static bool CanSwim(float depth, bool alreadySwimming) =>
            depth >= (alreadySwimming ? SwimExitDepth : SwimEntryDepth);

        internal CurvedPool pool;
        bool Contains(Vector3 world)
        {
            if(pool)return pool.Contains(world);
            var p=transform.InverseTransformPoint(world);return Mathf.Abs(p.x)<=.5f && Mathf.Abs(p.z)<=.5f;
        }
        public float depth=2.4f;
        static readonly HashSet<WalkWater> surfaces=new HashSet<WalkWater>();
        void OnEnable()=>surfaces.Add(this);
        void OnDisable()=>surfaces.Remove(this);
        public static bool PoolSurface(Vector3 world,out float height)
        {
            foreach(var water in surfaces)
            {
                height=water.transform.position.y;
                float scale=water.transform.parent?Mathf.Abs(water.transform.parent.lossyScale.y):1f;
                if(water.Contains(world)&&world.y<height&&world.y>height-water.depth*scale)return true;
            }
            height=0;return false;
        }
        public static bool ClampToPool(Vector3 home,ref Vector3 position,float radius)
        {
            foreach(var water in surfaces)
            {

                if(!water.Contains(home))continue;
                if(water.pool){position=water.pool.Constrain(home,position,radius);return true;}
                var local=water.transform.InverseTransformPoint(position);
                float rx=radius/Mathf.Max(.001f,Mathf.Abs(water.transform.lossyScale.x));
                float rz=radius/Mathf.Max(.001f,Mathf.Abs(water.transform.lossyScale.z));
                local.x=Mathf.Clamp(local.x,-Mathf.Max(0,.5f-rx),Mathf.Max(0,.5f-rx));
                local.z=Mathf.Clamp(local.z,-Mathf.Max(0,.5f-rz),Mathf.Max(0,.5f-rz));
                position=water.transform.TransformPoint(local);return true;
            }
            return false;
        }
        public static float MeanSeaLevel
        {
            get
            {
                var island = IslandController.Instance;
                return island && island.world ? island.world.SeaSurface?.MeanSeaLevel ?? 0f : 0f;
            }
        }

        public static bool TryPlacementPoint(Ray ray,float reach,out Vector3 point,out float distance) =>
            TryPlacementPoint(ray, reach, out point, out distance, out _);
        public static bool TryPlacementPoint(Ray ray,float reach,out Vector3 point,out float distance,out Transform surface)
        {
            surface=null;point=Vector3.zero;distance=reach;bool found=false;
            foreach(var water in surfaces)
            {
                var plane=new Plane(water.transform.up,water.transform.position);
                if(!plane.Raycast(ray,out float d)||d>distance)continue;
                var candidate=ray.GetPoint(d);
                if(!water.Contains(candidate))continue;
                surface=water.transform;point=candidate;distance=d;found=true;
            }
            var sea=new Plane(Vector3.up,Vector3.up * MeanSeaLevel);
            if(sea.Raycast(ray,out float seaDistance)&&seaDistance<=distance){surface=null;point=ray.GetPoint(seaDistance);distance=seaDistance;found=true;}
            return found;
        }
        public static float SeaHeight(Vector3 p,float time,float baseHeight)
        {
            var world = IslandController.Instance ? IslandController.Instance.world : null;
            if (world && world.SeaSurface != null) return baseHeight + world.SeaSurface.WaveOffset(p);
            var xz=new Vector2(p.x,p.z);
            var settings = world && world.CurrentIsland ? world.EnvironmentSettings : IslandEnvironmentSettings.Tropical;
            time *= settings.waveSpeed;
            return baseHeight + settings.waveHeight * (Wave(xz,new Vector2(1,.32f),12,.045f,1.05f,time)+Wave(xz,new Vector2(-.28f,1),7,.025f,1.55f,time)+Wave(xz,new Vector2(.72f,-.69f),3.4f,.012f,2.15f,time));
        }
        static float Wave(Vector2 p,Vector2 direction,float length,float amplitude,float speed,float time)=>Mathf.Sin(Vector2.Dot(p,direction.normalized)*(Mathf.PI*2/length)+time*speed)*amplitude;
    }
}
