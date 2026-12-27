using Random=UnityEngine.Random;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace PearlTide.Presentation
{
    [RequireComponent(typeof(ResidentConversation), typeof(ResidentCoast))]
    public sealed class IslandResident : MonoBehaviour, IMovingSurface
    {
        IslandResidentActionsController _actionsFeature;
        internal IslandResidentActionsController ActionsFeature => _actionsFeature ??= new IslandResidentActionsController(this);
        IslandResidentItemHandlingController _itemHandlingFeature;
        internal IslandResidentItemHandlingController ItemHandlingFeature => _itemHandlingFeature ??= new IslandResidentItemHandlingController(this);
        IslandResidentNavigationController _navigationFeature;
        internal IslandResidentNavigationController NavigationFeature => _navigationFeature ??= new IslandResidentNavigationController(this);
        [SerializeField] ResidentAge age;
        enum Activity { Explore, Facility, Visit, Play }
        ISandWalkerTracks tracks;
        float walkSpeed, runSpeed;
        float wadingRate = 1f;
        bool running;
        float WalkRate => running ? 1f : wadingRate;

        internal ResidentActivity activeActivity, partnerActivity;
        internal ResidentActivity[] BuiltIns { get; private set; } = System.Array.Empty<ResidentActivity>();
        internal ResidentHomeDeck[] HomeDecks { get; private set; }
        IslandResidents.Entrance doorway;

        bool available;
        internal bool indoors, crossing;
        float nextHomeAttempt;
        ResidentAttraction nextOuting;
        Activity previous;
        bool lookingAround;
        Vector3 visitCenter;
        float visitRadius;
        int localStops;

        internal void Initialize(IslandResidents owner, WalkLandmark home, int style)
        {
            island = owner;
            Home = home;
            HomeDecks = home.GetComponentsInChildren<ResidentHomeDeck>(true);
            BuiltIns = GetComponents<ResidentActivity>();
            var routine = new System.Random(style);
            // Keep the existing household's deterministic age (the third sample from its seed).
            routine.NextDouble();
            routine.NextDouble();
            double ageRoll = routine.NextDouble();
            age = ageRoll < .22 ? ResidentAge.Child : ageRoll < .57 ? ResidentAge.Youth : ResidentAge.Adult;
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = .24f;
            tracks = island.SandTracks?.CreateWalkerTracks(gameObject.scene.GetPhysicsScene(), agent.radius);
            agent.height = WalkAvatar.StandingHeight;
            agent.SetAreaCost(3, 4f);
            agent.SetAreaCost(BoardwalkViewCurrent.DeckMarginArea, 4f);
            agent.SetAreaCost(BoardwalkViewCurrent.AlternateMarginArea, 4f);
            agent.angularSpeed = 300;
            agent.updateRotation = false;
            agent.stoppingDistance = .13f;
            agent.avoidancePriority = Random.Range(25, 75);
            visual = new GameObject("Resident pose").transform;
            visual.SetParent(transform, false);
            avatar = island.CreateAvatar(visual, style, Age);
            // Adult rigs have roughly one metre of hip-to-ankle length. Shorter legs take shorter, quicker steps.
            float strideFactor = Mathf.Sqrt(avatar.LegLength);
            float personalPace = Mathf.Lerp(.86f, 1.14f, (float)routine.NextDouble());
            walkSpeed = 1.48f * strideFactor * personalPace;
            runSpeed = 3.8f * strideFactor * personalPace;
            agent.speed = walkSpeed;
            avatar.ConfigureResidentGait(walkSpeed, runSpeed);
            look = transform.forward;
            posePhase = style & 15;
            nextWaterSample = Time.time + posePhase * (.15f / 16f);
            StartCoroutine(Live());
        }

        Transform Bone(HumanBodyBones bone) => avatar.Rig.GetBoneTransform(bone);
        float waterDepth, waterSurface, nextWaterSample;
        RaycastHit groundHit;
        void SampleWater()
        {
            var p = transform.position;
            waterSurface = WalkWater.PoolSurface(p, out var pool) ? pool : island.WaterHeight(p);
            // Agents may be travelling on a synthetic submerged NavMesh or a deck. Probe the actual supporting surface.
            var origin = p;
            origin.y = Mathf.Max(p.y, waterSurface) + .35f;
            float bed = Physics.Raycast(origin, Vector3.down, out groundHit, origin.y - waterSurface + 3f,
                Physics.DefaultRaycastLayers & ~(1 << 4), QueryTriggerInteraction.Ignore)
                ? groundHit.point.y : Mathf.Min(p.y, waterSurface - 3f);
            waterDepth = WalkWater.DepthAt(gameObject.scene,p,waterSurface,bed);
            Swimming = WalkWater.CanSwim(waterDepth, Swimming);
        }

        void UpdateWading(float dt)
        {
            bool onFoot = !Swimming && !crossing && !indoors && !OccupiedFacility;
            float depth = Mathf.InverseLerp(.22f, WalkWater.SwimEntryDepth, waterDepth);
            float target = Mathf.SmoothStep(1f, .5f, depth);
            float rate = onFoot ? Mathf.MoveTowards(wadingRate, target, 1.8f * dt) : 1f;
            if (wadingRate == rate) return;
            wadingRate = rate;
            if (!running) agent.speed = walkSpeed * rate;
        }

        bool startedLife;
        IEnumerator ArriveOnIsland()
        {
            nextOuting = island.ChooseOuting(this);
            if (Home && nextOuting == Home)
            {
                foreach (var entrance in island.entrances)
                {
                    if (entrance.house != Home || !entrance.door ||
                        !IslandResidents.Sample(entrance.outside, .85f, out var outside) || !agent.Warp(outside)) continue;
                    doorway = entrance;
                    visual.position = entrance.inside;
                    crossing = true;
                    yield return StayInside(true);
                    crossing = false;
                    doorway = null;
                    break;
                }
            }
            available = true;
            yield return Rest(Random.Range(.5f, 3f));
        }

        IEnumerator Live()
        {
            if (!startedLife)
            {
                startedLife = true;
                yield return ArriveOnIsland();
            }
            available = true;
            while (true)
            {
                if (!isActiveAndEnabled || partner || Paused) { yield return null; continue; }
                available = false;
                yield return ChooseActivity();
                available = true;
                yield return null;
            }
        }

        IEnumerator ChooseActivity()
        {
            if (DiningChair.TryInvite(this,TrySelect))
            {
                yield return RunActivity();
                previous = Activity.Facility;
                yield break;
            }
            if (ChooseItem(ResidentItem.ReturnItem))
            {
                yield return RunActivity();
                previous = Activity.Play;
                yield break;
            }
            var outing = nextOuting;
            nextOuting = null;
            if (!outing || !outing.isActiveAndEnabled || outing.Interest(Age, island.Hour) <= 0)
                outing = island.ChooseOuting(this, Time.time >= nextHomeAttempt);
            if (Home && outing == Home)
            {
                nextHomeAttempt = Time.time + Random.Range(8f, 16f);
                if (ChooseDoor(Home))
                {
                    localStops = 0;
                    yield return Visit(true);
                    yield break;
                }
                outing = island.ChooseOuting(this, false);
            }
            if (outing is ResidentActivity selected && TrySelect(selected))
            {
                yield return RunActivity();
                previous = selected is WalkFacility ? Activity.Facility : Activity.Play;
                yield break;
            }
            if (outing == island && ChooseItem(ResidentItem.Nearby))
            {
                yield return RunActivity();
                previous = Activity.Play;
                yield break;
            }
            if (localStops > 0 && outing == island)
            {
                localStops--;
                if (Random.value < .45f && ChooseItem(ResidentItem.Facility, true)) yield return RunActivity();
                else if (RouteWithinArea()) yield return Stroll();
                yield break;
            }
            if (outing is WalkLandmark scenic)
            {
                visitCenter = scenic.VisitCenter();
                visitRadius = scenic.visitRadius;
            }
            else if (outing is WalkFacility venue)
            {
                visitCenter = venue.UsePosition;
                visitRadius = 8f;
            }
            if ((outing is WalkFacility facility && Route(facility.Approach(1), 1.4f)) ||
                ((outing is WalkLandmark || outing is WalkFacility) && RouteWithinArea()))
            {
                yield return Travel(() => outing && outing.isActiveAndEnabled);
                if (arrived && outing && outing.isActiveAndEnabled)
                {
                    localStops = Random.Range(2, 5);
                    if (outing is WalkFacility reached && reached && TrySelect(reached))
                    {
                        yield return RunActivity();
                    }
                }
                yield break;
            }
            if (island.Interest(Age, island.Hour) <= 0)
            {
                yield return Rest(Random.Range(2f, 4f));
                yield break;
            }
            float roll = Random.value;
            int offset = (int)(roll < .75f ? Activity.Facility : roll < .93f ? Activity.Explore : Activity.Visit);
            for (int i = 0; i < 3; i++)
            {
                var choice = (Activity)((offset + i) % 3);
                if (choice != Activity.Explore && choice == previous && i < 2) continue;
                if (choice == Activity.Visit && ChooseDoor()) { yield return Visit(); }
                else if (choice == Activity.Facility && ChooseItem(ResidentItem.Facility)) { yield return RunActivity(); }
                else if (choice == Activity.Explore && ChooseWalk()) { yield return Stroll(); }
                else continue;
                previous = choice;
                yield break;
            }
            // Retry briefly only when there was no reachable activity.
            available = true;
            yield return Rest(Random.Range(.3f, .6f));
        }

        IEnumerator Stroll()
        {
            available = true;
            float walkTime = Random.Range(3f, 6f);
            while (agent.isOnNavMesh && agent.hasPath && walkTime > 0)
            {
                if (partner) yield break;
                walkTime -= Delta;
                yield return null;
            }
            if (partner) yield break;
            if (agent.isOnNavMesh) agent.ResetPath();
            lookingAround = true;
            try
            {
                var direction = Quaternion.AngleAxis(Random.Range(-65f,65f),Vector3.up) * visual.forward;
                look = direction;
                watching = !InWater;
                for (float t = Random.Range(2f, 4f); t > 0 && !partner; t -= Delta)
                    yield return null;
            }
            finally { watching = lookingAround = false; }
        }

        bool RouteWithinArea()
        {
            for (int i = 0; i < 8; i++)
            {
                var offset = Random.insideUnitCircle * visitRadius;
                var probe = visitCenter + new Vector3(offset.x, 0, offset.y);
                if (!Physics.Raycast(probe + Vector3.up * 5f, Vector3.down, out var hit, 12f,
                    Physics.DefaultRaycastLayers & ~(1 << 4), QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < .65f || hit.point.y < island.sea - .08f) continue;
                if (Route(hit.point, .7f)) return true;
            }
            return false;
        }

        bool ChooseWalk()
        {
            for (int i = 0; i < 5; i++)
                if (island.WalkDestination(transform.position, out var land) && Route(land, .25f)) return true;
            for (int i = 0; i < 5; i++)
            {
                Vector2 d = Random.insideUnitCircle * 12;
                if (Route(transform.position + new Vector3(d.x, 0, d.y), 2f)) return true;
            }
            return false;
        }

        readonly List<(IslandResidents.Entrance entrance, float priority)> doorChoices = new();

        bool ChooseDoor(WalkLandmark house = null)
        {
            doorChoices.Clear();
            foreach (var entrance in island.entrances)
            {
                if (!entrance.door || !entrance.house || !entrance.house.isActiveAndEnabled ||
                    (house && entrance.house != house)) continue;
                float interest = entrance.house.Interest(Age, island.Hour);
                if (interest > 0) doorChoices.Add((entrance, DrawPriority(interest)));
            }
            doorChoices.Sort((a, b) => a.priority.CompareTo(b.priority));
            foreach (var choice in doorChoices)
            {
                if (!Route(choice.entrance.outside, .85f)) continue;
                doorway = choice.entrance;
                return true;
            }
            return false;
        }

        internal bool AtDoor(WalkDoor door) => doorway?.door == door && !indoors &&
            (transform.position - doorway.outside).sqrMagnitude < 3f;

        IEnumerator Visit(bool returningHome = false)
        {
            // Use a reachable stretch of boardwalk on the approach to the house.
            if (!returningHome)
            {
                WalkLandmark nearest = null;
                float best = float.PositiveInfinity;
                foreach (var path in WalkLandmark.Enabled)
                {
                    if (!path.Matches(island.WorldRoot, WalkLandmark.Boardwalk)) continue;
                    var mid = path.Point;
                    float cost = Vector3.Distance(transform.position, mid) + Vector3.Distance(mid, doorway.outside);
                    if (cost < best) { best = cost; nearest = path; }
                }
                if (nearest && Route(nearest.Point, .7f))
                {
                    yield return Travel();
                    if (!Route(doorway.outside, .85f)) { doorway = null; yield break; }
                }
            }
            yield return Travel();
            if (arrived && doorway.door && doorway.house && doorway.house.Interest(Age, island.Hour) > 0)
            {
                crossing = true;
                yield return NavigationFeature.Cross(doorway.inside);
                yield return StayInside(doorway.house == Home);
                crossing = false;
            }
            doorway = null;
        }

        IEnumerator StayInside(bool atHome)
        {
            indoors = true;
            avatar.Hide();
            agent.enabled = false; // Leave the entrance clear for the rest of the household.
            if (atHome)
            {
                nextOuting = null;
                while (doorway.door && Home && Home.isActiveAndEnabled)
                {
                    yield return Rest(Random.Range(5f, 12f));
                    nextOuting = island.ChooseOuting(this);
                    if (nextOuting && nextOuting != Home) break;
                }
            }
            else yield return Rest(Random.Range(8f, 18f));
            agent.enabled = true;
            indoors = false;
            yield return NavigationFeature.Cross(transform.position);
        }

        WalkFacility OccupiedFacility => Item is WalkFacility facility && facility && facility.UsedBy(this) ? facility : null;

        readonly List<(ResidentItem item, float priority)> itemChoices = new();

        bool ChooseItem(string tag, bool local = false)
        {
            itemChoices.Clear();
            float hour = island.Hour;
            // Nearby toys compete with carrying on with the day, even if there is only one toy.
            float continuePriority = tag == ResidentItem.Nearby ? DrawPriority(.35f) : float.PositiveInfinity;
            foreach (var item in ResidentItem.Items)
            {
                if (!item || !item.HasTag(tag) || !item.transform.IsChildOf(island.WorldRoot)) continue;
                if (local && (item.transform.position - visitCenter).sqrMagnitude > visitRadius * visitRadius) continue;
                if (item is WalkFacility facility && !facility.AvailableTo(this)) continue;
                float interest = tag == ResidentItem.ReturnItem ? 1f : item.Interest(Age, hour);
                if (interest <= 0) continue;
                float priority = DrawPriority(interest);
                if (priority < continuePriority) itemChoices.Add((item, priority));
            }
            itemChoices.Sort((a, b) => a.priority.CompareTo(b.priority));
            foreach (var choice in itemChoices)
            {
                if (TrySelect(choice.item)) return true;
            }
            return false;
        }

        static float DrawPriority(float weight) => -Mathf.Log(Mathf.Max(Random.value, .000001f)) / weight;

        bool TrySelect(ResidentActivity activity)
        {
            if (!activity.TryPlan(this)) return false;
            activeActivity = activity;
            return true;
        }

        IEnumerator RunActivity()
        {
            var activity = activeActivity;
            try { if (activity) yield return activity.Use(this); }
            finally
            {
                if (activeActivity == activity) EndActivity();
            }
        }

        void EndActivity()
        {
            var activity = activeActivity;
            activeActivity = null;
            if (activity) activity.Cancel(this);
        }

        void OnEnable()
        {
            if (avatar == null) return; // Initialize starts the first decision loop.
            agent.enabled = true;
            StartCoroutine(Live());
        }

        void OnDisable()
        {
            foliage.Release();
            if (partnerActivity) partnerActivity.Cancel(this);
            EndActivity();
            if (partner) EndPair(partnerActivity ? partnerActivity : partner.partnerActivity, 0);
            StopRoute();
            StopAllCoroutines();
            SetRunning(false);
            indoors = crossing = watching = lookingAround = available = false;
            doorway = null;
            nextOuting = null;
            localStops = 0;
        }
        int posePhase;
        float poseElapsed;
        float PlayerDistanceSquared => island.player ?
            (transform.position - island.player.transform.position).sqrMagnitude : 0f;

        void Update()
        {
            if (agent && agent.isOnNavMesh)
            {
                waveRemaining = partner ? Mathf.Max(0f, waveRemaining - Delta) : 0f;
                bool stopped = Paused || lookingAround || waveRemaining > 0;
                if (agent.isStopped != stopped) agent.isStopped = stopped;
                if (Time.time >= nextWaterSample) { SampleWater(); nextWaterSample = Time.time + (PlayerDistanceSquared > 6400f ? .36f : .15f); }
                UpdateWading(Delta);
            }
        }

        readonly ShoreContact foliage = new();
        void LateUpdate()
        {
            if (indoors || crossing || OccupiedFacility || !agent || !agent.isOnNavMesh) foliage.Release();
            else foliage.Present(transform, transform.position + (Swimming ? Vector3.up*.4f : Vector3.zero),
                !Swimming, Swimming, transform.forward);
            if (avatar == null || !agent || !agent.isOnNavMesh) return;
            // Keep NavMesh and activities live. Only sample distant skeletons
            // intermittently, carrying elapsed clip time across skipped frames.
            float distanceSq = PlayerDistanceSquared;
            poseElapsed += Time.deltaTime;
            int stride = distanceSq > 14400f ? 8 : distanceSq > 4900f ? 4 : distanceSq > 1600f ? 2 : 1;
            if (!indoors && poseElapsed < .35f && (Time.frameCount + posePhase) % stride != 0) return;
            float poseStep = poseElapsed;
            poseElapsed = 0;
            Vector3 velocity = agent.velocity;
            velocity.y = 0;
            var interaction = partnerActivity ? partnerActivity : activeActivity;
            var pose = interaction ? interaction.PoseFor(this, velocity.sqrMagnitude < .04f) : default;
            bool actionFacing = pose.faceTarget || avatar.KeepsActionFacing;
            if (waveRemaining > 0 && partner) look = partner.transform.position - transform.position;
            else if (velocity.sqrMagnitude > .02f && !crossing && !actionFacing) look = velocity;
            var heading = Vector3.ProjectOnPlane(look, Vector3.up);
            if (heading.sqrMagnitude > .001f)
                visual.rotation = Quaternion.RotateTowards(visual.rotation, Quaternion.LookRotation(heading), (actionFacing ? 900 : 360) * (Paused ? 0 : poseStep));
            var riding = OccupiedFacility;
            bool usingItem = riding;
            tracks?.Tick(transform.position, distanceSq < 6400f && !Paused && !indoors && !crossing && !usingItem && !Swimming,
                usingItem || indoors ? 0f : waterDepth, Paused ? 0 : poseStep);
            if (!crossing && !usingItem)
            {
                var p = transform.position;
                if (Swimming) p.y = waterSurface - WalkWater.SurfaceFloatDepth;
                else if (groundHit.normal.y > .65f)
                {
                    // Follow the slope between ground samples. Ignore distant hits after a warp or over a drop.
                    var delta = p - groundHit.point;
                    float gap = Vector3.Dot(groundHit.normal, delta) / groundHit.normal.y;
                    if (delta.x * delta.x + delta.z * delta.z < 1f && Mathf.Abs(gap) < .45f)
                        p.y -= gap + avatar.StandingSoleHeight;
                }
                visual.position = p;
            }
            var motion = usingItem ? riding.Motion : Swimming ? WalkMotion.Swim :
                pose.motion ?? (watching ? WalkMotion.Watch : WalkMotion.Idle);

            // Facility poses begin at the seat or slide entrance, after the approach.
            if (!usingItem && interaction is WalkFacility) interaction = null;
            avatar.Update(usingItem ? riding.RotationFor(this) : visual.rotation, !indoors, crossing ? agent.speed : velocity.magnitude,
                false, 0, walkSpeed * WalkRate, runSpeed, motion, usingItem ? riding.HipFor(this) : null, pose.rightHandRadius, walkCycleRate: WalkRate, itemPose: interaction ? interaction : null, animationDelta: poseStep);
            if (waveRemaining > 0 && partner) avatar.Wave(visual.rotation, 1f - waveRemaining / WaveDuration);
        }
        void OnDestroy() => avatar?.Dispose();
        internal WalkLandmark Home { get; private set; }
        public ResidentAge Age => age;
        internal IslandResidents island;
        internal NavMeshAgent agent;
        internal WalkAvatar avatar;
        internal Transform visual;
        public IItemHands Hands => avatar;

        // The item owns reservation, physics and release. Stop moving it as soon as ownership changes.
        public IEnumerator PickUpItem(Transform item, Vector3 from, ItemGrip grip, System.Func<bool> stillHeld) =>
            ItemHandlingFeature.TransferItem(item, from, grip, false, stillHeld);

        public IEnumerator PlaceItem(Transform item, Vector3 destination, ItemGrip grip, System.Func<bool> stillHeld) =>
            ItemHandlingFeature.TransferItem(item, destination, grip, true, stillHeld);
        float nextSocial;
        internal bool ReadyToSocialize => Time.time >= nextSocial;
        internal void RestFromSocializing(float seconds) => nextSocial = Mathf.Max(nextSocial, Time.time + seconds);
        public void FacePoint(Vector3 point) => look = point - transform.position;
        internal bool Swimming { get; private set; }
        internal ResidentItem Item => activeActivity as ResidentItem;
        internal Vector3 MarkerPosition => Bone(HumanBodyBones.Head).position + Vector3.up * .48f;

        internal void SetRunning(bool value)
        {
            if (running == value) return;
            running = value;
            agent.speed = running ? runSpeed : walkSpeed * wadingRate;
        }

        internal IslandResident partner { get; set; }

        internal bool CanStartActivity => isActiveAndEnabled && !activeActivity && !partner && !indoors;
        internal bool CanJoin => available && CanStartActivity;

        internal bool Doing(ResidentActivity activity) => activeActivity == activity;

        internal bool TryPairWith(IslandResident other, ResidentActivity activity,
            System.Func<bool> approach = null, ResidentActivity replacing = null, bool wave = false)
        {
            if (!activity || !isActiveAndEnabled || partner || !other || other == this ||
                !other.isActiveAndEnabled || other.partner || other.indoors ||
                !(other.CanJoin || (replacing && other.Doing(replacing)))) return false;
            if (approach != null && !approach()) return false;
            if (approach == null) other.StopRoute();
            partner = other;
            other.partner = this;
            other.partnerActivity = activity;
            if (wave) other.WaveToPartner();
            return true;
        }

        internal void EndPair(ResidentActivity activity, float cooldown)
        {
            if (!partner || partner.partner != this ||
                (partnerActivity != activity && partner.partnerActivity != activity)) return;
            var other = partner;
            ActionsFeature.ClearPartner(cooldown);
            other.ActionsFeature.ClearPartner(cooldown);
        }
        const float WaveDuration = 1.15f;
        internal float waveRemaining;
        internal bool WavingTo(IslandResident other) => partner == other && waveRemaining > 0;

        internal void WaveToPartner()
        {
            look = partner.transform.position - transform.position;
            waveRemaining = WaveDuration;
            agent.isStopped = true;
        }

        internal bool watching;

        internal Vector3 look;

        internal bool arrived;
        public bool Arrived => arrived;

        internal bool Paused => island.player && (island.player.Paused || island.player.MenuOpen);
        internal float Delta => Paused ? 0 : Mathf.Min(Time.deltaTime, .1f);

        internal bool InWater => waterDepth > .18f;

        public IEnumerator Rest(float seconds)
        {
            while (seconds > 0) { seconds -= Delta; yield return null; }
        }

        public bool CanNavigate => agent && agent.isOnNavMesh;
        public bool HasRoute => CanNavigate && agent.hasPath;
        public bool CanWalkDirectlyTo(Vector3 point) => CanNavigate && !agent.Raycast(point, out _);

        internal void RunForRoute(float distance)
        {
            float length = 0;
            var previous = transform.position;
            foreach (var corner in agent.path.corners)
            {
                length += Vector3.Distance(previous, corner);
                previous = corner;
            }
            SetRunning(length >= distance);
        }

        public bool Route(Vector3 target, float radius = 1.2f) => NavigationFeature.TrySetRoute(target, radius);

        public IEnumerator Travel() => NavigationFeature.FollowRoute(null);

        internal IEnumerator Travel(System.Func<bool> stillOwnsRoute) => NavigationFeature.FollowRoute(stillOwnsRoute);

        internal bool RouteBeside(IslandResident other)
        {
            var offset = Vector3.ProjectOnPlane(transform.position - other.transform.position, Vector3.up).normalized;
            if (offset.sqrMagnitude < .01f) offset = other.visual.forward;
            return Route(other.transform.position + offset * 1.7f, .65f);
        }

        internal bool CanSeeNeighbor(IslandResident other)
        {
            var eye = Vector3.up * 1.4f;
            return !Physics.Linecast(transform.position + eye, other.transform.position + eye,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal IEnumerator FollowInteractionPath(System.Func<bool> stillValid, params Vector3[] points) => NavigationFeature.FollowWaypoints(stillValid, points);

        internal bool Sees(Component item)
        {
            return !Physics.Linecast(transform.position + Vector3.up * 1.35f, item.transform.position,
                out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(item.transform);
        }
        internal uint routeVersion;

        internal void StopRoute()
        {
            routeVersion++;
            if (agent && agent.isOnNavMesh) agent.ResetPath();
        }
    }
}
