using UnityEngine;
using UnityEngine.Rendering;

namespace PearlResort
{
    // WalkIn shoulder camera and the orbit controls share the same physical camera,
    // but looking around a selection must never change the player's heading.
    internal sealed class ResortView
    {
        readonly Camera camera;
        readonly Transform owner;
        readonly RaycastHit[] sight=new RaycastHit[24];
        readonly Renderer[] avatar;
        readonly ShadowCastingMode[] shadows;
        bool hidden,orbitCandidate,orbiting,scrolled;
        Vector2 pressed;
        float arm=3.2f,swimActivity,viewYaw,viewPitch;
        Vector3 lastAnchor,fromAnchor,fromPoint;
        Quaternion fromRotation;
        bool following,fromFollow;
        float blendStart,blendSeconds;
        public bool FirstPerson {get;private set;}
        public float OrbitYaw {get;private set;}
        public float OrbitPitch {get;private set;}
        public float Distance {get;private set;}
        public const float Sensitivity=.12f;

        public ResortView(Camera camera,Transform character)
        {
            this.camera=camera;owner=character;
            avatar=character.GetComponentsInChildren<Renderer>(true);
            shadows=System.Array.ConvertAll(avatar,r=>r.shadowCastingMode);
        }

        public void Toggle()=>FirstPerson=!FirstPerson;
        public void Visibility(bool hide,GameObject tool)
        {
            if(tool&&tool.activeSelf==hide)tool.SetActive(!hide);
            if(hidden==hide)return;
            hidden=hide;
            for(int i=0;i<avatar.Length;i++)
                if(avatar[i])avatar[i].shadowCastingMode=hide?ShadowCastingMode.ShadowsOnly:shadows[i];
        }

        public void BlendFromCurrent(float seconds)
        {
            camera.transform.GetPositionAndRotation(out fromPoint,out fromRotation);
            fromFollow=following;
            fromAnchor=lastAnchor;
            blendStart=Time.time;
            blendSeconds=seconds;
        }

        float Progress=>blendSeconds<=0?1:Mathf.SmoothStep(0,1,(Time.time-blendStart)/blendSeconds);

        public Vector3 Follow(ref Vector3 anchor,ref Quaternion rotation,float length,float interior,bool snap,
            MeshCollider terrain,System.Collections.Generic.List<Plot> plots,Cabin inside)
        {
            // Blend the pivot and heading before testing camera clearance around furniture.
            if(!snap && fromFollow && Progress<1)
            {
                anchor=Vector3.Lerp(fromAnchor,anchor,Progress);
                rotation=Quaternion.Slerp(fromRotation,rotation,Progress);
            }
            lastAnchor=anchor;
            if(FirstPerson)return anchor;
            var offset=rotation*new Vector3(.46f*(1-interior),.15f,-length);
            var ray=new Ray(anchor,offset);
            float reach=offset.magnitude;
            if(terrain.Raycast(ray,out var hit,reach))reach=Mathf.Max(0,hit.distance-.18f);
            foreach(var plot in plots)
            {
                if(plot.cabin==null||plot.cabin==inside)continue;
                var box=new Bounds(new Vector3(0,1.4f,0),new Vector3(4.8f,2.8f,4.22f));
                var local=new Ray(plot.Local(anchor),Quaternion.Inverse(plot.Rotation)*ray.direction);
                if(!box.Contains(local.origin)&&box.IntersectRay(local,out float entry))
                    reach=Mathf.Min(reach,Mathf.Max(0,entry-.16f));
            }
            // Native walls and moving door panels have no legacy cabin bounds.
            int hits=Physics.SphereCastNonAlloc(anchor,.14f,ray.direction,sight,reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hits;i++)
            {
                var barrier=sight[i];
                if(barrier.transform.IsChildOf(owner) || barrier.collider is CharacterController)continue;
                reach=Mathf.Min(reach,Mathf.Max(0,barrier.distance-.06f));
            }
            arm=snap?reach:Mathf.Min(reach,arm+5*Time.deltaTime);
            return ray.GetPoint(arm);
        }

        public void Pose(Vector3 point,Quaternion rotation,float fov,bool snap,bool follow=false)
        {
            following=follow;
            if(snap || Progress>=1)blendSeconds=0;
            else if(!follow || !fromFollow)
            {
                point=Vector3.Lerp(fromPoint,point,Progress);
                rotation=Quaternion.Slerp(fromRotation,rotation,Progress);
            }
            float blend=snap?1:1-Mathf.Exp(-12*Time.unscaledDeltaTime);
            camera.fieldOfView=Mathf.Lerp(camera.fieldOfView,fov,blend);
            camera.transform.SetPositionAndRotation(point,rotation);
        }

        public void SwimMotion(float effort,float dt)=>swimActivity=Mathf.MoveTowards(swimActivity,effort,dt*2.6f);
        public Quaternion Swimming(float pitch,float yaw,out float bob)
        {
            float t=Time.time;
            bob=Mathf.Sin(t*1.35f)*.045f+Mathf.Sin(t*.63f+1.2f)*.025f+Mathf.Sin(t*3.8f)*.028f*swimActivity;
            float roll=Mathf.Sin(t*.82f)*.7f+Mathf.Sin(t*3.1f)*1.05f*swimActivity;
            return Quaternion.Euler(pitch+Mathf.Cos(t*.71f)*.45f+Mathf.Sin(t*3.8f+1.4f)*.65f*swimActivity,yaw,roll);
        }

        public void Begin(float heading,bool marine)
        {
            OrbitYaw=viewYaw=heading;
            OrbitPitch=viewPitch=54;
            Distance=marine?18:25;
            orbiting=orbitCandidate=false;
        }

        public bool Navigate(in PlayerInputFrame input,ref Vector3 focus,Vector3? pivot,bool over,float dt)
        {
            if(PearlTide.Presentation.TouchOverlay.Current is { } touch)
            {
                orbitCandidate=orbiting=false;
                touch.BuildStick();
                focus+=Quaternion.Euler(0,OrbitYaw,0)*touch.Movement*(Distance*.62f*dt);
                var old=Quaternion.Euler(OrbitPitch,OrbitYaw,0);
                OrbitYaw+=touch.Orbit.x*.25f;
                OrbitPitch=Mathf.Clamp(OrbitPitch-touch.Orbit.y*.2f,12,88);
                float next=Mathf.Clamp(Distance*Mathf.Exp(-touch.Zoom),4,155);
                if(pivot.HasValue && (touch.Orbit!=Vector2.zero || touch.Zoom!=0))
                    focus=pivot.Value+Quaternion.Euler(OrbitPitch,OrbitYaw,0)*Quaternion.Inverse(old)*(focus-pivot.Value)*(next/Distance);
                Distance=next;
                focus-=Quaternion.Euler(0,OrbitYaw,0)*new Vector3(touch.Pan.x,0,touch.Pan.y)*(Distance/Mathf.Max(1,Screen.height));
                return false;
            }
            if(input.RightDown)
            {
                pressed=input.Pointer;
                orbitCandidate=!over;
                scrolled=orbiting=false;
            }
            var move=input.Movement;
            move.y=input.Height;
            if(move.sqrMagnitude>0)focus+=Quaternion.Euler(0,OrbitYaw,0)*move.normalized*dt*Distance*(input.Sprint?.75f:.28f);
            if(input.Middle&&!over)
            {
                var ray=camera.ScreenPointToRay(input.Pointer);
                var previous=camera.ScreenPointToRay(input.Pointer-input.Look);
                var plane=new Plane(Vector3.up,focus);
                if(plane.Raycast(ray,out var a)&&plane.Raycast(previous,out var b))
                    focus+=previous.GetPoint(b)-ray.GetPoint(a);
            }
            if(orbitCandidate&&input.Pan)
            {
                orbiting|=(input.Pointer-pressed).sqrMagnitude>16;
                if(orbiting)
                {
                    var old=Quaternion.Euler(OrbitPitch,OrbitYaw,0);
                    OrbitYaw+=input.Look.x*.25f;
                    OrbitPitch=Mathf.Clamp(OrbitPitch-input.Look.y*.2f,12,88);
                    if(pivot.HasValue)
                        focus=pivot.Value+Quaternion.Euler(OrbitPitch,OrbitYaw,0)*Quaternion.Inverse(old)*(focus-pivot.Value);
                }
            }
            if(input.Scroll!=0&&!over)
            {
                scrolled=true;
                float next=Mathf.Clamp(Distance*Mathf.Exp(-input.Scroll/120*.115f),4,155);
                if(pivot.HasValue)focus=Vector3.LerpUnclamped(pivot.Value,focus,next/Distance);
                Distance=next;
            }
            if(!input.Pan)
            {
                bool cancel=orbitCandidate&&input.RightUp&&!orbiting&&!scrolled&&!over&&(input.Pointer-pressed).sqrMagnitude<=16;
                orbiting=orbitCandidate=false;
                return cancel;
            }
            return false;
        }

        public void Orbit(Vector3 focus,System.Func<Vector3,float> ground,bool marine,bool snap)
        {
            float mix=snap?1:1-Mathf.Exp(-7*Time.unscaledDeltaTime);
            viewYaw=Mathf.LerpAngle(viewYaw,OrbitYaw,mix);
            viewPitch=Mathf.LerpAngle(viewPitch,OrbitPitch,mix);
            var rot=Quaternion.Euler(viewPitch,viewYaw,0);
            var target=focus-rot*Vector3.forward*Distance;
            target.y=Mathf.Max(target.y,Mathf.Max(ground(target)+.6f,marine?-14:.55f));
            var point=Vector3.Lerp(camera.transform.position,target,mix);
            Pose(point,Quaternion.Slerp(camera.transform.rotation,rot,mix),48,snap);
        }
    }
}
