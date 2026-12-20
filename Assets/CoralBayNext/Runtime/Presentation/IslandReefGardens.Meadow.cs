using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandReefGardens
    {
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
                if (reefIslets.Contains(i))
                {
                    radius=patchRadius*R(2.8f,4.1f);
                    width=R(.68f,.96f);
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
            if (!PrepareReef(true)) throw new InvalidOperationException("找不到可采样的海床。");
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
            // The swim stroke is posed manually in LateUpdate. Sample after it, once per view.
            var player = IslandWalkPlayer.Active;
            anemoneContact.Sample(player && player.isActiveAndEnabled && player.IsSwimming &&
                player.gameObject.scene == gameObject.scene ? player.VisibleRig : null);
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
                    anemoneContact.Bind(batch.properties, batch.bounds);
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
            var bladeShader = Resources.Load<Shader>("LagoonRootedBlade");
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
        readonly List<(Transform actor,Vector3 tail,Vector3 wake)> swimmers = new();
        readonly Vector4[] bodies = new Vector4[4], tails = new Vector4[4], wakes = new Vector4[4];
        float nextScan;
        int bodyCount;

        void LateUpdate()
        {
            if (!Application.isPlaying || !water) return;
            if (Time.time >= nextScan)
            {
                nextScan = Time.time+1f;
                swimmers.RemoveAll(s => !s.actor || !s.actor.gameObject.activeInHierarchy);
                void Track(Component actor, bool player)
                {
                    if (actor.gameObject.scene!=gameObject.scene || swimmers.Any(s=>s.actor==actor.transform)) return;
                    var pos = actor.transform.position;
                    swimmers.Insert(player ? 0 : swimmers.Count,(actor.transform,pos,pos));
                }
                foreach (var player in FindObjectsByType<IslandWalkPlayer>(FindObjectsSortMode.None)) Track(player,true);
                foreach (var resident in FindObjectsByType<IslandResident>(FindObjectsSortMode.None)) Track(resident,false);
            }
            int count = 0;
            float follow = 1-Mathf.Exp(-Time.deltaTime*3.4f);
            float recovery = 1-Mathf.Exp(-Time.deltaTime*3.1f);
            for (int i=0;i<swimmers.Count;i++)
            {
                var (actor,tail,wake) = swimmers[i];
                if (!actor) continue;
                var pos = actor.position;
                if ((tail-pos).sqrMagnitude>16f) wake=tail=pos;
                // Follow the filtered path through turns. A second, slower sample
                // keeps a short release after the swimmer changes direction or stops.
                var previousTail=tail;
                tail=Vector3.Lerp(tail,pos,follow);
                wake=Vector3.Lerp(wake,(previousTail+tail)*.5f,recovery);
                swimmers[i]=(actor,tail,wake);
                if (!actor.gameObject.activeInHierarchy || pos.y>SeaLevel+.5f || count==bodies.Length) continue;
                bodies[count]=new Vector4(pos.x,pos.y+.4f,pos.z,1);
                wakes[count]=new Vector4(wake.x,wake.y+.4f,wake.z,1);
                tails[count++]=new Vector4(tail.x,tail.y+.4f,tail.z,1);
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
            swimmers.Clear();
            nextScan = bodyCount = 0;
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
