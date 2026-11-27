using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // World interaction owns a copy of the generated surface path, independent of saved nodes.
    public sealed class WalkSlide : WalkFacility
    {
        public float interactionRadius=2.5f,initialSpeed=2,maxSpeed=9;
        float progress, speed;
        public override bool UseWhenAimed => false;
        public override float VisitDuration => float.PositiveInfinity;
        public override bool Configured => points.Count >= 2;
        public override bool CanHostResident => Configured;
        public override float Reach => interactionRadius;
        public override Vector3 UsePosition => points.Count < 2 ? transform.position : Point(InUse ? progress : 0f);
        public override Vector3 Direction => points.Count < 2 ? transform.forward : Tangent(progress).normalized;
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
            if (!CanContinue() || !Begin(actor, actor.visual.position)) yield break;
            yield return Ride(actor);
            if (this && UsedBy(actor)) actor.agent.Warp(residentLanding);
        }
        protected override void OnBegin() { progress = 0; speed = initialSpeed; }
        protected override bool Advance(Vector3 input, float dt)
        {
            if (points.Count < 2) return true;
            var tangent = Tangent(progress);
            speed = Mathf.Min(maxSpeed, speed + Mathf.Max(1, -9.81f * tangent.normalized.y) * dt);
            progress = Mathf.Min(1, progress + speed * dt / Mathf.Max(.1f, tangent.magnitude));
            return progress >= 1;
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
            entrance.center = new Vector3(0, .35f, .45f);
            entrance.size = new Vector3(entranceWidth, 1.6f, 1f);
            entrance.enabled = true;
        }
        internal bool AtEntrance(Collider contact, Vector3 feet)
        {
            if (contact != entrance || !Configured) return false;
            // The capsule can touch the box from the stairs before the player's feet reach the lip.
            var point = entrance.transform.InverseTransformPoint(feet);
            return Mathf.Abs(point.x) <= entranceWidth * .5f && point.z >= -.05f && point.z <= .95f &&
                point.y >= -.45f && point.y <= .6f;
        }
        public void SetStairFoot(Vector3 foot) { stairFoot = foot; hasStairFoot = true; }
        public float PathLength { get { float length=0; for(int i=1;i<points.Count;i++) length+=transform.TransformVector(points[i]-points[i-1]).magnitude; return length; } }
        public Vector3 Point(float t){float scaled=Mathf.Clamp01(t)*(points.Count-1);int i=Mathf.Min(points.Count-2,Mathf.FloorToInt(scaled));return transform.TransformPoint(Vector3.Lerp(points[i],points[i+1],scaled-i));}
        public Vector3 Tangent(float t){float a=Mathf.Max(0,t-.001f),b=Mathf.Min(1,t+.001f);return (Point(b)-Point(a))/Mathf.Max(.00001f,b-a);}
    }
}
