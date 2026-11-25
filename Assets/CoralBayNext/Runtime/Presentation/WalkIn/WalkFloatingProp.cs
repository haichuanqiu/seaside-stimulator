using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Anchor the visual waterline to the waves in both camera modes.
    // The parent placement anchor is never moved or written back to the layout.
    [DefaultExecutionOrder(200)]
    public sealed class WalkFloatingProp : MonoBehaviour, IIslandInteraction
    {
        [Tooltip("Fraction of the visual height submerged at rest.")]
        [Range(0f,1f)] public float submergedFraction = .38f;
        float bottomOffset, visualHeight;
        Transform visual;
        Collider[] colliders;
        bool[] colliderStates;
        Vector3 offset,velocity;
        float radius;
        bool floating;
        void Awake()
        {
            visual=new GameObject("Floating visual").transform;
            visual.SetParent(transform,false);
            for(int i=transform.childCount-1;i>=0;i--){var child=transform.GetChild(i);if(child!=visual)child.SetParent(visual,false);}
            colliders=GetComponentsInChildren<Collider>(true);colliderStates=new bool[colliders.Length];
            for(int i=0;i<colliders.Length;i++)colliderStates[i]=colliders[i].enabled;
            var renderers=visual.GetComponentsInChildren<Renderer>();var bounds=new Bounds(transform.position,Vector3.one);
            if(renderers.Length>0){bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);}
            bottomOffset = bounds.min.y - transform.position.y;
            visualHeight = bounds.size.y;
            radius=Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z);

        }
        internal bool OnWater(out float height)
        {
            var anchor=transform.position;
            if(WalkWater.PoolSurface(anchor-Vector3.up*.05f,out height)&&Mathf.Abs(anchor.y-height)<.22f)return true;
                        height=WalkWater.MeanSeaLevel;
            // Legacy ocean placements were saved against the old world-zero plane.
            if(Mathf.Abs(anchor.y-height)>.22f && Mathf.Abs(anchor.y)>.22f)return false;
            float top = Mathf.Max(anchor.y,height)+.2f;
            var hits=Physics.RaycastAll(new Vector3(anchor.x,top,anchor.z),Vector3.down,top-Mathf.Min(height,anchor.y)+.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if(hit.transform.IsChildOf(transform)||hit.normal.y<.6f||hit.transform.GetComponentInParent<IslandWalkPlayer>())continue;
                // A solid surface at the placement height means this is a dry placement.
                if(hit.point.y>=height-.04f)return false;
            }
            return true;
        }
        void LateUpdate()
        {
            var player=IslandWalkPlayer.Active;
            if(!OnWater(out float height)){Restore();return;}
            floating=true;
            for(int i=0;i<colliders.Length;i++)
                if(colliders[i]) colliders[i].enabled=!player && colliderStates[i];
            if(player && (player.Paused||player.MenuOpen))return;
            float dt=Mathf.Min(Time.deltaTime,.05f);
            var desired=Vector3.ClampMagnitude(-offset*.45f,.38f);
            desired=AvoidPlayer(desired,transform.position+offset,radius,height,player);
            desired=Vector3.ClampMagnitude(desired,.8f);velocity=Vector3.MoveTowards(velocity,desired,1.4f*dt);
            offset+=velocity*dt;offset.y=0;
            var position=transform.position+offset;
            bool inPool=WalkWater.PoolSurface(transform.position-Vector3.up*.05f,out float poolHeight);
            if(inPool){WalkWater.ClampToPool(transform.position,ref position,radius);height=poolHeight;offset=position-transform.position;offset.y=0;}
            Quaternion tilt = Quaternion.identity;
            if(!inPool)
            {
                float probe = Mathf.Clamp(radius * .55f,.15f,1.5f);
                float right = WalkWater.SeaHeight(position+Vector3.right*probe,Time.time,height);
                float left = WalkWater.SeaHeight(position-Vector3.right*probe,Time.time,height);
                float front = WalkWater.SeaHeight(position+Vector3.forward*probe,Time.time,height);
                float back = WalkWater.SeaHeight(position-Vector3.forward*probe,Time.time,height);
                height = (left+right+front+back)*.25f;
                var normal = new Vector3(left-right,2f*probe,back-front).normalized;
                tilt = Quaternion.FromToRotation(Vector3.up,normal);
            }
            position.y = height - bottomOffset - visualHeight * submergedFraction;
            visual.SetPositionAndRotation(position,tilt*transform.rotation);
        }
        internal static Vector3 AvoidPlayer(Vector3 desired, Vector3 position, float radius, float waterHeight, IslandWalkPlayer player)
        {
            if (!player || Mathf.Abs(player.transform.position.y-waterHeight)>=2.3f) return desired;
            var away=position-player.transform.position;
            away.y=0;
            float distance=away.magnitude, clearance=radius+.42f;
            away=distance>.0001f ? away/distance : Vector3.right;
            float influence=Mathf.Clamp01((clearance+1.2f-distance)/1.2f);
            desired+=away*(1.8f*influence);
            if(distance<clearance+.35f)
            {
                float inward=Vector3.Dot(desired,away);
                if(inward<0)desired-=away*inward;
            }
            return desired;
        }

        void Restore()
        {
            if(!floating)return;floating=false;offset=velocity=Vector3.zero;
            if(visual){visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;}
            for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=colliderStates[i];
        }
        void OnDisable()=>Restore();
        void IIslandInteraction.ResetInteraction(InteractionReset reason)=>Restore();
    }
}
