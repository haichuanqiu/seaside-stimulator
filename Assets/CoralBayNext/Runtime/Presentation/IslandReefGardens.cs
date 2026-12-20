using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed partial class IslandReefGardens : MonoBehaviour
    {
        [SerializeField] Transform water;
        [SerializeField] Collider[] seabed;
        [SerializeField] GameObject coralGardens;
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
            if (!PrepareReef(Application.isPlaying)) return;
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

        bool PrepareReef(bool filterSectors)
        {
            if (garden || !water || seabed == null) return false;
            CacheSeabed();
            if (beds.Length == 0) return false;
            float Depth(RaycastHit hit) => water.position.y-hit.point.y;
            var random = new System.Random(seed);
            float Random(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            if (reefSeed==0) reefSeed=seed;
            // Imported scatter groups contain multiple LODs. Keep or hide the whole group.
            if (filterSectors)
            {
                void FilterSector(Transform sector)
                {
                    foreach (Transform patch in sector)
                    {
                        if (!patch.gameObject.activeSelf) continue;
                        var h = Habitat(patch.position,0);
                        if (h.reef < .085f) patch.gameObject.SetActive(false);
                    }
                }
                foreach (Transform root in transform)
                {
                    if (root.name=="Shallow coral gardens") FilterSector(root);
                    if (root.name=="Crescent outer reefs" || root.name=="Crescent reef slopes")
                        foreach (Transform sector in root) FilterSector(sector);
                }
            }
            coralFootprints.Clear();
            foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
                if (part.gameObject.activeInHierarchy && part.sharedMaterial && (part.sharedMaterial == formationMaterial || part.sharedMaterial == coral))
                    coralFootprints.Add(part.bounds);
            gardenClouds.Clear();
            reefIslets.Clear();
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
            // Preserve authored groups and materials, fitting each coral root to the local slope.
            var groups = coralGardens ? coralGardens.transform.Cast<Transform>()
                .Select(t=>t.Find("Reef faces")).Where(t=>t)
                .Select(t=>t.Cast<Transform>().Where(child=>child.GetComponent<MeshRenderer>() &&
                    (child.name.StartsWith("Outcrop") || child.name=="Crescent reef formations")).Take(3).ToArray())
                .Where(a=>a.Length>=2).ToArray()
                : System.Array.Empty<Transform[]>();
            for (int i=0; i<sites.Count; i++)
            {
                float angle = Random(0,2*Mathf.PI);
                var offsetFromMeadow = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*patchRadius*Random(.25f,1.7f);
                if (!Floor(sites[i],out var site)) continue;
                var biome = Habitat(site.point,1-site.normal.y);
                bool islet = biome.grass>.52f && Depth(site)>5 && i%3!=0 && i%2==0;
                var center = sites[i]+offsetFromMeadow*(islet ? .48f : 1f);
                if (!Floor(center,out var anchor) || Depth(anchor)<meadowDepth || Depth(anchor)>MeadowLimit)
                    continue;
                if (!islet && Habitat(anchor.point,1-anchor.normal.y).reef < .2f) continue;
                if (groups.Length==0) continue;
                var group = groups[i%groups.Length];
                var pivot = group.Aggregate(Vector3.zero,(sum,t)=>sum+t.localPosition)/group.Length;
                float span = group.Max(t=>Vector3.ProjectOnPlane(t.localPosition-pivot,Vector3.up).magnitude);
                float scale = Mathf.Min(1f,patchRadius*(islet ? .48f : .92f)/Mathf.Max(span,.1f));
                var rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
                float top = float.NegativeInfinity;
                foreach (var source in group)
                {
                    var offset=rotation*((source.localPosition-pivot)*scale);
                    if (!Floor(center+new Vector2(offset.x,offset.z),out var root) || Depth(root)<2.5f) continue;
                    var piece=Instantiate(source,garden.transform,false);
                    piece.localScale *= islet ? .68f : .94f;
                    piece.SetPositionAndRotation(root.point-Vector3.up*.012f,
                        Quaternion.FromToRotation(Vector3.up,root.normal)*rotation*source.localRotation);
                    var bounds=piece.GetComponent<MeshRenderer>().bounds;
                    if (bounds.max.y>SeaLevel-.5f) { piece.gameObject.SetActive(false); Release(piece.gameObject); continue; }
                    coralFootprints.Add(bounds);
                    top=Mathf.Max(top,bounds.max.y);
                }
                if (float.IsNegativeInfinity(top)) continue;
                if (islet) reefIslets.Add(i);
                if (top<SeaLevel-2.8f) gardenClouds.Add(new Vector3(center.x,top+.5f,center.y));
            }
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
        readonly HashSet<int> reefIslets = new();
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
