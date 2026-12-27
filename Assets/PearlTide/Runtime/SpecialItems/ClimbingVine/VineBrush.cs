using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // Both tools operate on the same visible patch in world space, not a screen-space cylinder.
    public sealed class VineBrush
    {
        public const float FeedRadius=1.5f, TrimRadius=.38f;
        public Vector3 Center {get; private set;}
        public Vector3 Normal {get; private set;}
        public float Radius {get; private set;}
        public float Strength {get; private set;}=1;
        // A flat core and a smooth, zero-slope falloff at both radii.
        // Lip routing already checks each swept segment for collisions.
        public float Weight(Vector3 p)
        {
            float u=Vector3.Distance(p,Center)/Radius;
            return Strength*Mathf.SmoothStep(1,0,2*u-1);
        }
        public float VisibleWeight(Vector3 p)=>Contains(p)?Weight(p):0;
        public bool Trim(ClimbingVinePart plant)
        {
            BeginQuery();
            // Bound the world sphere in pot space even under non-uniform scale.
            var inv=pot.worldToLocalMatrix;
            float Extent(int i)=>((Vector3)inv.GetRow(i)).magnitude*(Radius+.001f);
            var bounds=new Bounds(inv.MultiplyPoint3x4(Center),2*new Vector3(Extent(0),Extent(1),Extent(2)));
            var world=pot.localToWorldMatrix;
            return plant.TrimWeighted(p=>VisibleWeight(world.MultiplyPoint3x4(p)),bounds);
        }
        readonly RaycastHit[] hits=new RaycastHit[64];
        readonly PhysicsScene scene;
        readonly Transform pot;
        public VineBrush(Transform root)
        {
            pot=root;
            scene=pot.gameObject.scene.GetPhysicsScene();
        }

        // Many rays and clearance tests touch the same colliders during a single stroke.
        // Never retain a classification across pointer updates or scene changes.
        enum Surface { Ignore, Obstacle, Fixed }
        readonly Dictionary<Collider, Surface> surfaces = new();
        internal void BeginQuery() => surfaces.Clear();

        Surface Classify(Collider c)
        {
            if (!c) return Surface.Ignore;
            if (surfaces.TryGetValue(c, out var cached)) return cached;
            if (c.isTrigger || c is CharacterController || c.transform.IsChildOf(pot) ||
                c.GetComponentInParent<ClimbingVine>(true))
                return surfaces[c] = Surface.Ignore;
            return surfaces[c] = MovingSurface.CanMove(c) ? Surface.Obstacle : Surface.Fixed;
        }

        internal bool Blocks(Collider c) => Classify(c) != Surface.Ignore;
        internal bool Support(Collider c) => Classify(c) == Surface.Fixed;

        // A moving object hides the wall behind it, even though it cannot host a shoot.
        internal bool Probe(Vector3 p,Vector3 dir,float range,out RaycastHit result) =>
            Trace(p,dir,range,out result) && Support(result.collider);

        bool Trace(Vector3 p,Vector3 dir,float range,out RaycastHit result)
        {
            result=default;
            int count=scene.Raycast(p,dir,hits,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];
                if(hit.distance>=best || !Blocks(hit.collider))continue;
                result=hit;best=hit.distance;
            }
            return best<float.PositiveInfinity;
        }

        // Check both directions: walls, roofs and cutaways can use one-sided mesh colliders.
        public bool Open(Vector3 a,Vector3 b)
        {
            var v=b-a;
            float length=v.magnitude;
            if(length<.002f)return true;
            var dir=v/length;
            return !Trace(a,dir,length-.001f,out _) && !Trace(b,-dir,length-.001f,out _);
        }

        public void Set(Vector3 p,Vector3 normal,bool feed,float radius=0,float strength=1)
        {
            Center=p;Normal=normal.normalized;Radius=radius>0?radius:feed?FeedRadius:TrimRadius;
            Strength=Mathf.Clamp01(strength);
        }
        public bool Contains(Vector3 p)=>(p-Center).sqrMagnitude<=Radius*Radius && Open(Center,p);

        public bool Aim(Camera camera,Vector2 pointer,ClimbingVinePart data,bool feed,float radius=0,float strength=1)
        {
            BeginQuery();
            var ray=camera.ScreenPointToRay(pointer);
            bool blocked=Trace(ray.origin,ray.direction,camera.farClipPlane,out var hit);
            float depth=blocked?hit.distance:camera.farClipPlane;
            bool surface=blocked && Support(hit.collider);
            var target=hit.point+hit.normal*.085f;
            if(surface && hit.normal.y>.25f && hit.collider.TryGetComponent<HouseVisualPart>(out var part)
                && part.kind==HouseVisualPartKind.Roof)
                target+=hit.normal*.145f;
            var normal=hit.normal;
            bool found=surface;
            // Snap to a visible stem (including suspended tendrils) or the pot.
            void Consider(Vector3 p,float width,Vector3 n)
            {
                float z=Vector3.Dot(p-ray.origin,ray.direction);
                if(z<=0 || z>depth || (ray.GetPoint(z)-p).sqrMagnitude>width*width || !Open(ray.origin,p))return;
                normal=Vector3.Dot(n,-ray.direction)>.3f?n:-ray.direction;
                depth=z;target=p;found=true;
            }
            if(feed)
            {
                var bud=data.samples.Count>0?data.samples[0].point:ClimbingVine.Bud;
                Consider(pot.TransformPoint(bud),.24f,-ray.direction);
                if((ray.GetPoint(Vector3.Dot(pot.position-ray.origin,ray.direction))-pot.position).sqrMagnitude<.06f)
                    Consider(pot.TransformPoint(bud),.58f,-ray.direction);
            }
            for(int i=1;i<data.samples.Count;i++)
            {
                var s=data.samples[i];
                if(s.parent<0)continue;
                var a=pot.TransformPoint(data.samples[s.parent].point);
                var b=pot.TransformPoint(s.point);
                var line=Vector3.ProjectOnPlane(b-a,ray.direction);
                float u=Mathf.Clamp01(Vector3.Dot(ray.origin-a,line)/Mathf.Max(.000001f,line.sqrMagnitude));
                Consider(Vector3.Lerp(a,b,u),.15f,pot.TransformDirection(s.normal));
            }
            if(found)Set(target,normal,feed,radius,strength);
            return found;
        }
    }
}
