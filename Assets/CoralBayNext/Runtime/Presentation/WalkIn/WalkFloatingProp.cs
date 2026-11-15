using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // This component only animates its visual children while Walk In is active.
    // The parent placement anchor is never moved or written back to the layout.
    [DefaultExecutionOrder(200)]
    public sealed class WalkFloatingProp : MonoBehaviour
    {
        Transform visual;
        Collider[] colliders;
        bool[] colliderStates;
        Vector3 offset,velocity;
        float radius,phase;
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
            radius=Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z);
            phase=(Mathf.Abs(transform.position.x*1.37f+transform.position.z*.73f))%6.28f;
        }
        bool OnWater(out float height)
        {
            var anchor=transform.position;
            if(WalkWater.PoolSurface(anchor-Vector3.up*.05f,out height)&&Mathf.Abs(anchor.y-height)<.22f)return true;
            height=0f;if(Mathf.Abs(anchor.y-height)>.22f)return false;
            var hits=Physics.RaycastAll(anchor+Vector3.up*.2f,Vector3.down,.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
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
            if(!player||!OnWater(out float height)){Restore();return;}
            if(!floating){for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=false;floating=true;}
            if(player.Paused||player.MenuOpen)return;
            float dt=Mathf.Min(Time.deltaTime,.05f);
            var desired=Vector3.ClampMagnitude(-offset*.45f,.38f);
            var away=transform.position+offset-player.transform.position;away.y=0;
            float distance=away.magnitude,clearance=radius+.42f;
            if(Mathf.Abs(player.transform.position.y-height)<2.3f)
            {
                away=distance>.0001f?away/distance:Vector3.right;
                float influence=Mathf.Clamp01((clearance+1.2f-distance)/1.2f);desired+=away*(1.8f*influence);
                if(distance<clearance+.35f){float inward=Vector3.Dot(desired,away);if(inward<0)desired-=away*inward;}
            }
            desired=Vector3.ClampMagnitude(desired,.8f);velocity=Vector3.MoveTowards(velocity,desired,1.4f*dt);
            offset+=velocity*dt;offset.y=0;
            var position=transform.position+offset;
            bool inPool=WalkWater.PoolSurface(transform.position-Vector3.up*.05f,out float poolHeight);
            if(inPool){WalkWater.ClampToPool(transform.position,ref position,radius);height=poolHeight;offset=position-transform.position;offset.y=0;}
            else height=WalkWater.SeaHeight(position,Time.time,height);
            position.y=height+.035f+Mathf.Sin(Time.time*1.4f+phase)*.009f;
            visual.position=position;
            visual.rotation=transform.rotation*Quaternion.Euler(Mathf.Sin(Time.time*1.2f+phase)*.35f,0,Mathf.Cos(Time.time*1.05f+phase)*.35f);
        }
        void Restore()
        {
            if(!floating)return;floating=false;offset=velocity=Vector3.zero;
            if(visual){visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;}
            for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=colliderStates[i];
        }
        void OnDisable()=>Restore();
    }
}
