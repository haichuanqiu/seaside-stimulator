using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandReefGardens
    {
        [SerializeField] Material formationMaterial;
        [SerializeField] Mesh[] reefRocks, reefHeads, reefFans, reefFronds;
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
        readonly Footprint fixedReef = new(), paintedReef = new(), tallExclusion = new();
        sealed class Footprint
        {
            readonly HashSet<Vector2Int> cells = new();
            public void Clear() => cells.Clear();
            public void Mark(Bounds area) => Visit(area,true);
            public bool Hits(Bounds area) => Visit(area,false);
            public float Edge(Vector3 p,float radius)
            {
                float best = radius+1.5f;
                int limit = Mathf.CeilToInt(best);
                int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.z);
                for (int z=cz-limit;z<=cz+limit;z++)
                    for (int x=cx-limit;x<=cx+limit;x++)
                    {
                        if (!cells.Contains(new Vector2Int(x,z))) continue;
                        float dx=Mathf.Max(0,Mathf.Abs(x+.5f-p.x)-.5f);
                        float dz=Mathf.Max(0,Mathf.Abs(z+.5f-p.z)-.5f);
                        best=Mathf.Min(best,Mathf.Sqrt(dx*dx+dz*dz));
                        if (best<=radius) return 0;
                    }
                float noise=Mathf.PerlinNoise(p.x*.45f,p.z*.45f);
                return Mathf.SmoothStep(0,1,Mathf.Clamp01((best-radius-noise*.5f)));
            }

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
                    Place(reefHeads,center+across*spur,spur*.52f);
                }
                int heads = random.Next(2,6);
                for (int j=0; j<heads; j++)
                {
                    float t = (j+Range(.15f,.85f))/heads*2-1;
                    Vector2 spine = center+along*(t*run)+across*(lean*t*t*run);
                    float scale = size*(1-.48f*Mathf.Abs(t));
                    Place(random.Next(3)==0 ? reefRocks : reefHeads,spine,scale);
                    Place(reefRocks,spine+across*Range(-2f,-.8f)*scale,scale*Range(.45f,1.2f));
                    int fans = random.Next(1,5);
                    for (int k=0; k<fans; k++)
                        Place(reefFans,spine+(along*Range(-1,1)+across*Range(.9f,2.2f))*scale,
                            Range(.5f,1.35f)*Mathf.Sqrt(scale));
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
                if (paintedReef.Hits(world) || (frond && fixedReef.Hits(world))) return;
                if (tile.formations.Count==0) tile.bounds = world;
                else tile.bounds.Encapsulate(world);
                tile.formations.Add((mesh,matrix,world,frond));
                if (palette==reefHeads && world.max.y < SeaLevel-2.7f &&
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
    }
}
