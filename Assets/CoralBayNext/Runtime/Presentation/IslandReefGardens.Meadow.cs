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
        Texture2D meadowField, meadowContour, coralClearance;

        // Keep the sub-cell gaps between corals consistent across all three layers.
        void BakeClearance(Vector2 min,float step,int width,int height)
        {
            const int scale=4;
            int w=width*scale, h=height*scale;
            float pitch=step/scale;
            var first=min-Vector2.one*((step-pitch)*.5f);
            var data=new byte[w*h];
            Array.Fill(data,(byte)255);
            foreach (var b in plantedCorals)
            {
                float cx=(b.center.x-first.x)/pitch, cz=(b.center.z-first.y)/pitch;
                float rx=(b.extents.x*.78f+.24f)/pitch, rz=(b.extents.z*.78f+.24f)/pitch;
                for(int z=Mathf.Max(0,Mathf.FloorToInt(cz-1.25f*rz));z<h && z<=cz+1.25f*rz;z++)
                    for(int x=Mathf.Max(0,Mathf.FloorToInt(cx-1.25f*rx));x<w && x<=cx+1.25f*rx;x++)
                    {
                        float dx=(x-cx)/rx,dz=(z-cz)/rz;
                        float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.48f,dx*dx+dz*dz));
                        data[z*w+x]=(byte)Mathf.RoundToInt(data[z*w+x]*fade);
                    }
            }
            coralClearance=new Texture2D(w,h,TextureFormat.R8,false,true)
                { name="Anemone clearance",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave };
            coralClearance.SetPixelData(data,0);
            coralClearance.Apply(false,true);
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

        public void RebuildMeadow()
        {
            ClearDiveTiles();
            paintedReef.Clear();
            foreach (var coralBounds in plantedCorals) paintedReef.Mark(coralBounds);
            tallExclusion.Clear();
            ReleaseMeadow();
            if(!water || seabed==null || !meadowGround)return;
            CacheSeabed();
            if(beds.Length==0)return;
            var stamps=(useShelfPreset?ShelfStamps():Enumerable.Empty<MeadowStamp>()).Concat(paint)
                .Select(ToWorld).ToArray();
            if(stamps.All(s=>s.brush==MeadowBrush.Erase))return;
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
            var pixels=new Color32[field.Length];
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
                    float reach = step + (cover.y > .1f ? 1.45f : .3f);
                    var footprint = new Bounds(hit.point,Vector3.one*(2*reach));
                    float substrate=Mathf.Max(cover.x,cover.y);
                    if (substrate<=.01f) continue;
                    // Preserve substrate and short billboards. Only tall polyps need swept clearance.
                    float polyps = cover.y > 0 ? cover.y * fixedReef.Edge(hit.point,step*.55f+.75f) : 0;
                    paintedReef.Mark(footprint);
                    if (cover.y > .1f) tallExclusion.Mark(footprint);
                    pixels[index]=(Color32)new Color(cover.x,cover.y,polyps,substrate);
                    any|=pixels[index].a>0;
                }
            if(!any)return;
            meadow=new GameObject("Painted seabed meadows"){hideFlags=HideFlags.DontSave};
            meadow.transform.SetParent(transform,false);
            meadowField=new Texture2D(width,height,TextureFormat.RGBA32,false,true)
                {name="Seabed meadow mask",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
            // Resolve growth once per painted texel. Preserve the original substrate
            // in the contour texture even where taller plants have been excluded.
            var cores = new Color32[pixels.Length];
            for (int i=0;i<pixels.Length;i++)
                if (pixels[i].g >= SubstrateThreshold && pixels[i].g >= pixels[i].r)
                    cores[i].r = SubstrateThreshold * 2;
            var clearance = MeasureContour(cores,width,height,step,false);
            var greenDistance = MeasureContour(pixels, width, height, step, false);
            var pinkDistance = MeasureContour(pixels, width, height, step, true);
            var contours = new Color32[pixels.Length];
            for (int i = 0; i < contours.Length; i++)
            {
                var paint = pixels[i];
                contours[i] = new Color32(EncodeDistance(greenDistance[i]), EncodeDistance(pinkDistance[i]), paint.r, paint.g);
                float edge = clearance[i]; // negative inside pink beds
                float green = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,1.35f,edge));
                float growth = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.85f,paint.b/255f));
                pixels[i].r = (byte)Mathf.RoundToInt(paint.r*green);
                pixels[i].g = paint.g >= paint.r ? paint.g : (byte)0;
                pixels[i].b = (byte)Mathf.RoundToInt(255*growth*Mathf.SmoothStep(0,1,-edge/1.55f));
            }
            meadowField.SetPixels32(pixels);
            meadowField.Apply(false,true);
            meadowContour = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {name="Seabed meadow contours", wrapMode=TextureWrapMode.Clamp, hideFlags=HideFlags.DontSave};
            meadowContour.SetPixels32(contours);
            meadowContour.Apply(false, true);
            BakeClearance(min,step,width,height);
            var size=new Vector2(width,height)*step;
            var center=min+size*.5f-Vector2.one*step*.5f;
            var mapping=new Vector4(center.x,center.y,1f/size.x,1f/size.y);
            var ground=new MeadowGeometry();
            var used=new int[field.Length];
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
                if(!wet[a] || !wet[b] || !wet[c] || pixels[a].a+pixels[b].a+pixels[c].a==0)return;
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
            PrepareAlgae(width, height, step, pixels, positions, wet, mapping);
            PlantMeadow(min,step,width,height,pixels,stamps,mapping);
        }

        static byte EncodeDistance(float distance) =>
            (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f + distance * .25f) * 255f);

        static float[] MeasureContour(Color32[] pixels, int width, int height, float step, bool pink)
        {
            var distance = new float[pixels.Length];
            int Coverage(int i) => pink ? pixels[i].g : pixels[i].r;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    int cover = Coverage(i);
                    distance[i] = 2f;
                    void SeedFrom(int j)
                    {
                        int neighbor = Coverage(j);
                        if ((cover >= SubstrateThreshold) == (neighbor >= SubstrateThreshold)) return;
                        float fraction = (SubstrateThreshold - cover) / (float)(neighbor - cover);
                        distance[i] = Mathf.Min(distance[i], fraction * step);
                    }
                    if (x > 0) SeedFrom(i - 1);
                    if (x < width - 1) SeedFrom(i + 1);
                    if (y > 0) SeedFrom(i - width);
                    if (y < height - 1) SeedFrom(i + width);
                }
            float diagonal = step * 1.414214f;
            for (int direction = 1; direction >= -1; direction -= 2)
                for (int row = 0; row < height; row++)
                    for (int column = 0; column < width; column++)
                    {
                        int x = direction > 0 ? column : width - 1 - column;
                        int y = direction > 0 ? row : height - 1 - row;
                        int i = y * width + x;
                        if (column > 0) distance[i] = Mathf.Min(distance[i], distance[i - direction] + step);
                        if (row == 0) continue;
                        int neighbor = i - direction * width;
                        distance[i] = Mathf.Min(distance[i], distance[neighbor] + step);
                        if (x > 0) distance[i] = Mathf.Min(distance[i], distance[neighbor - 1] + diagonal);
                        if (x < width - 1) distance[i] = Mathf.Min(distance[i], distance[neighbor + 1] + diagonal);
                    }
            for (int i = 0; i < distance.Length; i++)
                if (Coverage(i) >= SubstrateThreshold) distance[i] = -distance[i];
            return distance;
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

        void PrepareAlgae(int width, int height, float step, Color32[] pixels, Vector3[] floor,
            bool[] wet, Vector4 mapping)
        {
            var cells = new List<Vector4>();
            void AddLayer(Material source, bool pink)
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
                                bool Covered(int i) => (pink ? pixels[i].g : pixels[i].r) >= SubstrateThreshold;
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
                        properties.SetTexture("_DensityMap",meadowField);
                        properties.SetVector("_FieldMapping",mapping);
                        properties.SetTexture("_CoralClearance",coralClearance);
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
            AddLayer(shortGrass,false);
            AddLayer(shortPink,true);
            if (cells.Count == 0) return;
            algaeCells = new GraphicsBuffer(GraphicsBuffer.Target.Structured,cells.Count,16);
            algaeCells.SetData(cells);
            foreach (var batch in algaeBatches) batch.properties.SetBuffer("_AlgaeCells",algaeCells);
            RenderPipelineManager.beginCameraRendering += DrawAlgae;
        }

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
                    Graphics.RenderPrimitivesIndexed(parameters,MeshTopology.Triangles,anemoneIndices,
                        anemoneIndices.count,0,batch.count*blades);
                }
                else Graphics.RenderPrimitives(parameters,MeshTopology.Triangles,blades*6,batch.count);
            }
        }

        void PlantMeadow(Vector2 min,float step,int width,int height,Color32[] field,
            MeadowStamp[] stamps,Vector4 mapping)
        {
            var goldMotes=new MeadowGeometry();
            Color32 Cover(Vector2 p)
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
                    if(cover.r<95)continue;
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
                        if (cover.r < 100 ||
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
                        if (cover.r < SubstrateThreshold + 12 || !RootAt(point, out var local)) return false;
                        var area = new Bounds(candidate,Vector3.one*5f);
                        if (fixedReef.Hits(area) || tallExclusion.Hits(area) || plantedCorals.Any(b=>b.Intersects(area))) return false;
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
            properties.SetTexture("_DensityMap",meadowField);
            properties.SetVector("_FieldMapping",mapping);
            if (material == meadowGround)
            {
                properties.SetTexture("_PaintedContour", meadowContour);
                properties.SetTexture("_CoralClearance", coralClearance);
            }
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
            if(meadowField)Release(meadowField);
            meadowField=null;
            if (meadowContour) Release(meadowContour);
            meadowContour = null;
            if (coralClearance) Release(coralClearance);
            coralClearance=null;
        }
    }
}
