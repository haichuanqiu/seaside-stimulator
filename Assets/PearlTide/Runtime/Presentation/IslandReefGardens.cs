using Object=UnityEngine.Object;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(500)]
    public sealed class IslandReefGardens : MonoBehaviour
    {
        [SerializeField] Transform water;
        [SerializeField] Collider[] seabed;
        [SerializeField] Material coral;
        [SerializeField] int seed = 1, patches = 16;
        [SerializeField] float patchRadius = 5f, separation = 12f, maximumDepth = 9f;
        [SerializeField] Vector2 shelfCenter, shelfSize = new Vector2(200,150);

        GameObject garden;

        void OnEnable()
        {
            if (!Application.isPlaying) Build();
        }
        void Start() => Build();

        public void RefreshReefPreview()
        {
            if(!garden)Build();
            else RebuildMeadow();
        }

        // Shared across streamed tiles, authored reef patches and painted shelf stamps.
        // Warp the broad substrate boundaries, then cut narrower sand channels through them.
        (float reef,float grass,float pink) Habitat(Vector3 point, float slope)
        {
            var local = transform.InverseTransformPoint(point);
            float span = Mathf.Clamp(shelfSize.magnitude*.32f,72,190);
            var p = (new Vector2(local.x,local.z)-shelfCenter)/span;
            p += new Vector2(reefSeed%197, (reefSeed/197)%211);
            float Noise(Vector2 v,float k) => Mathf.PerlinNoise(v.x+k,v.y-k*.71f);
            p += new Vector2(Noise(p*2,7)-.5f,Noise(p*2,29)-.5f)*.46f;
            float depth = SeaLevel-point.y;
            float hard = Noise(p,13)*.76f + Noise(p*2.4f,41)*.24f
                + Mathf.Clamp(slope*1.8f,0,.14f) + Mathf.InverseLerp(20,60,depth)*.025f;
            float cover = Noise(p*1.45f,83)*.69f + Noise(p*4.8f,17)*.31f;
            float Fade(float a,float b,float v) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
            float occupied = Fade(.38f,.62f,cover);
            return (occupied*Fade(.46f,.64f,hard),
                occupied*(1-Fade(.35f,.54f,hard))*(1-Fade(42,68,depth)),
                Fade(.42f,.62f,Noise(p*1.65f,55)));
        }

        void Build()
        {
            if (!PrepareReef()) return;
            if (Application.isPlaying) BuildSwimColliders();
            RebuildMeadow();
            BeginDiveStream();
        }

        void BuildSwimColliders()
        {
            // Use only the nearest LOD. A second, simplified shell would block gaps in the reef.
            var distant = new HashSet<Renderer>();
            foreach (var group in GetComponentsInChildren<LODGroup>())
            {
                var levels = group.GetLODs();
                for (int i = 1; i < levels.Length; ++i)
                    foreach (var renderer in levels[i].renderers) distant.Add(renderer);
                if (levels.Length > 0)
                    foreach (var renderer in levels[0].renderers) distant.Remove(renderer);
            }
            const int swimmerLayer = 2; // Ignore Raycast, also used by the baked anemone floor.
            foreach (var part in GetComponentsInChildren<MeshRenderer>())
            {
                if (distant.Contains(part) || !part.sharedMaterial ||
                    (part.sharedMaterial != formationMaterial && part.sharedMaterial != coral) ||
                    !part.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                // Keep the proxies on the generated garden, away from the source
                // transforms that are cloned to populate other patches.
                var proxy = new GameObject("Reef swim surface")
                    { layer = swimmerLayer, hideFlags = HideFlags.DontSave };
                proxy.transform.SetParent(garden.transform, false);
                var bounds = filter.sharedMesh.bounds;
                proxy.transform.SetPositionAndRotation(part.transform.TransformPoint(bounds.center), part.transform.rotation);
                var extent = Vector3.Scale(bounds.extents, part.transform.lossyScale);
                float x = Mathf.Abs(extent.x), z = Mathf.Abs(extent.z);
                float wide = Mathf.Max(x,z);
                float height = Mathf.Abs(extent.y);
                float scale = Mathf.Max(.001f, Mathf.Abs(proxy.transform.lossyScale.x));
                void Sphere(Vector3 offset,float radius)
                {
                    var surface = proxy.AddComponent<SphereCollider>();
                    surface.excludeLayers = ~(1 << swimmerLayer);
                    surface.center = offset / scale;
                    surface.radius = Mathf.Max(.04f,radius) / scale;
                }

                if (wide > 1.4f * height && wide > .35f)
                {
                    // A low crown of overlapping spheres follows a plate coral.
                    float radius = Mathf.Clamp(height,wide*.36f,wide*.52f);
                    Sphere(Vector3.zero,radius);
                    for (int i=0;i<6;i++)
                    {
                        float angle = i * Mathf.PI / 3;
                        Sphere(new Vector3(Mathf.Max(0,x-radius)*Mathf.Cos(angle),0,
                            Mathf.Max(0,z-radius)*Mathf.Sin(angle)),radius);
                    }
                }
                else if (height > 1.4f * wide)
                {
                    float radius = Mathf.Max(wide,height*.4f);
                    Sphere(Vector3.zero,radius);
                    Sphere(Vector3.up*(height-radius),radius);
                    Sphere(Vector3.down*(height-radius),radius);
                }
                else Sphere(Vector3.zero,Mathf.Max(height,wide)*.94f);
            }
        }

        bool PrepareReef()
        {
            if (garden || !water || seabed == null) return false;
            CacheSeabed();
            if (beds.Length == 0) return false;
            float Depth(RaycastHit hit) => water.position.y-hit.point.y;
            var random = new System.Random(seed);
            float Random(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            if (reefSeed==0) reefSeed=seed;
            coralFootprints.Clear();
            foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
                if (part.gameObject.activeInHierarchy && part.sharedMaterial && (part.sharedMaterial == formationMaterial || part.sharedMaterial == coral))
                    coralFootprints.Add(part.bounds);
            gardenClouds.Clear();
            sites.Clear();
            // Keep the inner shelf, then search farther out for ledges and deeper channels.
            float middle = Mathf.Lerp(meadowDepth,maximumDepth,.38f);
            float outer = Mathf.Lerp(meadowDepth,maximumDepth,.68f);
            void Populate(int count, float near, float far, float extent)
            {
                int first = sites.Count;
                int goal = first+count;
                for (int i=0; i<count*350 && sites.Count<goal; i++)
                {
                    var offset = shelfCenter + new Vector2(Random(-.5f,.5f)*shelfSize.x,
                        Random(-.5f,.5f)*shelfSize.y)*extent;
                    var world = transform.TransformPoint(new Vector3(offset.x,0,offset.y));
                    var xy = new Vector2(world.x,world.z);
                    if (!Floor(xy,out var hit) || Depth(hit)<near || Depth(hit)>far) continue;
                    var habitat = Habitat(hit.point,1-hit.normal.y);
                    // If a narrow shelf lacks one habitat, let the other fill its remaining sites.
                    float bank = i >= count*220 ? Mathf.Max(habitat.reef,habitat.grass)
                        : (sites.Count-first)%3==0 ? habitat.reef : habitat.grass;
                    if (bank < .13f || Random(0,1)>bank) continue;
                    float gap = separation*Mathf.Lerp(1.5f,.58f,bank);
                    if (sites.Any(other => (other-xy).sqrMagnitude < gap*gap)) continue;
                    sites.Add(xy);
                }
            }
            Populate(patches,meadowDepth,middle,1f);
            Populate(patches/2,middle,outer,1.28f);
            Populate(patches/2,outer,maximumDepth,1.55f);
            float shelfBreak = Mathf.Max(27,maximumDepth+9);
            Populate(patches,maximumDepth,shelfBreak,1.85f);
            Populate(patches,shelfBreak,MeadowLimit-2,2.65f);
            garden = new GameObject("Seabed reef gardens") { hideFlags=HideFlags.DontSave };
            garden.transform.SetParent(transform,false);
            // Keep wildlife sites independent of coral, which belongs to the player.
            foreach(var site in sites)
                if(Floor(site,out var hit) && Depth(hit)>3.3f)
                    gardenClouds.Add(hit.point+Vector3.up*.5f);
            return true;
        }

        [System.Serializable]
        public struct AnemoneFloor
        {
            public string islandId;
            public MeshCollider surface;
        }

        [SerializeField] AnemoneFloor[] anemoneFloors = System.Array.Empty<AnemoneFloor>();

        readonly List<Bounds> coralFootprints = new();
        readonly List<Vector2> sites=new();
        (Collider collider,Bounds bounds)[] beds=System.Array.Empty<(Collider,Bounds)>();
        void CacheSeabed()
        {
            Physics.SyncTransforms();
            beds=seabed.Where(c=>c && c.enabled && c.gameObject.activeInHierarchy)
                .Select(c=>(collider:c,bounds:c.bounds)).Where(b=>b.bounds.size.x>0 && b.bounds.size.z>0).ToArray();
        }

        internal float DepthBelowSea(Vector3 point)
        {
            if (beds.Length == 0 && seabed != null) CacheSeabed();
            return Floor(new Vector2(point.x, point.z), out var hit) ? SeaLevel - hit.point.y : float.NaN;
        }

        private bool Floor(Vector2 point,out RaycastHit found)
        {
            found=default;
            float highest=float.NegativeInfinity;
            foreach(var bed in beds)
            {
                if(point.x<bed.bounds.min.x || point.x>bed.bounds.max.x ||
                    point.y<bed.bounds.min.z || point.y>bed.bounds.max.z)continue;
                var ray=new Ray(new Vector3(point.x,bed.bounds.max.y+1,point.y),Vector3.down);
                if(!bed.collider.Raycast(ray,out var hit,bed.bounds.size.y+2) || hit.point.y<=highest)continue;
                highest=hit.point.y;
                found=hit;
            }
            return found.collider && found.normal.y>=.55f;
        }

        void OnDisable()
        {
            EndDiveStream();
            ReleaseMeadow();
            if(garden){garden.SetActive(false);Release(garden);}
            garden=null;
        }

        static void Release(Object item)
        {
            if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);
        }
        [SerializeField] Material formationMaterial;
        [SerializeField] Mesh[] reefRocks, reefFronds;
        [SerializeField] GameObject[] fishSchools;

        const float ReefTileSize = 36f;
        const int DiveRange = 4;
        int reefSeed;
        readonly Dictionary<Vector2Int, DiveTile> diveTiles = new();
        readonly List<Vector2Int> expiredTiles = new();
        readonly Dictionary<Mesh, List<Matrix4x4>> visibleReefs = new();
        readonly Plane[] divePlanes = new Plane[6];
        Camera diveCamera;
        float nextSchoolCheck;

        // Conservative horizontal footprints also protect bent tips on a sloping floor.
        readonly Footprint paintedReef = new(), tallExclusion = new();
        sealed class Footprint
        {
            readonly HashSet<Vector2Int> cells = new();
            public void Clear() => cells.Clear();
            public void Mark(Bounds area) => Visit(area,true);
            public bool Hits(Bounds area) => Visit(area,false);
            bool Visit(Bounds area, bool write)
            {
                var min = area.min;
                var max = area.max;
                for (int z = Mathf.FloorToInt(min.z); z <= max.z; z++)
                    for (int x = Mathf.FloorToInt(min.x); x <= max.x; x++)
                    {
                        var cell = new Vector2Int(x,z);
                        if (write) cells.Add(cell);
                        else if (cells.Contains(cell)) return true;
                    }
                return false;
            }
        }

        // Resolve both ways when adjacent tiles arrive, regardless of camera approach.
        static void PruneFronds(DiveTile plants, DiveTile solids)
        {
            if (!plants.bounds.Intersects(solids.bounds)) return;
            for (int i = plants.formations.Count-1; i >= 0; i--)
            {
                var leaf = plants.formations[i];
                if (!leaf.frond) continue;
                foreach (var other in solids.formations)
                {
                    if (other.frond || !leaf.bounds.Intersects(other.bounds)) continue;
                    plants.formations.RemoveAt(i);
                    break;
                }
            }
        }

        MaterialPropertyBlock planktonBlock;
        Mesh plankton;
        readonly List<Vector3> gardenClouds = new();

        void PreparePlankton()
        {
            planktonBlock = new MaterialPropertyBlock();
            planktonBlock.SetFloat("_Plankton",1);
            var cloud = new MeadowGeometry();
            var rng = new System.Random(3187);
            float Rand() => (float)rng.NextDouble();
            for (int i=0;i<24;i++)
                cloud.Billboard(new Vector3((Rand()-.5f)*4,Rand()*1.8f,(Rand()-.5f)*4));
            plankton = new Mesh { name="Suspended reef plankton", hideFlags=HideFlags.DontSave };
            plankton.SetVertices(cloud.Vertices);
            plankton.SetTriangles(cloud.Indices,0);
            plankton.SetUVs(0,cloud.Uv);
            plankton.bounds = new Bounds(Vector3.up,Vector3.one*8);
        }

        sealed class DiveTile
        {
            public readonly List<(Mesh mesh, Matrix4x4 pose, Bounds bounds, bool frond)> formations = new();
            public readonly List<Vector3> clouds = new();
            public Bounds bounds;
            public Vector3 schoolCenter;
            public float schoolRadius;
            public int variant;
            public GameObject school;
        }

        public void SetIslandSeed(string islandId)
        {
            reefSeed = seed;
            foreach (char c in islandId ?? string.Empty)
                reefSeed = unchecked(reefSeed*31+c);

            // Several islands share a prefab, but each seed produces a different meadow.
            foreach (var floor in anemoneFloors)
                if (floor.surface) floor.surface.enabled = floor.islandId == islandId;
        }

        // Small resident schools stay just above planted reefs, even on otherwise empty tiles.
        readonly List<DiveTile> gardenSchools = new();

        void BeginDiveStream()
        {
            if (!formationMaterial || reefRocks == null || reefRocks.Length == 0) return;
            if (reefSeed == 0) reefSeed = seed;
            PreparePlankton();
            if (fishSchools?.Length>0)
                foreach (var top in gardenClouds)
                {
                    var school = new DiveTile { variant=unchecked(reefSeed+gardenSchools.Count*7919) };
                    PlanSchool(school,new Vector2(top.x,top.z),2.8f,.08f);
                    if (school.schoolRadius<=0) continue;
                    school.schoolCenter.y=Mathf.Max(top.y+1.05f,school.schoolCenter.y);
                    if (school.schoolCenter.y<SeaLevel-1.35f) gardenSchools.Add(school);
                }
            RenderPipelineManager.beginCameraRendering += RenderDiveReef;
        }

        void EndDiveStream()
        {
            RenderPipelineManager.beginCameraRendering -= RenderDiveReef;
            gardenSchools.Clear();
            if (plankton) Release(plankton);
            plankton = null;
            ClearDiveTiles();
        }

        void ClearDiveTiles()
        {
            foreach (var tile in diveTiles.Values)
                if (tile.school) { tile.school.SetActive(false); Release(tile.school); }
            diveTiles.Clear();
            visibleReefs.Clear();
            diveCamera = null;
            nextSchoolCheck = 0;
        }

        DiveTile GrowDiveTile(Vector2Int key)
        {
            var tile = new DiveTile();
            tile.variant = unchecked(reefSeed ^ key.x*73856093 ^ key.y*19349663);
            var random = new System.Random(tile.variant);
            float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            Vector2 origin = (Vector2)key*ReefTileSize;
            const int ridges = 8; // Candidate budget only. Sand channels may have no formations.
            float bestDepth = 0;
            Vector2 schoolSpot = default;

            // A hard core follows the contour. Fans occupy its shoulders and weeds the sandy lee.
            for (int ridge=0; ridge<ridges; ridge++)
            {
                var center = origin + new Vector2(Range(0,36),Range(0,36));
                if (!Floor(center,out var hit)) continue;
                float depth = SeaLevel-hit.point.y;
                if (depth < Mathf.Max(2.6f,meadowDepth)) continue;
                var habitat = Habitat(hit.point,1-hit.normal.y);
                float bank = habitat.reef;
                if (bank < .08f || Range(0,1)>bank*bank*.94f) continue;
                float angle = Mathf.Atan2(hit.normal.z,hit.normal.x)+Mathf.PI*.5f+Range(-.55f,.55f);
                Vector2 along = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 across = new Vector2(-along.y,along.x);
                float size = Mathf.Min(depth*.24f, Range(.66f,1.9f)*Mathf.Lerp(.7f,1.6f,bank));
                float run = Range(3.2f,7.6f)*size;
                float lean = Range(-.32f,.32f);
                // Taller spurs interrupt the low rubble on the outer slope.
                if (depth > 9 && bestDepth == 0 && bank > .58f)
                {
                    float spur = Range(2.3f,4.6f);
                    Place(reefRocks,center,spur,true);
                    Place(reefRocks,center-along*spur*.85f,spur*.68f,true);
                }
                int heads = random.Next(2,6);
                for (int j=0; j<heads; j++)
                {
                    float t = (j+Range(.15f,.85f))/heads*2-1;
                    Vector2 spine = center+along*(t*run)+across*(lean*t*t*run);
                    float scale = size*(1-.48f*Mathf.Abs(t));
                    if(random.Next(3)==0)Place(reefRocks,spine,scale);
                    Place(reefRocks,spine+across*Range(-2f,-.8f)*scale,scale*Range(.45f,1.2f));
                }
                int clumps = bank < .58f ? random.Next(1,4) : 0;
                for (int j=0; j<clumps; j++)
                {
                    var patch = center + along*Range(-run,run) - across*size*Range(2.3f,4.7f);
                    int leaves = random.Next(3,10);
                    float height = Range(.36f,1.15f);
                    for (int k=0; k<leaves; k++)
                        Place(reefFronds,patch+along*Range(-2.4f,2.4f)+across*Range(-1,1),height*Range(.5f,1.4f));
                }
                if (depth > bestDepth)
                {
                    bestDepth = depth;
                    schoolSpot = center + across*(size*2.7f);
                }
            }
            // Grazers also patrol meadow and sand tiles, including those with no hard reef.
            if (fishSchools?.Length>0)
            {
                if (tile.formations.Count>0)
                    PlanSchool(tile,schoolSpot,Range(2.2f,4.6f),Range(.08f,.42f));
                for (int attempt=0;attempt<4 && tile.schoolRadius<=0;attempt++)
                {
                    var spot = origin + new Vector2(Range(5,31),Range(5,31));
                    if (Floor(spot,out var floor) && SeaLevel-floor.point.y>3.6f)
                        PlanSchool(tile,spot,Range(2.1f,4.1f),Range(.06f,.27f));
                }
            }
            return tile;

            void Place(Mesh[] palette, Vector2 point, float scale, bool spur = false)
            {
                if (palette == null || palette.Length == 0 || !Floor(point,out var support)) return;
                if (Habitat(support.point,1-support.normal.y).reef < .055f) return;
                Mesh mesh = palette[random.Next(spur ? palette.Length/2 : 0,palette.Length)];
                if (!mesh || SeaLevel-support.point.y < Mathf.Max(2.1f,mesh.bounds.max.y*scale+.9f)) return;
                Vector3 up = Vector3.Slerp(Vector3.up,support.normal,palette==reefFronds ? .18f : .83f);
                var rotation = Quaternion.FromToRotation(Vector3.up,up)*Quaternion.Euler(0,Range(0,360),0);
                var stretch = new Vector3(Range(.84f,1.19f),Range(.78f,1.25f),Range(.82f,1.23f))*scale;
                if (spur) stretch.y *= 1.45f;
                var matrix = Matrix4x4.TRS(support.point-up*(.035f*scale),rotation,stretch);
                var bounds = mesh.bounds;
                var world = new Bounds(matrix.MultiplyPoint3x4(bounds.center),Vector3.zero);
                Vector3 Extent(int axis) => (Vector3)matrix.GetColumn(axis)*bounds.extents[axis];
                Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
                world.extents = Abs(Extent(0))+Abs(Extent(1))+Abs(Extent(2));
                if (world.max.y > SeaLevel-.55f) return;
                bool frond = palette == reefFronds;
                if (frond) world.Expand(.6f);
                if (paintedReef.Hits(world)) return;
                if (tile.formations.Count==0) tile.bounds = world;
                else tile.bounds.Encapsulate(world);
                tile.formations.Add((mesh,matrix,world,frond));
                if (!frond && world.max.y < SeaLevel-2.7f &&
                    !tile.clouds.Exists(v=>(v-world.center).sqrMagnitude<36))
                    tile.clouds.Add(world.center+Vector3.up*(world.extents.y+.42f));
            }
        }

        void PlanSchool(DiveTile tile, Vector2 spot, float radius, float elevation)
        {
            // Sample the swept area of the school, including the uphill side of drop-offs.
            float top = float.NegativeInfinity;
            for (int x=-2;x<=2;x++)
                for (int z=-2;z<=2;z++)
                {
                    var p = spot + new Vector2(x,z)*(radius*.6f);
                    if (!Floor(p,out var floor)) return;
                    top = Mathf.Max(top,floor.point.y);
                }
            top = ReefClearance(tile,spot,radius,top);
            float room = SeaLevel-top;
            if (room<3.6f) return;
            float height = Mathf.Lerp(1.7f,Mathf.Min(10,room-1.7f),elevation);
            // Keep both midwater routes and bottom-feeding schools on steep drop-offs.
            if (room > 15 && (tile.variant & 7) == 0)
                height = Mathf.Lerp(room*.32f,room-2.5f,elevation);
            tile.schoolCenter = new Vector3(spot.x,top+height,spot.y);
            tile.schoolRadius = radius;
        }

        static float ReefClearance(DiveTile tile, Vector2 spot, float radius, float top)
        {
            foreach (var formation in tile.formations)
            {
                var bounds = formation.bounds;
                var probe = new Vector3(spot.x,bounds.center.y,spot.y);
                if (bounds.SqrDistance(probe) <= radius*radius)
                    top = Mathf.Max(top,bounds.max.y);
            }
            return top;
        }

        void SetSchool(DiveTile tile, bool near)
        {
            if (tile.school || !near)
            {
                if (tile.school && tile.school.activeSelf!=near) tile.school.SetActive(near);
                return;
            }
            var random = new System.Random(tile.variant);
            var source = fishSchools[random.Next(fishSchools.Length)];
            if (!source) return;
            var group = new GameObject("Reef school");
            group.SetActive(false);
            group.transform.SetParent(garden.transform,false);
            group.transform.SetPositionAndRotation(tile.schoolCenter,Quaternion.Euler(0,random.Next(360),0));
            var body = Instantiate(source,group.transform,false);
            body.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            var fish = body.GetComponent<ReefFishParticles>();
            fish.seed = tile.variant;
            fish.radius = tile.schoolRadius;
            fish.verticalRange = .65f;
            fish.count = random.Next(10,33);
            fish.length = Mathf.Lerp(.28f,.58f,(float)random.NextDouble());
            var main = body.GetComponent<ParticleSystem>().main;
            main.maxParticles = fish.count;
            body.SetActive(true);
            tile.school = group;
            group.SetActive(true);
        }

        void RenderDiveReef(ScriptableRenderContext context, Camera camera)
        {
            if (!garden || !camera || (camera.cameraType!=CameraType.Game && camera.cameraType!=CameraType.SceneView) ||
                (camera.scene.IsValid() && camera.scene!=gameObject.scene)) return;
            if (Application.isPlaying && camera.cameraType==CameraType.SceneView) return;
            if (Application.isPlaying)
            {
                if (!diveCamera || !diveCamera.isActiveAndEnabled) diveCamera=Camera.main;
                if (diveCamera && camera!=diveCamera) return;
            }
            var eye = camera.transform.position;
            var focus = eye;
            float altitude = Mathf.Max(0,eye.y-SeaLevel);
            if (altitude>0 && camera.transform.forward.y<-.1f)
                focus += camera.transform.forward*Mathf.Min(altitude*2, -altitude/camera.transform.forward.y);
            var center = Vector2Int.FloorToInt(new Vector2(focus.x,focus.z)/ReefTileSize);
            int range = Mathf.Clamp(Mathf.CeilToInt(altitude*1.1f/ReefTileSize),DiveRange,11);
            RefreshDiveTiles(center,eye,range);
            GeometryUtility.CalculateFrustumPlanes(camera,divePlanes);
            void DrawCloud(Vector3 anchor)
            {
                if (!greenGlow || !plankton || (anchor-eye).sqrMagnitude>44*44) return;
                var settings = new RenderParams(greenGlow) { camera=camera, matProps=planktonBlock,
                    layer=gameObject.layer, shadowCastingMode=ShadowCastingMode.Off };
                Graphics.RenderMesh(settings,plankton,0,Matrix4x4.TRS(anchor,Quaternion.Euler(0,anchor.x*71,0),Vector3.one));
            }
            foreach (var spot in gardenClouds) DrawCloud(spot);
            foreach (var list in visibleReefs.Values) list.Clear();
            foreach (var tile in diveTiles.Values)
            {
                if (tile.clouds.Count>0 && tile.bounds.SqrDistance(eye)<50*50)
                    foreach (var spot in tile.clouds) DrawCloud(spot);
                if (tile.formations.Count==0 || !GeometryUtility.TestPlanesAABB(divePlanes,tile.bounds)) continue;
                float distance = tile.bounds.SqrDistance(eye);

                foreach (var formation in tile.formations)
                {
                    if (distance>85*85 && formation.bounds.size.sqrMagnitude<10f) continue;
                    if (distance>220*220 && formation.bounds.size.sqrMagnitude<15f) continue;
                    if (!visibleReefs.TryGetValue(formation.mesh,out var list))
                        visibleReefs.Add(formation.mesh,list=new List<Matrix4x4>());
                    list.Add(formation.pose);
                }
            }
            var parameters = new RenderParams(formationMaterial)
            {
                camera=camera, layer=gameObject.layer, shadowCastingMode=ShadowCastingMode.Off
            };
            foreach (var pair in visibleReefs)
                for (int start=0;start<pair.Value.Count;start+=500)
                    Graphics.RenderMeshInstanced(parameters,pair.Key,0,pair.Value,Mathf.Min(500,pair.Value.Count-start),start);
        }

        void RefreshDiveTiles(Vector2Int center, Vector3 eye, int range)
        {
            expiredTiles.Clear();
            foreach (var pair in diveTiles)
                if (Mathf.Abs(pair.Key.x-center.x)>range+1 || Mathf.Abs(pair.Key.y-center.y)>range+1)
                    expiredTiles.Add(pair.Key);
            foreach (var key in expiredTiles)
            {
                var school = diveTiles[key].school;
                if (school) { school.SetActive(false); Release(school); }
                diveTiles.Remove(key);
            }
            int budget = 5;
            for (int ring=0;ring<=range && budget>0;ring++)
                for (int x=-ring;x<=ring && budget>0;x++)
                    for (int z=-ring;z<=ring && budget>0;z++)
                    {
                        if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring) continue;
                        var key=center+new Vector2Int(x,z);
                        if (diveTiles.ContainsKey(key)) continue;
                        var next = GrowDiveTile(key);
                        PruneFronds(next,next);
                        foreach (var neighbor in diveTiles.Values)
                        {
                            PruneFronds(next,neighbor);
                            PruneFronds(neighbor,next);
                        }
                        diveTiles.Add(key,next);
                        budget--;
                    }
            if (Time.unscaledTime<nextSchoolCheck) return;
            nextSchoolCheck=Time.unscaledTime+.25f;
            foreach (var reef in gardenSchools) UpdateSchool(reef,42);
            foreach (var tile in diveTiles.Values) UpdateSchool(tile,72);

            void UpdateSchool(DiveTile tile,float rangeLimit)
            {
                if (tile.schoolRadius<=0) return;
                bool near = (eye-tile.schoolCenter).sqrMagnitude < rangeLimit*rangeLimit;
                if (near)
                {
                    var spot = new Vector2(tile.schoolCenter.x,tile.schoolCenter.z);
                    foreach (var neighbor in diveTiles.Values)
                    {
                        if (neighbor==tile || neighbor.formations.Count==0) continue;
                        var probe = new Vector3(spot.x,neighbor.bounds.center.y,spot.y);
                        if (neighbor.bounds.SqrDistance(probe)>tile.schoolRadius*tile.schoolRadius) continue;
                        if (ReefClearance(neighbor,spot,tile.schoolRadius,float.NegativeInfinity)
                            < tile.schoolCenter.y-1.2f) continue;
                        near = false;
                        break;
                    }
                }
                SetSchool(tile,near);
            }
        }
        public enum MeadowBrush { Green, Pink, Anemone, Erase }

        [Serializable]
        struct MeadowStamp
        {
            public Vector2 center, radii;
            public float angle, strength, feather;
            public MeadowBrush brush;
        }

        [SerializeField] float meadowDepth = 2.25f;
        [SerializeField] Material shortGrass, shortPink;
        [SerializeField] Material meadowGround, greenGlow, pinkGlow, anemoneMaterial;
        [SerializeField] bool useShelfPreset = true;
        [SerializeField] List<MeadowStamp> paint = new();
        readonly List<Mesh> meadowMeshes = new();
        readonly List<Material> meadowMaterials = new();
        Texture2D greenDensity, pinkDensity;
        static readonly int DensityId = Shader.PropertyToID("_DensityMap");
        static readonly int PinkDensityId = Shader.PropertyToID("_PinkDensityMap");

        static Texture2D DensityTexture(string label, int width, int height, byte[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.R8, false, true)
            {
                name = label, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            return texture;
        }

        Texture2D coralMask;
        Vector4 coralMapping;

        // Include overhanging fans and allow for lateral motion of nearby stems.
        Texture2D CoralOverlay(Vector2 min, float spacing, int width, int height, out Vector4 mapping)
        {
            var origin = min - Vector2.one * (.5f * spacing);
            var size = new Vector2(width,height) * spacing;
            mapping = new Vector4(origin.x,origin.y,1f/size.x,1f/size.y);
            int w = Mathf.Clamp(Mathf.CeilToInt(size.x/.15f),2,4096);
            int h = Mathf.Clamp(Mathf.CeilToInt(size.y/.15f),2,4096);
            var mask = new Texture2D(w,h,TextureFormat.R8,false,true)
            {
                name="Coral meadow exclusion", wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Bilinear, hideFlags=HideFlags.DontSave
            };
            var pixels = mask.GetRawTextureData<byte>();
            for (int i=0;i<pixels.Length;i++) pixels[i]=0;
            var overlay = new MeadowExclusion(mask,origin,new Vector2(size.x/w,size.y/h),1.65f);
            foreach (var bounds in coralFootprints)
            {
                var center = new Vector2(bounds.center.x,bounds.center.z);
                float radius = .74f * Mathf.Sqrt(bounds.extents.x * bounds.extents.z) + .18f;
                overlay.StampCircle(pixels,center,radius);
            }
            return mask;
        }

        const byte SubstrateThreshold = 64;
        GameObject meadow;

        public int StrokeSamples => paint.Count;
        public bool UsesShelfPreset => useShelfPreset;
        public float SeaLevel => water ? water.position.y : transform.position.y;

        public bool TryPaintHit(Ray ray,out RaycastHit hit)
        {
            hit=default;
            float distance=float.PositiveInfinity;
            foreach(var c in seabed ?? Array.Empty<Collider>())
                if(c && c.enabled && c.gameObject.activeInHierarchy && c.Raycast(ray,out var sample,2000) &&
                    sample.distance<distance){distance=sample.distance;hit=sample;}
            return hit.collider && hit.point.y<=SeaLevel-meadowDepth+.25f && hit.point.y>=SeaLevel-MeadowLimit;
        }

        public void PaintMeadow(Vector3 world,float radius,float strength,float feather,MeadowBrush brush)
        {
            var p=transform.InverseTransformPoint(world);
            paint.Add(new MeadowStamp{center=new Vector2(p.x,p.z),radii=Vector2.one*radius,
                strength=strength,feather=feather,brush=brush});
        }

        public void BakeShelfPreset()
        {
            if(!useShelfPreset)return;
            paint.InsertRange(0,ShelfStamps());
            useShelfPreset=false;
            RebuildMeadow();
        }

        public void ResetMeadow(bool withPreset)
        {
            paint.Clear();
            useShelfPreset=withPreset;
            RebuildMeadow();
        }

        float MeadowLimit => Mathf.Max(54,maximumDepth+18);
        IEnumerable<MeadowStamp> ShelfStamps()
        {
            for(int i=0;i<sites.Count;i++)
            {
                var p=transform.InverseTransformPoint(new Vector3(sites[i].x,SeaLevel,sites[i].y));
                var center=new Vector2(p.x,p.z);
                var random=new System.Random(seed+i*3911);
                float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
                if (!Floor(sites[i], out var anchor)) continue;
                var habitat = Habitat(anchor.point,1-anchor.normal.y);
                bool pocket = habitat.grass < .15f;
                if (pocket && (habitat.reef<.32f || i%2==0)) continue;
                var slope = transform.InverseTransformDirection(anchor.normal);
                float direction = Mathf.Atan2(slope.z, slope.x)*Mathf.Rad2Deg + 90 + R(-28,28);
                float radius = patchRadius*Mathf.Lerp(.75f,2.75f,habitat.grass)*R(.7f,1.26f);
                float bend = R(-40,40);
                float width = R(.29f,1.05f);
                var brush = habitat.pink>.52f ? MeadowBrush.Anemone : MeadowBrush.Green;
                if (brush == MeadowBrush.Anemone)
                {
                    width = Mathf.Max(width,.65f);
                    radius = Mathf.Max(radius,patchRadius);
                }
                if (pocket)
                {
                    yield return new MeadowStamp { center=center, angle=direction, brush=brush,
                        radii=new Vector2(R(3,6),R(2,4)), strength=.87f, feather=.56f };
                    continue;
                }
                int segments = random.Next(1,brush == MeadowBrush.Green ? 6 : 5);
                for (int j=0; j<segments; j++)
                {
                    float angle = direction*Mathf.Deg2Rad;
                    var tangent = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    float taper = 1f - .5f*j/segments;
                    yield return new MeadowStamp
                    {
                        center=center, angle=direction, brush=brush,
                        radii=new Vector2(radius*R(.8f,1.36f),radius*width*taper*R(.78f,1.22f)),
                        strength=R(.78f,1f)*Mathf.Lerp(.68f,1f,habitat.grass), feather=R(.38f,.72f)
                    };
                    if (j>0 && R(0,1)<.45f)
                    {
                        var side = new Vector2(-tangent.y,tangent.x);
                        yield return new MeadowStamp
                        {
                            center=center+side*radius*R(-1.1f,1.1f), angle=direction+R(-75,75),
                            radii=new Vector2(radius*R(.32f,.83f),radius*R(.23f,.46f)),
                            strength=R(.55f,.91f), feather=.65f, brush=brush
                        };
                    }
                    center += tangent*(radius*R(.66f,1.05f));
                    direction += bend + R(-16,16);
                }
            }
        }

        // The visual meadow and the offline collision bake must resolve the same
        // painted strokes, habitat seed, water depth and coral footprints.
        bool SampleMeadow(out (Vector2 min, float step, int width, int height, byte[] green,
            byte[] pink, Vector3[] floor, bool[] wet, MeadowStamp[] stamps) grid)
        {
            grid = default;
            if(!water || seabed==null || !meadowGround)return false;
            CacheSeabed();
            if(beds.Length==0)return false;
            var stamps=(useShelfPreset?ShelfStamps():Enumerable.Empty<MeadowStamp>()).Concat(paint)
                .Select(ToWorld).ToArray();
            if(stamps.All(s=>s.brush==MeadowBrush.Erase))return false;
            var positive=stamps.Where(s=>s.brush!=MeadowBrush.Erase).ToArray();
            Vector2 min=positive[0].center-positive[0].radii*2, max=positive[0].center+positive[0].radii*2;
            foreach(var stamp in positive)
            {
                min=Vector2.Min(min,stamp.center-Vector2.one*(Mathf.Max(stamp.radii.x,stamp.radii.y)+1));
                max=Vector2.Max(max,stamp.center+Vector2.one*(Mathf.Max(stamp.radii.x,stamp.radii.y)+1));
            }
            float step=Mathf.Max(.5f,(max-min).x/520f,(max-min).y/520f);
            min=new Vector2(Mathf.Floor(min.x/step),Mathf.Floor(min.y/step))*step;
            int width=Mathf.CeilToInt((max.x-min.x)/step)+2, height=Mathf.CeilToInt((max.y-min.y)/step)+2;
            // Pink and Anemone stamps paint the same bed. Only green and pink are authored.
            var field=new Vector2[width*height];
            foreach(var stamp in stamps)Rasterize(stamp,min,step,width,height,field);
            var green = new byte[field.Length];
            var pink = new byte[field.Length];
            var positions=new Vector3[field.Length];
            var wet=new bool[field.Length];
            var needed=new bool[field.Length];
            for(int z=1;z<height-1;z++)
                for(int x=1;x<width-1;x++)
                    if(Mathf.Max(field[z*width+x].x,field[z*width+x].y)>.003f)
                        for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                            needed[(z+dz)*width+x+dx]=true;
            bool any=false;
            for(int z=0;z<height;z++)
                for(int x=0;x<width;x++)
                {
                    int index=z*width+x;
                    if(!needed[index] || !Floor(min+new Vector2(x,z)*step,out var hit))continue;
                    float depth=SeaLevel-hit.point.y;
                    if(depth<.46f || depth>MeadowLimit)continue;
                    wet[index]=true;
                    positions[index]=hit.point;
                    var cover=field[index]*Mathf.SmoothStep(0,1,Mathf.InverseLerp(meadowDepth-.5f,meadowDepth+.15f,depth));
                    // Resolve competing strokes before the coral brush. A cleared
                    // patch must not reveal the other species underneath it.
                    bool isPink = cover.y >= cover.x;
                    float strength = Mathf.Max(cover.x, cover.y);
                    if (strength <= .01f) continue;
                    var layer = isPink ? pink : green;
                    layer[index] = (byte)Mathf.RoundToInt(255 * strength);
                    float reach = step + (isPink ? 1.45f : .3f);
                    var footprint = new Bounds(hit.point, Vector3.one * (2 * reach));
                    paintedReef.Mark(footprint);
                    if (isPink && strength > .1f) tallExclusion.Mark(footprint);
                    any = true;
                }
            if (!any) return false;

            grid = (min,step,width,height,green,pink,positions,wet,stamps);
            return true;
        }

#if UNITY_EDITOR
        // Called on a fresh, disabled copy in an isolated editor scene.
        public (int width, int height, byte[] density, Vector3[] floor, bool[] wet) SampleAnemoneFloor(string islandId)
        {
            if (Application.isPlaying || enabled || !anemoneMaterial || !shortPink || !meadowGround)
                throw new InvalidOperationException("海葵碰撞烘焙需要独立的海床画布和海葵材质。");
            SetIslandSeed(islandId);
            if (!PrepareReef()) throw new InvalidOperationException("找不到可采样的海床。");
            if (!SampleMeadow(out var g)) return default;
            var mask = CoralOverlay(g.min,g.step,g.width,g.height,out var mapping);
            try
            {
                for (int i=0;i<g.pink.Length;i++)
                {
                    if (g.pink[i]==0) continue;
                    var p=g.floor[i];
                    float exclusion=mask.GetPixelBilinear((p.x-mapping.x)*mapping.z,(p.z-mapping.y)*mapping.w).r;
                    g.pink[i]=(byte)Mathf.Min(g.pink[i],Mathf.RoundToInt(255*(1-.52f*exclusion)));
                }
                return (g.width,g.height,g.pink,g.floor,g.wet);
            }
            finally { DestroyImmediate(mask); }
        }
#endif

        public void RebuildMeadow()
        {
            ClearDiveTiles();
            paintedReef.Clear();
            tallExclusion.Clear();
            foreach (var bounds in coralFootprints)
            {
                paintedReef.Mark(bounds);
                tallExclusion.Mark(bounds);
            }
            ReleaseMeadow();
            // Keep the reef, fish and physical seabed. The decorative layer needs structured buffers.
            if (PearlWebProfile.LowMemory || !SystemInfo.supportsComputeShaders) return;
            if (!SampleMeadow(out var grid)) return;
            var (min,step,width,height,green,pink,positions,wet,stamps) = grid;
            meadow = new GameObject("Painted seabed meadows") { hideFlags = HideFlags.DontSave };
            meadow.transform.SetParent(transform, false);
            coralMask = CoralOverlay(min,step,width,height,out coralMapping);
            coralMask.Apply(false,true);
            greenDensity = DensityTexture("Green algae", width, height, green);
            pinkDensity = DensityTexture("Pink algae and anemones", width, height, pink);
            var size=new Vector2(width,height)*step;
            var center=min+size*.5f-Vector2.one*step*.5f;
            var mapping=new Vector4(center.x,center.y,1f/size.x,1f/size.y);
            var ground=new MeadowGeometry();
            var used=new int[positions.Length];
            Array.Fill(used,-1);
            int GroundVertex(int index)
            {
                if(used[index]>=0)return used[index];
                used[index]=ground.Vertices.Count;
                ground.Vertices.Add(meadow.transform.InverseTransformPoint(positions[index]+Vector3.up*.045f));
                return used[index];
            }
            void Triangle(int a,int b,int c)
            {
                if (!wet[a] || !wet[b] || !wet[c]) return;
                if ((green[a] | green[b] | green[c] | pink[a] | pink[b] | pink[c]) == 0) return;
                ground.Indices.Add(GroundVertex(a));ground.Indices.Add(GroundVertex(b));ground.Indices.Add(GroundVertex(c));
            }
            for(int z=0;z<height-1;z++)
                for(int x=0;x<width-1;x++)
                {
                    int i=z*width+x;
                    Triangle(i,i+width,i+1);
                    Triangle(i+1,i+width,i+width+1);
                }
            AddMeadowMesh("Continuous algae substrate",ground,meadowGround,mapping);
            PrepareAlgae(width, height, step, green, pink, positions, wet, mapping);
            PlantMeadow(min,step,width,height,green,stamps,mapping);
        }

        MeadowStamp ToWorld(MeadowStamp stamp)
        {
            var world=transform.TransformPoint(new Vector3(stamp.center.x,0,stamp.center.y));
            stamp.center=new Vector2(world.x,world.z);
            var scale=transform.lossyScale;
            stamp.radii=Vector2.Scale(stamp.radii,new Vector2(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
            stamp.angle-=transform.eulerAngles.y;
            return stamp;
        }

        static void Rasterize(MeadowStamp stamp,Vector2 min,float step,int width,int height,Vector2[] field)
        {
            float angle=stamp.angle*Mathf.Deg2Rad, cos=Mathf.Cos(angle), sin=Mathf.Sin(angle);
            float reach=Mathf.Max(stamp.radii.x,stamp.radii.y)*1.12f;
            var center=(stamp.center-min)/step;
            int left=Mathf.Max(0,Mathf.FloorToInt(center.x-reach/step));
            int right=Mathf.Min(width-1,Mathf.CeilToInt(center.x+reach/step));
            int bottom=Mathf.Max(0,Mathf.FloorToInt(center.y-reach/step));
            int top=Mathf.Min(height-1,Mathf.CeilToInt(center.y+reach/step));
            for(int z=bottom;z<=top;z++)
                for(int x=left;x<=right;x++)
                {
                    var p=min+new Vector2(x,z)*step;
                    var d=p-stamp.center;
                    var ellipse=new Vector2((cos*d.x+sin*d.y)/stamp.radii.x,(-sin*d.x+cos*d.y)/stamp.radii.y);
                    float banks = Mathf.PerlinNoise(p.x*.67f,p.y*.67f)-.5f;
                    float fringes = Mathf.PerlinNoise(p.x*1.31f+11f,p.y*1.31f)-.5f;
                    float edge = ellipse.magnitude + (banks*.48f + fringes*.22f)*Mathf.Clamp01(ellipse.magnitude*1.5f);
                    float amount=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1-stamp.feather,1,edge)))*stamp.strength;
                    int index=z*width+x;
                    if(stamp.brush==MeadowBrush.Erase){field[index]*=1-amount;continue;}
                    if(stamp.brush==MeadowBrush.Green)field[index].x=Mathf.Max(field[index].x,amount);
                    else field[index].y=Mathf.Max(field[index].y,amount);
                }
        }

        // One entry per painted seabed cell. The vertex shader expands the entire population.
        readonly List<(Material material, MaterialPropertyBlock properties, Bounds bounds,
            int count, int candidates, bool anemone)> algaeBatches = new();
        GraphicsBuffer algaeCells, anemoneIndices;

        // Shared topology only. Each shader instance supplies its own root, shape and motion.
        static GraphicsBuffer BubbleTipIndices()
        {
            const int sides = 6, segments = 7 + 4; // Flexible shaft and rigid hemisphere
            var indices = new int[sides*segments*6];
            int cursor = 0;
            for (int ring=0; ring<segments; ring++)
                for (int side=0; side<sides; side++)
                {
                    int a = ring*sides+side;
                    int b = ring*sides+(side+1)%sides;
                    indices[cursor++] = a;
                    indices[cursor++] = a+sides;
                    indices[cursor++] = b+sides;
                    indices[cursor++] = a;
                    indices[cursor++] = b+sides;
                    indices[cursor++] = b;
                }
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Index,indices.Length,sizeof(int));
            buffer.SetData(indices);
            return buffer;
        }
        readonly Plane[] algaePlanes = new Plane[6];

        void PrepareAlgae(int width, int height, float step, byte[] greenMask, byte[] pinkMask, Vector3[] floor,
            bool[] wet, Vector4 mapping)
        {
            var cells = new List<Vector4>();
            void AddLayer(Material source, bool pink, byte[] pixels, Texture2D density)
            {
                if (!source) return;
                Material polyps = null;
                if (pink && anemoneMaterial)
                {
                    polyps = new Material(anemoneMaterial) {hideFlags = HideFlags.DontSave};
                    polyps.EnableKeyword("_PROCEDURAL_ANEMONE");
                    meadowMaterials.Add(polyps);
                }
                var material = new Material(source) {hideFlags = HideFlags.DontSave};
                material.EnableKeyword("_PROCEDURAL_ALGAE");
                if (shortGrass)
                {
                    material.SetTexture("_Mask",shortGrass.GetTexture("_Mask"));
                    material.SetFloat("_Cutoff",shortGrass.GetFloat("_Cutoff"));
                }
                meadowMaterials.Add(material);
                int candidates = Mathf.CeilToInt(step*step*305f);
                int tile = Mathf.Max(1, Mathf.RoundToInt(12f/step));
                for (int z=0; z<height-1; z+=tile)
                    for (int x=0; x<width-1; x+=tile)
                    {
                        int first = cells.Count/2;
                        Bounds bounds = default;
                        for (int row=z; row<Mathf.Min(z+tile,height-1); row++)
                            for (int col=x; col<Mathf.Min(x+tile,width-1); col++)
                            {
                                int a=row*width+col, b=a+1, c=a+width, d=c+1;
                                if (!wet[a] || !wet[b] || !wet[c] || !wet[d]) continue;
                                bool Covered(int i) => pixels[i] >= SubstrateThreshold;
                                if (!Covered(a) && !Covered(b) && !Covered(c) && !Covered(d)) continue;
                                if (cells.Count == first*2) bounds = new Bounds(floor[a],Vector3.zero);
                                bounds.Encapsulate(floor[a]);
                                bounds.Encapsulate(floor[b]);
                                bounds.Encapsulate(floor[c]);
                                bounds.Encapsulate(floor[d]);
                                cells.Add(new Vector4(floor[a].x, floor[a].z, step, 0));
                                cells.Add(new Vector4(floor[a].y, floor[b].y, floor[c].y, floor[d].y));
                            }
                        int count = cells.Count/2-first;
                        if (count == 0) continue;
                        bounds.Expand(pink ? 3f : 1f);
                        var properties = new MaterialPropertyBlock();
                        properties.SetTexture(DensityId, density);
                        properties.SetVector("_FieldMapping",mapping);
                        properties.SetTexture("_CoralMask",coralMask);
                        properties.SetVector("_CoralMaskMapping",coralMapping);
                        properties.SetInteger("_FirstCell",first);
                        properties.SetFloat("_LeafCount",candidates);
                        algaeBatches.Add((material,properties,bounds,count,candidates,false));
                        if (polyps)
                        {
                            anemoneIndices ??= BubbleTipIndices();
                            int stems = Mathf.CeilToInt(step*step*34f);
                            properties.SetFloat("_FullStemCount",stems);
                            algaeBatches.Add((polyps,properties,bounds,count,stems,true));
                        }
                    }
            }
            AddLayer(shortGrass, false, greenMask, greenDensity);
            AddLayer(shortPink, true, pinkMask, pinkDensity);
            if (cells.Count == 0) return;
            algaeCells = new GraphicsBuffer(GraphicsBuffer.Target.Structured,cells.Count,16);
            algaeCells.SetData(cells);
            foreach (var batch in algaeBatches) batch.properties.SetBuffer("_AlgaeCells",algaeCells);
            RenderPipelineManager.beginCameraRendering += DrawAlgae;
        }

        readonly AnemoneContact anemoneContact = new();

        void DrawAlgae(ScriptableRenderContext context, Camera camera)
        {
            if (!camera || camera.cameraType == CameraType.Reflection ||
                (camera.scene.IsValid() && camera.scene != gameObject.scene)) return;
            GeometryUtility.CalculateFrustumPlanes(camera,algaePlanes);
            foreach (var batch in algaeBatches)
            {
                if (!GeometryUtility.TestPlanesAABB(algaePlanes,batch.bounds)) continue;
                float distance = Mathf.Sqrt(batch.bounds.SqrDistance(camera.transform.position));
                if (distance >= 65f) continue;
                // Bounds distance is a lower bound for every root. Submit a stable prefix
                // until even the nearest possible root has finished shrinking.
                float detail = batch.anemone
                    ? Mathf.Clamp01((65f-distance)/45f)
                    : distance<=12 ? 1 : distance>=48 ? .06f : 144f/(distance*distance);
                int blades = Mathf.CeilToInt(batch.candidates*detail);
                var parameters = new RenderParams(batch.material)
                {
                    camera=camera, worldBounds=batch.bounds, matProps=batch.properties,
                    layer=gameObject.layer, shadowCastingMode=ShadowCastingMode.Off
                };
                if (blades == 0) continue;
                if (batch.anemone)
                {
                    batch.properties.SetInteger("_StemsPerCell",blades);
                    anemoneContact.Bind(batch.properties, batch.bounds, camera.transform.position);
                    Graphics.RenderPrimitivesIndexed(parameters,MeshTopology.Triangles,anemoneIndices,
                        anemoneIndices.count,0,batch.count*blades);
                }
                else Graphics.RenderPrimitives(parameters,MeshTopology.Triangles,blades*6,batch.count);
            }
        }

        void PlantMeadow(Vector2 min,float step,int width,int height,byte[] field,
            MeadowStamp[] stamps,Vector4 mapping)
        {
            var goldMotes=new MeadowGeometry();
            byte Cover(Vector2 p)
            {
                var cell=(p-min)/step;
                int x=Mathf.RoundToInt(cell.x),z=Mathf.RoundToInt(cell.y);
                return x>=0 && x<width && z>=0 && z<height?field[z*width+x]:default;
            }
            bool RootAt(Vector2 p,out Vector3 root)
            {
                root=default;
                if(!Floor(p,out var hit) || hit.point.y>SeaLevel-meadowDepth+.25f || hit.point.y<SeaLevel-MeadowLimit)return false;
                root=meadow.transform.InverseTransformPoint(hit.point+Vector3.up*.045f);
                return true;
            }
            var random=new System.Random(seed^0x392a);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            const float motesPerSquareMeter = 2.1f;
            int attempts = Mathf.CeilToInt(motesPerSquareMeter * step * step);
            for(int z=1;z<height-1;z++)
                for(int x=1;x<width-1;x++)
                {
                    var cover=field[z*width+x];
                    if(cover<95)continue;
                    for(int i=0;i<attempts;i++)
                    {
                        var p=min+new Vector2(x+R(-.45f,.45f),z+R(-.45f,.45f))*step;
                        float bank = Mathf.PerlinNoise(p.x*.29f,p.y*.29f)*.7f+
                            Mathf.PerlinNoise(p.x*.94f+51,p.y*.94f)*.3f;
                        float cluster = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.69f,bank));
                        if (R(0,1) > cluster * motesPerSquareMeter * step * step / attempts ||
                            !RootAt(p,out var root)) continue;
                        goldMotes.Billboard(root);
                    }
                }
            var bladeShader = Resources.Load<Shader>("PearlTide/LagoonRootedBlade");
            if (bladeShader)
            {
                // Editing the number of light points must not reshuffle the kelp.
                random=new System.Random(seed^0x392b);
                var bladeMaterial = new Material(bladeShader) {hideFlags = HideFlags.DontSave};
                meadowMaterials.Add(bladeMaterial);
                var planted = new List<Vector2>();
                foreach (var stamp in stamps)
                {
                    if (stamp.brush != MeadowBrush.Green || stamp.radii.y < 1.3f) continue;
                    float spacing = R(5f,12f);
                    // Look around the shoulder of the carpet for a deeper, connected planting spot.
                    Vector2 center = default;
                    float depth = meadowDepth;
                    for (int direction = 0; direction < 8; direction++)
                    {
                        float angle = direction * Mathf.PI / 4f + stamp.angle * Mathf.Deg2Rad;
                        var point = stamp.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * stamp.radii.y * .52f;
                        var cover = Cover(point);
                        if (cover < 100 ||
                            planted.Any(other => (other - point).sqrMagnitude < spacing*spacing) ||
                            !Floor(point, out var hit)) continue;
                        float candidateDepth = SeaLevel - hit.point.y;
                        if (candidateDepth <= depth || candidateDepth > MeadowLimit) continue;
                        depth = candidateDepth;
                        center = point;
                    }
                    if (depth <= meadowDepth) continue;
                    bool BladeRoot(Vector3 candidate, out Vector3 root)
                    {
                        var point = new Vector2(candidate.x, candidate.z);
                        root = default;
                        var cover = Cover(point);
                        if (cover < SubstrateThreshold + 12 || !RootAt(point, out var local)) return false;
                        var area = new Bounds(candidate,Vector3.one*5f);
                        if (tallExclusion.Hits(area)) return false;
                        paintedReef.Mark(area);
                        root = meadow.transform.TransformPoint(local);
                        return true;
                    }
                    var blades = LagoonDriftingAlgae.BuildPatch(meadow.transform,
                        new Vector3(center.x, SeaLevel - depth, center.y), random.Next(), BladeRoot, SeaLevel, random.Next(5,23));
                    if (!blades) continue;
                    planted.Add(center);
                    AddMeadowRenderer("Rooted lagoon blades", blades, bladeMaterial);
                }
            }
            AddMeadowMesh("Green meadow light points",goldMotes,greenGlow,mapping);
        }

        void AddMeadowMesh(string label,MeadowGeometry geometry,Material material,Vector4 mapping)
        {
            if(!material || geometry.Indices.Count==0)return;
            var mesh=new Mesh{name=label,indexFormat=geometry.Vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(geometry.Vertices);mesh.SetTriangles(geometry.Indices,0);
            if(geometry.Uv.Count>0)mesh.SetUVs(0,geometry.Uv);
            if(material==meadowGround)mesh.RecalculateNormals();
            var bounds=mesh.bounds;bounds.Expand(material == meadowGround ? 1.25f : 4f);mesh.bounds=bounds;
            var renderer = AddMeadowRenderer(label, mesh, material);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            var properties=new MaterialPropertyBlock();
            properties.SetTexture(DensityId, greenDensity);
            properties.SetVector("_FieldMapping",mapping);
            properties.SetTexture("_CoralMask",coralMask);
            properties.SetVector("_CoralMaskMapping",coralMapping);
            if (material == meadowGround) properties.SetTexture(PinkDensityId, pinkDensity);
            properties.SetFloat("_PaintedMeadow",1);
            renderer.SetPropertyBlock(properties);
            if (material == greenGlow || material == pinkGlow) lights.Add((renderer,properties));
        }

        MeshRenderer AddMeadowRenderer(string label, Mesh mesh, Material material)
        {
            meadowMeshes.Add(mesh);
            var go = new GameObject(label);
            go.transform.SetParent(meadow.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        sealed class MeadowGeometry
        {
            public readonly List<Vector3> Vertices=new();
            public readonly List<Vector2> Uv=new();
            public readonly List<int> Indices=new();

            public void Billboard(Vector3 root)
            {
                int first=Vertices.Count;
                for(int i=0;i<4;i++)
                {
                    var uv=new Vector2(i&1,i>>1);
                    Vertices.Add(root);Uv.Add(uv);
                }
                Indices.AddRange(new[]{first,first+1,first+2,first+2,first+1,first+3});
            }
        }

        readonly List<(MeshRenderer renderer,MaterialPropertyBlock block)> lights = new();
        readonly ShoreContact[] swimmers = new ShoreContact[4];
        readonly Vector4[] bodies = new Vector4[4], tails = new Vector4[4], wakes = new Vector4[4];
        int bodyCount;

        void LateUpdate()
        {
            if (!Application.isPlaying || !water) return;
            int count = ShoreContact.Select(swimmers,gameObject.scene.handle,SeaLevel,true);
            anemoneContact.Sample(swimmers,count);
            for (int i=0;i<count;i++)
            {
                var source=swimmers[i];
                float lift=source.Swimming ? 0 : .4f;
                Vector4 Point(Vector3 pos) => new Vector4(pos.x,pos.y+lift,pos.z,1);
                bodies[i]=Point(source.Position);
                wakes[i]=Point(source.Wake);
                tails[i]=Point(source.Tail);
            }
            if (count==0 && bodyCount==0) return;
            bodyCount=count;
            void Bind(MaterialPropertyBlock block)
            {
                block.SetVectorArray("_ReefBody",bodies);
                block.SetVectorArray("_ReefTail",tails);
                block.SetFloat("_ReefCount",count);
            }
            foreach (var batch in algaeBatches)
                if (batch.anemone)
                {
                    Bind(batch.properties);
                    batch.properties.SetVectorArray("_ReefWake",wakes);
                }
            foreach (var (renderer,block) in lights)
            {
                Bind(block);
                block.SetVectorArray("_ReefWake",wakes);
                renderer.SetPropertyBlock(block);
            }
            if (planktonBlock!=null)
            {
                Bind(planktonBlock);
                planktonBlock.SetVectorArray("_ReefWake",wakes);
            }
        }

        void ReleaseMeadow()
        {
            lights.Clear();
            Array.Clear(swimmers,0,swimmers.Length);
            anemoneContact.Sample(swimmers,0);
            bodyCount = 0;
            RenderPipelineManager.beginCameraRendering -= DrawAlgae;
            anemoneIndices?.Dispose();
            anemoneIndices = null;
            algaeCells?.Dispose();
            algaeCells = null;
            algaeBatches.Clear();
            if(meadow){meadow.SetActive(false);Release(meadow);}
            meadow=null;
            foreach(var mesh in meadowMeshes)Release(mesh);
            meadowMeshes.Clear();
            foreach(var material in meadowMaterials)Release(material);
            meadowMaterials.Clear();
            if (coralMask) Release(coralMask);
            coralMask = null;
            if (greenDensity) Release(greenDensity);
            if (pinkDensity) Release(pinkDensity);
            greenDensity = pinkDensity = null;
        }

    }
}
