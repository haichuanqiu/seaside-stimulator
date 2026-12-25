using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(500)]
    public sealed partial class IslandReefGardens : MonoBehaviour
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

    }
}
