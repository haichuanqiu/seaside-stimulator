using UnityEngine;

namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider), typeof(MeshRenderer))]
    public sealed class WalkBeachBall : ResidentItem, IIslandInteraction, IWalkPickup
    {
        HandAction IWalkPickup.TryPickup(WalkBackpack bag, HandInput input)
        {
            if (!isActiveAndEnabled || !transform.IsChildOf(bag.Walker.WorldRoot)) return HandAction.None;
            var index = bag.FindEmptyQuickSlot();
            bag.ShowPickupHint(index < 0 ? GameText.Get("WalkBeachBall.TryPickup") : GameText.Get("WalkBeachBall.TryPickup.2"));
            if (index < 0) return HandAction.None;
            if (input.primaryPressed) bag.PackBall(this, index);
            return HandAction.Primary;
        }

        internal BeachBallPlay Play { get; private set; }
        internal BeachBallPlay PendingReturn { get; set; }
        bool NeedsReturn => PendingReturn != null && PendingReturn.HasResident;
        protected override string ActivityTag => NeedsReturn ? ReturnItem : Nearby;
        internal override bool DiscoverableBy(IslandResident actor) => CanReserve && !actor.InWater &&
            actor.ReadyToSocialize && (actor.transform.position - transform.position).sqrMagnitude <= 100f && actor.Sees(this);
        internal override void ApplyPose(WalkAvatar avatar, Quaternion facing, WalkMotion motion) => avatar.PoseReceiving(facing, motion);
        internal override ResidentActivityPose PoseFor(IslandResident actor, bool stationary) =>
            Play?.PoseFor(actor, stationary) ?? default;
        protected override bool Plan(IslandResident actor)
        {
            if (NeedsReturn)
            {
                if (!PendingReturn.BelongsTo(actor) || Holder || resident || Time.time < nextResidentPickup ||
                    (actor.transform.position - transform.position).sqrMagnitude > 144f ||
                    !PendingReturn.ApproachBall() || !Reserve(actor)) return false;
                Play = PendingReturn;
                return true;
            }
            if (!DiscoverableBy(actor)) return false;
            var play = new BeachBallPlay(this, actor);
            if (!play.ApproachBall() || !Reserve(actor)) return false;
            Play = play;
            return true;
        }

        public override System.Collections.IEnumerator Use(IslandResident actor)
        {
            if (ReservedBy(actor) && Play != null)
                yield return Play == PendingReturn ? Play.FinishReturn() : Play.PlayCatch();
        }
        public override void Cancel(IslandResident actor)
        {
            if (Play == null || !Play.Includes(actor)) return;
            if (Play.BelongsTo(actor)) Play.EndBallGame();
            else Play.ReleasePlaymate();
        }
        void LateUpdate()
        {
            Play?.FollowHand();
            if (Holder && Holder.TryGetComponent<IslandWalkPlayer>(out var player))
            {
                skin.enabled = player.TryBallCenter(this,out var center);
                if (skin.enabled)
                {
                    float reach = Mathf.SmoothStep(0,1,(Time.time-pickupStarted-.12f)/.23f);
                    transform.position = Vector3.Lerp(pickupOrigin, center, reach);
                }
            }
        }

        Rigidbody body;
        Vector3 pickupOrigin;
        float pickupStarted;
        SphereCollider shell;
        CharacterController ignoredWalker;
        MeshRenderer skin;
        Vector3 home;
        Quaternion facing;
        bool walking, flightPaused;
        internal Transform Holder { get; private set; }
        internal Transform LastThrower { get; private set; }
        internal Transform CaughtFrom { get; private set; }
        internal bool InFlight { get; private set; }
        internal Vector3 Velocity => body.linearVelocity;
        internal const float ThrowSpeed = 8f, UpwardBoost = 1.5f;
        internal float ReleaseDistance => .65f + Radius;
        Vector3 pausedVelocity, pausedSpin;
        IslandResident resident;
        float nextResidentPickup;
        float ignoreThrowerUntil;

        internal bool CanReserve => isActiveAndEnabled && !Holder && !resident && Time.time >= nextResidentPickup;
        internal bool ReservedBy(IslandResident who) => isActiveAndEnabled && resident == who;
        internal bool Reserve(IslandResident who)
        {
            if (!CanReserve) return false;
            resident = who;
            return true;
        }

        internal float BallRadius => Radius;
        internal ItemGrip Grip(bool left = false) => new ItemGrip(.075f + BallRadius * .72f, BallRadius * .23f, left);

        internal void Release(IslandResident who)
        {
            if (resident != who) return;
            resident = null;
            Play = null;
            ResumeFlight();
            nextResidentPickup = NeedsReturn ? Time.time + .5f : Time.time + 10f;
        }

        internal void PutDown(Transform who)
        {
            if (Holder != who) return;
            Holder = LastThrower = CaughtFrom = null;
            InFlight = false;
            body.position = transform.position;
            body.rotation = transform.rotation;
            shell.enabled = skin.enabled = true;
            body.isKinematic = false;
            if (Physics.Raycast(transform.position, Vector3.down, Radius + .06f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) body.Sleep();
            else body.WakeUp();
        }

        internal bool PlaceFromHand(Transform who, Ray aim)
        {
            if (Holder != who) return false;
            var direction = Vector3.ProjectOnPlane(aim.direction, Vector3.up).normalized;
            if (direction.sqrMagnitude < .1f) direction = who.forward;
            float distance = ReleaseDistance;
            var point = aim.origin + direction * distance;
            foreach (var obstacle in Physics.OverlapCapsule(aim.origin, point, Radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!obstacle.transform.IsChildOf(who)) return false;
            if (Physics.SphereCast(point, Radius, Vector3.down, out var floor, 2.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                point += Vector3.down * Mathf.Max(0, floor.distance - .02f);
            transform.position = point;
            PutDown(who);
            return true;
        }
        public Sprite icon;
        float Radius => shell.radius * Mathf.Abs(transform.lossyScale.x);

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            shell = GetComponent<SphereCollider>();
            skin = GetComponent<MeshRenderer>();
            home = transform.localPosition;
            facing = transform.localRotation;
        }

        void FixedUpdate()
        {
            var player = IslandWalkPlayer.Active;
            var session = IslandResidents.For(transform);
            if (player && (!player.WorldRoot || !transform.IsChildOf(player.WorldRoot))) player = null;
            if (!player && !session && ShoreContact.Current==null)
            {
                if (walking) ResetEntity();
                return;
            }
            if (!walking)
            {
                walking = true;
                transform.SetLocalPositionAndRotation(home, facing);
                body.position = transform.position;
                body.rotation = transform.rotation;
                body.isKinematic = false;
            }
            if (Holder) return;
            bool paused = player && (player.Paused || player.MenuOpen);
            if (resident && paused)
            {
                if (!flightPaused)
                {
                    pausedVelocity=body.linearVelocity; pausedSpin=body.angularVelocity;
                    StopBody(); flightPaused=true;
                }
                return;
            }
            ResumeFlight();
            var p = body.worldCenterOfMass;
            float radius = Radius;
            float level = WalkWater.PoolSurface(p-Vector3.up*radius,out var pool)
                ? pool : session ? session.WaterHeight(p) : WalkWater.SeaHeight(p,Time.time,WalkWater.MeanSeaLevel);
            float depth = (level + radius - p.y) / Mathf.Max(.01f,radius);
            if (Time.time >= ignoreThrowerUntil)
                IgnoreWalker(depth > 0f && player ? player.GetComponent<CharacterController>() : null);
            if (depth <= 0f) return;
            InFlight = false;
            float immersion = Mathf.Clamp01(depth);
            var drift = (!player && ShoreContact.Current==null) || paused ? Vector3.zero :
                WalkFloatingProp.AvoidPlayer(Vector3.zero, p, radius, level, player);
            var drag = (Vector3.ClampMagnitude(drift, .8f) - body.linearVelocity) * (3.2f * immersion);
            body.AddForce(Vector3.up * (-Physics.gravity.y * 4f * immersion) + drag, ForceMode.Acceleration);
        }

        void ResumeFlight()
        {
            if (!flightPaused) return;
            flightPaused=false; body.isKinematic=false;
            body.linearVelocity=pausedVelocity; body.angularVelocity=pausedSpin;
        }

        void IgnoreWalker(CharacterController walker)
        {
            if (walker == ignoredWalker) return;
            if (ignoredWalker && shell.enabled) Physics.IgnoreCollision(shell, ignoredWalker, false);
            ignoredWalker = walker;
            if (walker) Physics.IgnoreCollision(shell, walker, true);
        }

        void OnCollisionEnter(Collision collision) => CheckLanding(collision);
        void OnCollisionStay(Collision collision) => CheckLanding(collision);
        void CheckLanding(Collision collision)
        {
            if (!InFlight || collision.collider.GetComponentInParent<IslandWalkPlayer>() ||
                collision.collider.GetComponentInParent<IslandResident>()) return;
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y > .35f) { InFlight = false; return; }
        }

        internal bool TryPack(Transform who)
        {
            if (!who || Holder || !isActiveAndEnabled) return false;
            ResumeFlight();
            IgnoreWalker(null);
            walking = true;
            Holder = who;
            CaughtFrom = InFlight ? LastThrower : null;
            pickupOrigin = transform.position;
            pickupStarted = CaughtFrom ? Time.time - 1f : Time.time;
            InFlight = false;
            StopBody();
            shell.enabled = false;
            skin.enabled = !who.TryGetComponent<IslandWalkPlayer>(out _);
            return true;
        }

        void StopBody()
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }

        internal float Damping => body.linearDamping;
        internal bool Throw(Ray ray, Transform who, Vector3? launchVelocity = null)
        {
            if (!who || Holder != who) return false;
            float radius = Radius;
            var spawn = launchVelocity.HasValue ? ray.origin : ray.GetPoint(ReleaseDistance);
            if (!launchVelocity.HasValue && who.TryGetComponent<IslandWalkPlayer>(out var player) &&
                player.TryBallCenter(this,out var hand))
            {
                var aimPoint = Physics.Raycast(ray,out var sight,80f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    ? sight.point : ray.GetPoint(80f);
                spawn = hand;
                ray = new Ray(hand,aimPoint-hand);
            }
            foreach (var obstacle in Physics.OverlapCapsule(ray.origin,spawn,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (!obstacle.transform.IsChildOf(who)) return false;
            body.position = spawn;
            transform.position = spawn;
            Holder = null;
            LastThrower = who;
            InFlight = true;
            shell.enabled = skin.enabled = true;
            if (who.TryGetComponent<CharacterController>(out var walker))
            {
                IgnoreWalker(walker);
                ignoreThrowerUntil = Time.time + .25f;
            }
            body.isKinematic = false;
            body.linearVelocity = launchVelocity ?? (ray.direction * ThrowSpeed + Vector3.up * UpwardBoost);
            body.angularVelocity = who.right * 5f;
            return true;
        }

        internal void ResetEntity()
        {
            Play?.EndBallGame();
            PendingReturn = null;
            Play = null;
            resident = null;
            Holder = LastThrower = CaughtFrom = null;
            InFlight = flightPaused = false;
            nextResidentPickup = 0;
            ignoreThrowerUntil = 0;
            if (!walking || !body) return;
            IgnoreWalker(null);
            StopBody();
            walking = false;
            transform.SetLocalPositionAndRotation(home,facing);
            body.position = transform.position;
            body.rotation = transform.rotation;
            shell.enabled = skin.enabled = true;
        }

        protected override void OnDisable() { base.OnDisable(); ResetEntity(); }
        void IIslandInteraction.ResetInteraction(InteractionReset reason) => ResetEntity();
    }
}
