using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(140)]
    public sealed class RefreshmentTray : ExclusiveWalkFacility, IWalkFacilityAim
    {
        [Serializable]
        struct Serving
        {
            public Transform item;
            // Contact point on the fruit, rim, or tip of the straw, in the item's local space.
            public Vector3 lip;
            public float gripRadius;
            public float tilt;
        }

        [SerializeField] bool drinks;
        [SerializeField] Serving[] servings;
        BoxCollider useArea;
        Serving selected;
        Transform rack;
        Vector3 socket, entrySide;
        Quaternion restRotation;
        float turn, entryRadius, standingRadius, standingY;
        float elapsed;
        const float Duration = 3.8f;

        public override string UseName => drinks ? GameText.Get("RefreshmentTray.UseName") : GameText.Get("RefreshmentTray.UseName.2");
        public override string UseAction => drinks ? GameText.Get("RefreshmentTray.UseAction") : GameText.Get("RefreshmentTray.UseAction.2");
        public override string Controls => GameText.Get("RefreshmentTray.Controls");
        public override bool Configured => servings != null && servings.Length > 0;
        internal override bool UsesHands => true;
        float AtTray => Ease(0f, .62f, elapsed) * (1f - Ease(3.14f, Duration, elapsed));
        Vector3 Side => Quaternion.AngleAxis(turn * AtTray, Vector3.up) * entrySide;
        public override Vector3 Direction => InUse ? -Side : transform.forward;
        internal override Quaternion UseRotation => Quaternion.LookRotation(Direction, Vector3.up);
        public override Vector3 UsePosition => InUse ? transform.position + Vector3.up * standingY
            + Side * Mathf.Lerp(entryRadius, standingRadius, AtTray) : transform.position;
        public override WalkMotion Motion => WalkMotion.Idle;
        public override Vector3 Approach(int side) => transform.TransformPoint(new Vector3(.95f * side, 0, 0));

        void Awake()
        {
            // The float disables solid hull colliders while afloat. This separate aim volume travels with the deck.
            useArea = gameObject.AddComponent<BoxCollider>();
            useArea.isTrigger = true;
            useArea.center = new Vector3(0, .24f, 0);
            useArea.size = new Vector3(1.68f, .52f, 1.38f);
        }

        bool IWalkFacilityAim.RaycastUseArea(Ray ray, float limit, out RaycastHit hit) =>
            useArea.Raycast(ray, out hit, limit);

        protected override void OnBegin()
        {
            var entry = Vector3.ProjectOnPlane(User.transform.position - transform.position, Vector3.up);
            entryRadius = entry.magnitude;
            entrySide = entryRadius > .01f ? entry / entryRadius : Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            // Choose among the servings within reach of this side; the actor need only shift a little.
            var rimPoint = transform.position + entrySide * .8f;
            float nearest = float.PositiveInfinity;
            foreach (var serving in servings) nearest = Mathf.Min(nearest, Vector3.Distance(serving.item.position, rimPoint));
            int count = 0;
            foreach (var serving in servings)
            {
                if (Vector3.Distance(serving.item.position, rimPoint) > nearest + .38f) continue;
                count++;
                if (UnityEngine.Random.Range(0, count) == 0) selected = serving;
            }
            rack = selected.item.parent;
            socket = selected.item.localPosition;
            restRotation = selected.item.localRotation;
            var side = Vector3.ProjectOnPlane(selected.item.position - transform.position, Vector3.up).normalized;
            if (side.sqrMagnitude < .01f) side = entrySide;
            turn = Mathf.Clamp(Vector3.SignedAngle(entrySide, side, Vector3.up), -50f, 50f);
            // Slide around the rim, keeping the torso outside the tray even for a far-side pick.
            var local = transform.InverseTransformVector(Quaternion.AngleAxis(turn, Vector3.up) * entrySide);
            float rim = 1f / Mathf.Sqrt(local.x * local.x / (.80f * .80f) + local.z * local.z / (.65f * .65f));
            standingRadius = rim + .12f;
            standingY = Mathf.Max(User.transform.position.y - transform.position.y, -WalkWater.SurfaceFloatDepth);
            elapsed = 0f;
        }

        protected override bool Advance(Vector3 input, float dt)
        {
            elapsed += dt;
            return elapsed >= Duration;
        }

        static float Ease(float start, float end, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        void LateUpdate()
        {
            if (!InUse || !selected.item || !rack) return;
            // Use the moving socket, so a wave during the sip cannot change the return location.
            var home = rack.TransformPoint(socket);
            var homeRotation = rack.rotation * restRotation;
            float grip = AtTray;
            float lift = Ease(.62f, 1.40f, elapsed) * (1f - Ease(2.44f, 3.14f, elapsed));
            float taste = Ease(1.32f, 1.70f, elapsed) * (1f - Ease(2.10f, 2.46f, elapsed));
            var facing = UseRotation;
            float nod = drinks ? -5f * taste : 6f * taste * Mathf.Cos((elapsed - 1.7f) * 9f);
            var rotation = Quaternion.AngleAxis(-selected.tilt * taste, facing * Vector3.right) * homeRotation;
            var player = User as IslandWalkPlayer;
            var avatar = player ? player.VisibleAvatar : (User as IslandResident)?.avatar;
            Vector3 mouth;
            if (avatar != null)
                mouth = avatar.RefreshmentMouth(home, facing, grip * (1f - lift), nod);
            else if (player)
            {
                var view = player.ViewCamera.transform;
                mouth = view.TransformPoint(new Vector3(.09f, -.13f, .41f));
            }
            else return;

            var lip = rotation * Vector3.Scale(selected.lip, selected.item.lossyScale);
            var center = Vector3.Lerp(home, mouth - lip, lift) + Vector3.up * (.075f * Mathf.Sin(lift * Mathf.PI));
            if (avatar != null)
            {
                var offset = facing * new Vector3(selected.gripRadius, -.025f, -.045f);
                var wrist = avatar.ReachFor(center + offset, facing * new Vector3(1f, -.55f, -.35f), grip);
                center = Vector3.Lerp(center, wrist - offset, Mathf.SmoothStep(0, 1, lift * 4));
            }
            selected.item.SetPositionAndRotation(center, rotation);
        }

        protected override void OnEnd()
        {
            if (selected.item) selected.item.SetLocalPositionAndRotation(socket, restRotation);
            selected = default;
            rack = null;
        }
    }
}
