using System.Collections.Generic;
using UnityEngine;
namespace PearlTide.Presentation
{
    // World interaction owns a copy of the generated surface path, independent of saved nodes.
    public sealed class WalkSlide : WalkFacility
    {
        public float interactionRadius=2.5f,initialSpeed=2,maxSpeed=9;
        [Min(.1f)] public float launchInterval = 1f;
        sealed class Rider { public float progress, speed; }
        readonly Dictionary<Component,Rider> riders = new();
        float nextLaunch;
        Component approaching;
        internal override bool InUse => riders.Count > 0;
        internal override bool AvailableTo(Component actor) => base.AvailableTo(actor) && (!approaching || approaching == actor);
        internal override bool Reserve(Component actor)
        {
            if (!AvailableTo(actor)) return false;
            approaching = actor;
            return true;
        }
        protected override bool ReservedFor(IslandResident actor) => actor && approaching == actor &&
            isActiveAndEnabled && Configured && actor.Doing(this);
        internal override bool UsedBy(Component actor) => actor && riders.ContainsKey(actor);
        internal override bool Begin(Component actor, Vector3 position)
        {
            if (!actor || !Configured || !isActiveAndEnabled || UsedBy(actor) || Time.time < nextLaunch ||
                Vector3.Distance(position, UsePosition) > Reach) return false;
            if (approaching == actor) approaching = null;
            riders.Add(actor,new Rider { speed = initialSpeed });
            nextLaunch = Time.time + launchInterval;
            return true;
        }
        internal override void Release(Component actor)
        {
            if (!ReferenceEquals(actor,null)) riders.Remove(actor);
            if (approaching == actor) approaching = null;
        }
        public override void ResetInteraction(InteractionReset reason)
        {
            riders.Clear();
            nextLaunch = 0;
            if (approaching is IslandResident resident && resident && resident.Doing(this)) resident.StopRoute();
            approaching = null;
        }
        protected override void OnDisable()
        {
            ResetInteraction(default);
            base.OnDisable();
        }
        float ProgressFor(Component actor) => riders.TryGetValue(actor,out var rider) ? rider.progress : 0f;
        internal override Vector3 PositionFor(Component actor) => Point(ProgressFor(actor));
        internal override Vector3 DirectionFor(Component actor) => Tangent(ProgressFor(actor)).normalized;
        internal override Quaternion RotationFor(Component actor) => Quaternion.LookRotation(DirectionFor(actor), transform.up);
        internal override Vector3? HipFor(Component actor) => PositionFor(actor) + RotationFor(actor) * Vector3.up * .16f;
        public override bool UseWhenAimed => false;
        public override float VisitDuration => float.PositiveInfinity;
        public override bool Configured => points.Count >= 2;
        public override bool CanHostResident => Configured;
        public override float Reach => interactionRadius;
        public override Vector3 UsePosition => points.Count < 2 ? transform.position : Point(0);
        public override Vector3 Direction => points.Count < 2 ? transform.forward : Tangent(0).normalized;
        public override WalkMotion Motion => WalkMotion.Slide;
        public override WalkMotion? EntryClip => WalkMotion.SlideEnter;
        public override WalkMotion? ExitClip => WalkMotion.SlideExit;
        internal override Vector3? HipAnchor => UsePosition + UseRotation * Vector3.up * .16f;
        [SerializeField] Vector3 stairFoot;
        [SerializeField] bool hasStairFoot;
        Vector3 Foot
        {
            get
            {
                if (hasStairFoot) return transform.TransformPoint(stairFoot);
                // Slides serialized before the stair foot was stored used the default 48-degree stairs.
                var heading = Vector3.ProjectOnPlane(points[1] - points[0], Vector3.up).normalized;
                float height = Mathf.Max(.4f, points[0].y);
                return transform.TransformPoint(points[0] - height * (Vector3.up + heading / Mathf.Tan(48f * Mathf.Deg2Rad)));
            }
        }
        public override Vector3 Approach(int side) => Foot;
        Vector3 residentLanding;
        protected override bool Plan(IslandResident actor)
        {
            if (!AvailableTo(actor) || Vector3.Distance(actor.transform.position, Foot) > 35f) return false;
            if (!actor.agent.isOnNavMesh) return false;
            var end = Point(1);
            var path = new UnityEngine.AI.NavMeshPath();
            var direction = Vector3.ProjectOnPlane(Tangent(1), Vector3.up).normalized;
            // A water outlet may be below the navigation surface used for swimming.
            var surface = new Vector3(end.x, actor.island.WaterHeight(end) - 1.4f, end.z);
            for (int i = 0; i < 4; i++)
            {
                var probe = i < 2 ? end : surface;
                if (i >= 2 && end.y > surface.y + 3f) break;
                if (i % 2 == 0) probe += direction * 1.2f;
                if (!IslandResidents.Sample(probe, 2f, out var landing)) continue;
                if (!actor.agent.CalculatePath(landing, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                if (!actor.Route(Foot, 1.4f)) return false;
                residentLanding = landing;
                return Reserve(actor);
            }
            return false;
        }
        public override System.Collections.IEnumerator Use(IslandResident actor)
        {
            bool CanContinue() => ReservedFor(actor);
            yield return actor.Travel(CanContinue);
            if (!CanContinue() || !actor.Arrived || Vector3.Distance(actor.transform.position, Foot) > 1.7f) yield break;
            yield return actor.FollowInteractionPath(CanContinue, Foot, Point(0));
            while (CanContinue() && Time.time < nextLaunch) yield return null;
            if (!CanContinue() || !Begin(actor, actor.visual.position)) yield break;
            yield return Ride(actor);
            if (this && UsedBy(actor)) actor.agent.Warp(residentLanding);
        }
        internal override bool Step(Component actor, Vector3 input, float dt)
        {
            if (points.Count < 2 || !riders.TryGetValue(actor,out var rider)) return true;
            var tangent = Tangent(rider.progress);
            rider.speed = Mathf.Min(maxSpeed, rider.speed + Mathf.Max(1, -9.81f * tangent.normalized.y) * dt);
            rider.progress = Mathf.Min(1, rider.progress + rider.speed * dt / Mathf.Max(.1f, tangent.magnitude));
            return rider.progress >= 1;
        }
        [SerializeField] List<Vector3> points=new List<Vector3>();
        [SerializeField] float entranceWidth = 1.5f;
        BoxCollider entrance;
        protected override void Start()
        {
            SyncEntrance();
            base.Start();
        }
        public void SetPath(IReadOnlyList<Vector3> path, float width = 1.5f)
        {
            points.Clear();
            foreach (var p in path) points.Add(p + Vector3.up * .27f);
            entranceWidth = width;
            SyncEntrance();
        }
        void SyncEntrance()
        {
            if (!Application.isPlaying) return;
            if (!Configured)
            {
                if (entrance) entrance.enabled = false;
                return;
            }
            if (!entrance)
            {
                var gate = new GameObject("Slide entrance trigger");
                gate.layer = gameObject.layer;
                gate.transform.SetParent(transform, false);
                entrance = gate.AddComponent<BoxCollider>();
                entrance.isTrigger = true;
                var body = gate.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
            }
            var forward = Vector3.ProjectOnPlane(points[1] - points[0], Vector3.up);
            entrance.transform.localPosition = points[0];
            entrance.transform.localRotation = forward.sqrMagnitude > .000001f ? Quaternion.LookRotation(forward) : Quaternion.identity;
            // Include the final stair treads as well as the start of the chute.
            entrance.center = new Vector3(0, .15f, .15f);
            entrance.size = new Vector3(entranceWidth + .16f, 1.45f, 1.6f);
            entrance.enabled = true;
        }
        internal bool IsEntrance(Collider contact) => contact == entrance;
        internal bool AtEntrance(Collider contact, Vector3 feet)
        {
            if (contact != entrance || !Configured) return false;
            // The capsule can touch the box from the stairs before the player's feet reach the lip.
            var point = entrance.transform.InverseTransformPoint(feet);
            return new Bounds(entrance.center, entrance.size).Contains(point);
        }
        public void SetStairFoot(Vector3 foot) { stairFoot = foot; hasStairFoot = true; }
        // A narrow automatic trigger at the lip, with a wider manual approach on the deck.
        public bool CanBoard(Component rider,Vector3 feet,bool automatic)
        {
            if(!entrance || !entrance.enabled || !AvailableTo(rider) || UsedBy(rider) ||
               Time.time<nextLaunch || (feet-UsePosition).sqrMagnitude>Reach*Reach)return false;
            if(AtEntrance(entrance,feet))return true;
            if(automatic)return false;
            var local=entrance.transform.InverseTransformPoint(feet);
            if(Mathf.Abs(local.x)>entranceWidth*.5f+.45f || Mathf.Abs(local.y)>.82f ||
               local.z< -1.85f || local.z>.95f)return false;
            if(Physics.Linecast(feet+Vector3.up*1.05f,UsePosition+Vector3.up*.48f,out var hit,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(transform) || hit.transform==rider.transform.parent;
            return true;
        }
        public static WalkSlide NearbyEntrance(Component rider,Vector3 feet)
        {
            WalkSlide nearest=null;
            float best=float.PositiveInfinity;
            foreach(var item in Items)
            {
                if(item is not WalkSlide chute || !chute || !chute.CanBoard(rider,feet,false))continue;
                if(chute.AtEntrance(chute.entrance,feet))return chute;
                float d=(chute.UsePosition-feet).sqrMagnitude;
                if(d<best){nearest=chute;best=d;}
            }
            return nearest;
        }
        public bool Launch(Component rider,Vector3 feet,bool automatic)=>
            CanBoard(rider,feet,automatic) && Begin(rider,feet);
        public bool RideActive(Component rider)=>isActiveAndEnabled && Configured && UsedBy(rider);
        public bool AdvanceRide(Component rider,float dt,out Vector3 position,out Quaternion facing)
        {
            bool complete=Step(rider,Vector3.zero,dt);
            position=PositionFor(rider);
            facing=RotationFor(rider);
            return complete;
        }
        public void EndRide(Component rider)=>Release(rider);
        public float PathLength { get { float length=0; for(int i=1;i<points.Count;i++) length+=transform.TransformVector(points[i]-points[i-1]).magnitude; return length; } }
        public Vector3 Point(float t){float scaled=Mathf.Clamp01(t)*(points.Count-1);int i=Mathf.Min(points.Count-2,Mathf.FloorToInt(scaled));return transform.TransformPoint(Vector3.Lerp(points[i],points[i+1],scaled-i));}
        public Vector3 Tangent(float t){float a=Mathf.Max(0,t-.001f),b=Mathf.Min(1,t+.001f);return (Point(b)-Point(a))/Mathf.Max(.00001f,b-a);}
    }
}
