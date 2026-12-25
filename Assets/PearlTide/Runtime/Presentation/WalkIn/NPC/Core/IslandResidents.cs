using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace PearlTide.Presentation
{
    // All navigation, facility claims and residents belong to one walk session.
    [DisallowMultipleComponent]
    public sealed class IslandResidents : ResidentAttraction
    {
        internal sealed class Entrance
        {
            internal WalkLandmark house;
            internal WalkDoor door;
            internal WalkRoom room;
            internal Vector3 outside, inside;
        }

        internal readonly List<IslandResident> guests = new();
        internal readonly List<Entrance> entrances = new();
        internal IslandWalkPlayer player;
        [SerializeField, Tooltip("Character and animation source for a standalone walk-in scene. No player is spawned.")]
        IslandWalkPlayer avatarSource;
        Transform worldRoot, groundRoot;
        Vector3 landCenter;
        bool started, running;
        IIslandSeaSurface water;
        internal ISandTrackSource SandTracks => water as ISandTrackSource;
        internal Transform WorldRoot => worldRoot;
        internal WalkAvatar CreateAvatar(Transform parent, int style, ResidentAge age) => avatarSource.CreateAvatar(parent, style, age);
        internal float sea;
        IIslandDayNightController clock;
        internal Light Sun => clock?.Sun;
        internal float Hour => clock?.Hour ?? 12f;
        readonly List<Vector3> landPoints = new();
        // The island itself offers unstructured outdoor activities alongside its scene objects.
        protected override bool UsesAttractionAreas => false;
        public override float AttractionForAge(ResidentAge age) => 8f * base.AttractionForAge(age);

        internal ResidentAttraction ChooseOuting(IslandResident resident, bool includeHome = true)
        {
            float hour = Hour;
            var from = resident.transform.position;
            var age = resident.Age;
            float total = 0;
            ResidentAttraction choice = null;
            void Consider(ResidentAttraction site, Vector3 point, float multiplier = 1f)
            {
                float weight = multiplier * site.Interest(age, hour) / (1f + Vector3.Distance(from, point) / 95f);
                if (weight <= 0) return;
                total += weight;
                if (Random.value * total <= weight) choice = site;
            }
            Consider(this, from);
            foreach (var activity in resident.BuiltIns)
                if (activity && activity.isActiveAndEnabled && activity.DiscoverableBy(resident))
                    Consider(activity, from);
            var home = resident.Home;
            if (includeHome && home && home.isActiveAndEnabled)
                Consider(home, home.Point);
            foreach (var deck in resident.HomeDecks)
                if (home && home.isActiveAndEnabled && deck && deck.isActiveAndEnabled)
                    Consider(deck, deck.SurfaceCenter);
            foreach (var item in ResidentItem.Items)
            {
                if (!item || !item.transform.IsChildOf(worldRoot)) continue;
                if (item is WalkFacility facility)
                {
                    if (!facility.CanHostResident || !facility.AvailableTo(resident)) continue;
                    float multiplier = 1f;
                    foreach (var deck in resident.HomeDecks)
                        if (home && home.isActiveAndEnabled && deck && deck.isActiveAndEnabled && deck.Serves(home, facility))
                        {
                            multiplier = ResidentHomeDeck.FacilityMultiplier;
                            break;
                        }
                    Consider(facility, facility.UsePosition, multiplier);
                }
                else if (item.HasTag(ResidentItem.Nearby) && item.DiscoverableBy(resident))
                    Consider(item, item.transform.position);
            }
            foreach (var mark in WalkLandmark.Enabled)
                if (mark.Matches(worldRoot, WalkLandmark.Destination)) Consider(mark, mark.Point);
            return choice;
        }
        NavMeshData data;
        NavMeshDataInstance instance;
        static readonly List<IslandResidents> sessions = new();
        internal static IslandResidents For(Transform item)
        {
            foreach (var session in sessions)
                if (item.IsChildOf(session.worldRoot)) return session;
            return null;
        }

        protected override void Start()
        {
            base.Start();
            started = true;
            if (!worldRoot)
            {
                worldRoot = groundRoot = transform;
                landCenter = transform.position;
            }
            Begin();
        }
        void OnEnable() { if (started) Begin(); }

        internal void Initialize(IslandWalkPlayer walker, Transform root, Transform environment, Vector3 landCenter,
            IIslandDayNightController islandClock)
        {
            clock = islandClock;
            player = walker;
            avatarSource = walker;
            worldRoot = root;
            groundRoot = environment;
            this.landCenter = landCenter;
            Begin();
        }

        void Begin()
        {
            if (running) return;
            if (!avatarSource)
            {
                Debug.LogError("IslandResidents needs the WalkInPlayer prefab as its avatar source.", this);
                return;
            }
            ResidentAttractionMap.ForIsland(worldRoot).Initialize();
            running = true;
            clock ??= groundRoot.GetComponentInChildren<IIslandDayNightController>();
            sessions.Add(this);
            water = groundRoot.GetComponentInChildren<IIslandSeaSurface>();
            sea = water?.MeanSeaLevel ?? (player ? player.waterLevel : 0f);
            StartCoroutine(Build(worldRoot, groundRoot, landCenter));
        }

        internal float WaterHeight(Vector3 point) => water != null ? water.MeanSeaLevel + water.WaveOffset(point) :
            WalkWater.SeaHeight(point, Time.time, sea);

        IEnumerator Build(Transform root, Transform environment, Vector3 landCenter)
        {
            var landmarks = root.GetComponentsInChildren<WalkLandmark>();
            var houses = landmarks.Where(m => m.isActiveAndEnabled && m.HasTag(WalkLandmark.Residence)).ToArray();
            if (houses.Length == 0) yield break;
            var bounds = new Bounds(player ? player.transform.position : houses[0].Point, Vector3.zero);
            foreach (var house in houses)
            {
                bounds.Encapsulate(house.transform.position);
                var rooms = house.GetComponentsInChildren<WalkRoom>();
                foreach (var door in house.GetComponentsInChildren<WalkDoor>())
                {
                    foreach (var room in rooms)
                    {
                        if (!room.enabled || !room.TryEntrance(door, out var outside, out var inside)) continue;
                        entrances.Add(new Entrance { house = house, door = door, room = room, outside = outside, inside = inside });
                        break;
                    }
                }
            }
            var paths = landmarks.Where(m => m.isActiveAndEnabled && m.HasTag(WalkLandmark.Boardwalk)).ToArray();
            var destinations = landmarks.Where(m => m.isActiveAndEnabled && m.HasTag(WalkLandmark.Destination)).ToArray();
            foreach (var destination in destinations)
            {
                bounds.Encapsulate(destination.Point);
                if (destination.scenicTrail != null)
                    foreach (var p in destination.scenicTrail) bounds.Encapsulate(destination.transform.TransformPoint(p));
            }
            foreach (var path in paths)
                if (path.TryGetComponent<Collider>(out var c)) bounds.Encapsulate(c.bounds);
            foreach (var item in ResidentItem.Items)
                if (item.transform.IsChildOf(root)) bounds.Encapsulate(item.transform.position);
            bounds.Expand(new Vector3(100, 28, 100));
            var landBounds = new Bounds(landCenter, Vector3.zero);
            var vertices = new List<Vector3>();
            foreach (var ground in environment.GetComponentsInChildren<ResidentGround>())
                if (ground.DryBounds(sea, vertices) is Bounds dry) landBounds.Encapsulate(dry);
            landBounds.Expand(new Vector3(3, 4, 3));
            bounds.Encapsulate(landBounds);
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(root, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders,
                0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || !bounds.Intersects(c.bounds)));
            int physicsSources=sources.Count;
            for (int i = 0; i < physicsSources; i++)
            {
                var source = sources[i];
                if(source.component && source.component.TryGetComponent<BoardwalkViewCurrent>(out var deck) &&
                    deck.TryGetComponent<WalkLandmark>(out var mark) && mark.HasTag(WalkLandmark.Boardwalk))
                {
                    source.area=BoardwalkViewCurrent.DeckMarginArea;
                    sources[i]=source;
                    deck.AddCenterLane(sources);
                }
                if (source.component && source.component.TryGetComponent<ResidentGround>(out _))
                {
                    source.area = ResidentGround.Area;
                    sources[i] = source;
                }
                if (source.sourceObject is Mesh mesh && !mesh.isReadable)
                {
                    var box = mesh.bounds;
                    source.shape = NavMeshBuildSourceShape.Box;
                    source.transform *= Matrix4x4.Translate(box.center);
                    source.size = box.size;
                    source.sourceObject = null;
                    sources[i] = source;
                }
            }
            // A submerged surface lets residents swim out from sloping beaches beyond the seabed mesh.
            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.Translate(new Vector3(bounds.center.x, sea - 1.45f, bounds.center.z)),
                size = new Vector3(bounds.size.x, .1f, bounds.size.z), area = 3 });
            // Keep autonomous routes outside enclosed rooms. Entry is a short, explicit door interaction.
            foreach (var house in houses)
                foreach (var room in house.GetComponentsInChildren<WalkRoom>())
                    if (room.enabled)
                        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, area = 1,
                            transform = room.transform.localToWorldMatrix * Matrix4x4.Translate(new Vector3(room.interior.center.x, room.interior.min.y + 1, room.interior.center.z)),
                            size = new Vector3(room.interior.size.x, 2.5f, room.interior.size.z) });
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = .24f;
            settings.agentHeight = WalkAvatar.StandingHeight;
            settings.agentClimb = .45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .12f;
            data = new NavMeshData(settings.agentTypeID);
            yield return NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources, bounds);
            instance = NavMesh.AddNavMeshData(data);
            CollectLandPoints(landBounds);
            lodging=houses;
            CheckIn();
        }

        WalkLandmark[] lodging;
        int currentGroup;
        internal void Welcome(int group)
        {
            if(currentGroup==group)return;
            currentGroup=group;
            if(lodging==null||!running)return;
            CheckOut();
            CheckIn();
        }
        void CheckIn()
        {
            var houses=lodging;
            foreach (var house in houses)
            {
                var key = string.IsNullOrEmpty(house.householdId) ? house.name : house.householdId;
                if(!house || !house.isActiveAndEnabled)continue;
                int hash = unchecked(17+currentGroup*37);
                foreach (char ch in key) hash = unchecked(hash * 31 + ch);
                int count = 1 + (hash & 1);
                for (int i = 0; i < count; i++)
                {
                    if (!TrySpawn(house, out var position)) continue;
                    var go = new GameObject("Resident " + key + " / " + (i + 1));
                    go.transform.SetParent(transform);
                    go.transform.position = position;
                    var guest = go.AddComponent<IslandResident>();
                    guest.Initialize(this, house, (int)(((uint)hash + (uint)i) & 0x7fffffff));
                    guests.Add(guest);

                }
            }
        }

        void CollectLandPoints(Bounds bounds)
        {
            // Jitter one sample per cell so dense triangles do not attract more residents.
            float spacing = Mathf.Max(2f, Mathf.Max(bounds.size.x, bounds.size.z) / 80f);
            for (float x = bounds.min.x; x < bounds.max.x; x += spacing)
                for (float z = bounds.min.z; z < bounds.max.z; z += spacing)
                {
                    var start = new Vector3(x + Random.value * spacing, bounds.max.y + 1, z + Random.value * spacing);
                    if (!Physics.Raycast(start, Vector3.down, out var hit, start.y - sea + .05f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        !hit.collider.TryGetComponent<ResidentGround>(out _) || hit.point.y < sea + .06f) continue;
                    if (NavMesh.SamplePosition(hit.point, out var nav, .6f, ResidentGround.Mask) && nav.position.y >= sea)
                        landPoints.Add(nav.position);
                }
        }

        bool TrySpawn(WalkLandmark house, out Vector3 position)
        {
            if (landPoints.Count > 0)
            {
                // Pick among random sites and give new arrivals breathing room, even within one household.
                float best = -1;
                position = default;
                for (int i = 0; i < 10; i++)
                {
                    var point = landPoints[Random.Range(0, landPoints.Count)];
                    float clearance = player ? (point - player.transform.position).sqrMagnitude : float.PositiveInfinity;
                    foreach (var guest in guests)
                        clearance = Mathf.Min(clearance, (point - guest.transform.position).sqrMagnitude);
                    if (clearance > best) { best = clearance; position = point; }
                    if (best >= 36f) break;
                }
                return true;
            }
            // On a layout with no exposed land, look for an outdoor deck around the house.
            var door = entrances.Find(e => e.room.transform.IsChildOf(house.transform));
            var origin = door != null ? door.outside : house.transform.position;
            for (int i = 0; i < 48; i++)
            {
                var d = Random.insideUnitCircle * (i < 24 ? 6 : 14);
                if (Sample(origin + new Vector3(d.x, 0, d.y), 2, out position) &&
                    position.y > sea - .2f && Mathf.Abs(position.y - origin.y) < 1.5f) return true;
            }
            position = default;
            return false;
        }

        internal bool WalkDestination(Vector3 from, out Vector3 destination)
        {
            destination = default;
            if (landPoints.Count == 0) return false;
            // Mix short strolls with trips across the island.
            int samples = Random.value < .8f ? 8 : 1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < samples; i++)
            {
                var point = landPoints[Random.Range(0, landPoints.Count)];
                float distance = (point - from).sqrMagnitude;
                if (distance < 4 || distance >= best) continue;
                destination = point;
                best = distance;
            }
            return best < float.PositiveInfinity;
        }

        internal static bool Sample(Vector3 point, float radius, out Vector3 result)
        {
            bool found = NavMesh.SamplePosition(point, out var hit, radius, NavMesh.AllAreas);
            result = hit.position;
            return found;
        }

        internal bool GuestAtDoor(WalkDoor door, out float side)
        {
            side = 0;
            foreach (var guest in guests)
                if (guest && guest.AtDoor(door))
                {
                    side = door.transform.InverseTransformPoint(guest.transform.position).z;
                    return true;
                }
            return false;
        }

        void CheckOut()
        {
            foreach (var guest in guests)
                if (guest) { guest.gameObject.SetActive(false); Destroy(guest.gameObject); }
            guests.Clear();
        }
        void OnDisable()
        {
            sessions.Remove(this);
            running=false;
            StopAllCoroutines();
            lodging=null;
            CheckOut();
            entrances.Clear();
            landPoints.Clear();
            if (data) NavMeshBuilder.Cancel(data);
            if (instance.valid) instance.Remove();
            if (data) Destroy(data);
            data = null;
        }
    }
}
