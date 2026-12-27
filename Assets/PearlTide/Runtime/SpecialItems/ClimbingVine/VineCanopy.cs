using System.Collections.Generic;
using PearlTide.Model.Buildings;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Sample=PearlTide.Model.Buildings.ClimbingVinePart.Sample;

namespace PearlTide.Presentation
{
    // One double-sided coloured mesh. Density and every bract are derived locally
    // from the saved scaffold. No GameObjects, physics or random state per flower.
    internal sealed class VineCanopy
    {
        readonly List<Sample> previous=new();
        internal IReadOnlyList<Sample> Samples=>previous;
        int previousSeed;
        bool Matches(ClimbingVinePart data)
        {
            if(data.seed!=previousSeed || previous.Count!=data.samples.Count)return false;
            for(int i=0;i<previous.Count;i++)
            {
                var a=previous[i];var b=data.samples[i];
                if(a.parent!=b.parent || a.point!=b.point || a.normal!=b.normal || a.foliage!=b.foliage || a.mode!=b.mode || a.thinning!=b.thinning)return false;
            }
            return true;
        }

        // One scratch builder for normal scene loads, one for interactive edits.
        // Never wait on the worker from the main thread. A superseding brush
        // stroke can abandon a build without touching the currently drawn mesh.
        static readonly VineGeometry immediate=new(), background=new();
        static readonly SemaphoreSlim available=new(1,1);

        internal void Render(ClimbingVinePart data,Mesh mesh,VineStroke stroke)
        {
            if(Matches(data))return;
            immediate.Build(data,stroke?.Slots,data.seed==previousSeed?layout:null,default,variety);
            Upload(immediate,data,mesh,stroke);
        }

        internal async Task RenderAsync(ClimbingVinePart snapshot,Mesh mesh,VineStroke stroke,CancellationToken token)
        {
            var before=snapshot.seed==previousSeed?layout:null;
            await available.WaitAsync(token);
            try
            {
                await PearlTide.Simulation.PlayerWork.Run(()=>background.Build(snapshot,stroke.Slots,before,token,variety),token);
                token.ThrowIfCancellationRequested();
                Upload(background,snapshot,mesh,stroke);
            }
            finally{available.Release();}
        }

        void Upload(VineGeometry geometry,ClimbingVinePart data,Mesh mesh,VineStroke stroke)
        {
            geometry.Upload(mesh,stemLevels);
            SetStemMesh(mesh);
            BindTiles(geometry,stroke);
            previous.Clear();previous.AddRange(data.samples);previousSeed=data.seed;
        }
        Mesh stemMesh;
        int activeRange;
        float lastFade=-1;
        internal static readonly int Fade=Shader.PropertyToID("_VineDistanceFade");
        readonly MaterialPropertyBlock properties=new();

        void SetStemMesh(Mesh mesh)
        {
            stemMesh=mesh;
            activeRange=-1;
            mesh.SetSubMesh(0,stemLevels[0],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
        }

        void SelectRange(int range)
        {
            if(range==activeRange)return;
            stemMesh.SetSubMesh(0,stemLevels[range],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            activeRange=range;
        }

        internal void UpdateDetail(Camera camera)
        {
            if(!stemMesh)return;
            var root=stem.transform;
            var scale=root.lossyScale;
            float largest=Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
            // Start only once the nearest part of the vine is small. Keep
            // orthographic and zoomed views at equivalent projected sizes.
            float zoom=camera.orthographic?camera.orthographicSize/Mathf.Max(.001f,largest):
                Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            zoom/=IslandGameSession.DetailScale;
            var eye=root.InverseTransformPoint(camera.transform.position);
            float distance=camera.orthographic?zoom:Mathf.Sqrt(stemMesh.bounds.SqrDistance(eye))*zoom;
            float fade=stemLevels[2].indexCount==0?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.5f,10.5f,distance));
            bool far=fade>=1;
            bool switched=activeRange<0 || (activeRange==2)!=far;
            SelectRange(far?2:0);
            if(fade!=lastFade)
            {
                stem.GetPropertyBlock(properties);
                properties.SetFloat(Fade,fade);
                stem.SetPropertyBlock(properties);
                lastFade=fade;
            }
            if(far && !switched)return;
            foreach(var tile in tiles.Values)
            {
                if(switched)tile.renderer.forceRenderingOff=far;
                if(!far)tile.UpdateDetail(eye,zoom,camera.orthographic,fade);
            }
        }
        readonly MeshRenderer stem;
        readonly SubMeshDescriptor[] stemLevels=new SubMeshDescriptor[3];
        readonly Dictionary<Vector3Int,VineTile> tiles=new();
        Dictionary<Vector3Int,VineGeometry.Spray[]> layout;
        readonly VineSpecies variety;
        internal VineCanopy(MeshRenderer stem,VineSpecies variety=VineSpecies.Bougainvillea)
        {
            this.stem=stem;
            this.variety=variety;
        }

        void BindTiles(VineGeometry geometry,VineStroke stroke)
        {
            foreach(var pair in tiles)
                if(!geometry.result.ContainsKey(pair.Key))pair.Value.Dispose();
            if(layout!=null)
                foreach(var key in layout.Keys)
                    if(!geometry.result.ContainsKey(key))tiles.Remove(key);

            foreach(var pair in geometry.changed)
            {
                if(pair.Value.Empty)
                {
                    if(tiles.Remove(pair.Key,out var empty))empty.Dispose();
                    continue;
                }
                if(!tiles.TryGetValue(pair.Key,out var tile))
                    tiles.Add(pair.Key,tile=new VineTile(stem));
                tile.Upload(pair.Value);
                stroke?.Include(tile.renderer);
            }
            layout=geometry.result;
        }

        internal void Dispose()
        {
            foreach(var tile in tiles.Values)tile.Dispose();
            tiles.Clear();
            layout=null;
        }
    }

    internal sealed class VineGeometry
    {
        // One interleaved stream avoids repacking five Unity mesh channels
        // and recomputing the same bounds on the frame the stroke lands.
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct CanopyVertex
        {
            public Vector3 position,normal;
            public Color32 color;
            public Vector4 detail,collapse;
            public Color32 endNormal,endColor;
        }
        static readonly VertexAttributeDescriptor[] layout={
            new(VertexAttribute.Position),
            new(VertexAttribute.Normal),
            new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
            new(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
            new(VertexAttribute.TexCoord2,VertexAttributeFormat.UNorm8,4),
            new(VertexAttribute.TexCoord3,VertexAttributeFormat.UNorm8,4)
        };
        CanopyVertex[] vertices=new CanopyVertex[512];
        int vertexCount;
        Bounds bounds;
        // The low two bits are tissue type. Higher bits select a temporary
        // brush transform, so no additional vertex stream is needed.
        int slot;
        readonly List<int> triangles=new();
        readonly Dictionary<Vector3Int,int> buckets=new();
        int[] links,children;
        uint state;
#if UNITY_EDITOR
        // Static plant props use the same leaf stream but never need brush or morph data.
        internal static Mesh BakeFoliage(System.Action<VineGeometry> generate)
        {
            var g=new VineGeometry {state=93257};
            generate(g);
            int count=g.vertexCount;
            var positions=new Vector3[count];
            var normals=new Vector3[count];
            var colors=new Color32[count];
            var detail=new List<Vector4>(count);
            for(int i=0;i<count;i++)
            {
                var v=g.vertices[i];
                positions[i]=v.position;
                normals[i]=v.normal;
                colors[i]=v.color;
                detail.Add(v.detail);
            }
            var mesh=new Mesh {vertices=positions,normals=normals,colors32=colors};
            mesh.SetUVs(0,detail);
            mesh.SetTriangles(g.triangles,0);
            return mesh;
        }
#endif
        internal float Unit()
        {
            state^=state<<13;state^=state>>17;state^=state<<5;
            return (state&0xffffff)/16777216f;
        }
        int Vertex(Vector3 p,Vector3 n,Color32 c,float x=0,float y=0,float flex=0,float tissue=0)
        {
            if(vertexCount==vertices.Length)System.Array.Resize(ref vertices,vertexCount*2);
            vertices[vertexCount]=new CanopyVertex{position=p,normal=n,color=c,detail=new Vector4(x,y,flex,tissue+4*slot)};
            if(vertexCount==0)bounds=new Bounds(p,Vector3.zero);
            else bounds.Encapsulate(p);
            return vertexCount++;
        }
        void Face(int a,int b,int c)
        {
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
        }
        static Vector3 Side(Vector3 n)=>Vector3.Cross(n,Mathf.Abs(n.y)>.87f?Vector3.right:Vector3.up).normalized;
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt(p*2);
        int Density(List<Sample> tree,int index)
        {
            var s=tree[index];var center=Cell(s.point);
            int count=0;
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
            {
                if(!buckets.TryGetValue(center+new Vector3Int(x,y,z),out int j))continue;
                for(;j>=0;j=links[j])
                {
                    var other=tree[j];
                    if((other.point-s.point).sqrMagnitude<.245f && Vector3.Dot(s.normal,other.normal)>-.3f)
                        if(++count>=16)return count; // density is saturated
                }
            }
            return count;
        }
        void ResetBuffers()
        {
            vertexCount=0;triangles.Clear();bounds=default;
            BeginPetals();
        }

        VineSpecies species;
        internal void Build(ClimbingVinePart data,int[] slots,Dictionary<Vector3Int,Spray[]> previous,CancellationToken token,VineSpecies variety=VineSpecies.Bougainvillea)
        {
            species=variety;
            ResetBuffers();
            BeginTiles();
            buckets.Clear();
            var tree=data.samples;
            // Reuse the builder across plants and strokes. All three arrays
            // are scratch data, so growing them doesn't require a copy.
            if(links==null || links.Length<tree.Count)
            {
                int size=Mathf.NextPowerOfTwo(Mathf.Max(64,tree.Count));
                links=new int[size];
                children=new int[size];
                wood=new Joint[size];
            }
            else System.Array.Clear(children,0,tree.Count);
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                if(s.parent>=0)children[s.parent]++;
                var cell=Cell(s.point);
                links[i]=buckets.TryGetValue(cell,out var head)?head:-1;
                buckets[cell]=i;
            }
            slot=0;
            PrepareStems(tree);
            distant.AddRange(triangles); // the small foot at the pot is shared
            for(int i=1;i<tree.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                var end=tree[i];
                if(end.parent<0)continue;
                int branch=slots?[i]??0;
                int spans=Sweep(tree,i,slots?[end.parent]??0,branch);
                if(end.foliage==0)continue;
                PrepareSpray(tree,i,spans,branch,data.seed);
            }
            BuildTiles(previous,token);
            PackLevels();
            bounds.Expand(.04f);
        }

        void PrepareSpray(List<Sample> tree,int i,int spans,int branch,int seed)
        {
            var end=tree[i];
            var a=tree[end.parent].point;
            var b=end.point;
            float weight=end.Strength;
            slot=branch==0?0:branch+1;
            state=unchecked((uint)(seed ^ Mathf.RoundToInt(b.x*1000)*73856093 ^
                Mathf.RoundToInt(b.y*1000)*19349663 ^ Mathf.RoundToInt(b.z*1000)*83492791))|1u;
            var n=end.normal.normalized;
            float dense=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,16,Density(tree,i)));
            // Older upright stems near the pot stay woody. Trailing and
            // horizontal shoots can still flower at ground level.
            float light=Mathf.SmoothStep(.28f,1,Mathf.InverseLerp(.45f,2.65f,b.y));
            if(Mathf.Abs(n.y)>.62f || end.mode==ClimbingVinePart.Mode.Hang)light=1;
            float capacity=ClimbingVine.Reach(end.foliage);
            bool lip=end.mode==ClimbingVinePart.Mode.Crown;
            bool exposed=lip || end.mode==ClimbingVinePart.Mode.Spread ||
                (end.mode==ClimbingVinePart.Mode.Climb && Mathf.Abs(Vector3.Dot((b-a).normalized,n))>.8f);
            var bow=Vector3.zero;
            if(species==VineSpecies.Bougainvillea && exposed && capacity>.09f && (b-a).sqrMagnitude>.012f)
            {
                // Keep the two basal leaves in the checked crown envelope.
                var side=Vector3.Cross(n,b-a);
                if(side.sqrMagnitude<.0001f)side=Side(n);
                else side.Normalize();
                float lift=Mathf.Min(.037f,capacity*.16f);
                bow=(n+side*(Mathf.Sin(b.y*10+b.x*3+b.z*7)*.96f))*lift;
                var mid=(a+b)*.5f+bow;
                var foot=OnStem(spans,.5f);
                int stalk=Vertex(foot,n,Ink(0x5a4924));
                Vertex(mid-side*.003f,n,Ink(0x668332));
                Vertex(mid+side*.003f,n,Ink(0x668332));
                Face(stalk,stalk+1,stalk+2);
                Pinch(stalk,stalk+3,mid);
                float size=Mathf.Min(capacity*.39f,.052f+.062f*weight);
                var along=Vector3.Cross(n,side);
                Blade(mid,(side+n*.58f+along*.24f).normalized,along,(n+side).normalized,
                    size,Ink(0x358346),size*.06f,true);
                Blade(mid,(-side+n*.62f-along*.44f).normalized,-along,(n-side).normalized,
                    size*.85f,Ink(0x66a337),size*.05f,true);
            }
            float reach=Mathf.Min(capacity,Mathf.Lerp(.093f,.325f,dense)*(.61f+.52f*Unit())*light);
            if(species==VineSpecies.Monstera)
                reach=Mathf.Min(capacity,reach*1.18f+.047f);
            // Leave a small rosette along sparse shoots, even near the pot.
            // The saved clearance always takes priority over leaf size.
            reach=Mathf.Min(capacity,Mathf.Lerp(Mathf.Max(.031f,reach*.16f),reach,weight));
            float flush=Mathf.PerlinNoise(b.x*1.73f+b.y*1.22f,b.z*1.61f-b.y*.76f);
            float bloom=Mathf.Clamp01((.32f+dense*.58f+(flush-.5f)*1.65f)*light+(children[i]==0?.31f:0));
            bloom*=Mathf.Sqrt(weight);
            if(lip)reach=Mathf.Min(capacity,Mathf.Max(reach,.034f+.077f*weight));
            if(!lip && weight<.25f && (state&1023)>4096*weight)return;
            if(!lip && dense>.72f && children[i]==1 && Unit()<.31f)return;
            // A large blade occupies several nodes. Thin interior shoots before
            // making petioles, retaining the young leaf at every growing tip.
            if(species==VineSpecies.Monstera && children[i]==1 && Unit()<dense*.6f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt((a-b).magnitude/.32f),1,5);
            var spray=new Spray{a=a,b=b,n=n,bow=bow,capacity=capacity,reach=reach,bloom=bloom,
                steps=steps,slot=slot,random=state};
            QueueSpray(spray);
            for(int j=0;j<steps;j++)
            {
                var c=spray.Center(j,out float u,out float r);
                Stalk(OnStem(spans,u),c,n,r);
            }
        }

        // A change of trunk thickness moves this end of the stalk, not the
        // flower cluster at the other end. Keep it with the woody skeleton.
        void Stalk(Vector3 attachment,Vector3 c,Vector3 n,float r)
        {
            var x=Side(n);
            float flex=r*.044f;
            // The midrib supports the outer sprays. Its base shares the
            // climbing stem's zero wind weight.
            float w=Mathf.Min(.005f,r*.062f);
            int baseIndex=Vertex(attachment-x*w,n,Ink(0x59402a));
            Vertex(attachment+x*w,n,Ink(0x694028));
            Vertex(c+x*w*.65f,n,Ink(0x68812c),0,0,flex*.45f);
            Vertex(c-x*w*.65f,n,Ink(0x496124),0,0,flex*.45f);
            Face(baseIndex,baseIndex+1,baseIndex+2);Face(baseIndex,baseIndex+2,baseIndex+3);
            Merge(baseIndex,attachment,EncodeNormal(n),vertices[baseIndex].color);
            Merge(baseIndex+1,attachment,EncodeNormal(n),vertices[baseIndex+1].color);
            Merge(baseIndex+2,c,EncodeNormal(n),vertices[baseIndex+2].color);
            Merge(baseIndex+3,c,EncodeNormal(n),vertices[baseIndex+3].color);
        }

        void GenerateSpray(Spray spray)
        {
            slot=spray.slot;
            state=spray.random;
            for(int j=0;j<spray.steps;j++)
            {
                var c=spray.Center(j,out _,out float r);
                if(species==VineSpecies.Bougainvillea)Flush(c,spray.n,r,spray.bloom);
                else new TropicalSpray(this,c,spray.n,r).Grow(species,spray.bloom);
            }
        }

        // All species share the brush, tile cache and final silhouette stream.
        internal void BloomSlot(bool enter){if(slot!=0)slot+=enter?1:-1;}
        internal void Leaf(Vector3 p,Vector3 d,Vector3 n,float length,Color32 color)
            => Blade(p,d,Vector3.Cross(n,d).normalized,n,length,color,length*.045f);
        internal void Stem(Vector3 a,Vector3 b,Vector3 n,float width)
        {
            var side=Vector3.Cross(b-a,n).normalized*width;
            if(side.sqrMagnitude<1e-10f)side=Side(n)*width;
            int root=Vertex(a-side,n,Ink(0x45682d));
            Vertex(a+side,n,Ink(0x9aa44c));
            Vertex(b+side*.7f,n,Ink(0x739441));
            Vertex(b-side*.7f,n,Ink(0x457438));
            Face(root,root+2,root+1);Face(root,root+3,root+2);
            Pinch(root,root+4,(a+b)*.5f);
        }
        // Negative longitudinal UV marks foliage with its own vein topology.
        // The collapse coordinates are independent of the curved surface UVs.
        internal void Lamina(in Facet f,int col,int cols,int row,int rows,Vector3 point,Vector3 normal,
            Color32 tint,float flex,float across,float along,bool cut,float blend=-1)
        {
            float u=blend<0?col/(float)cols:blend;
            float t=row/(float)rows;
            int k=Vertex(point,normal,tint,across,-1-along,flex,f.kind);
            var edge=Vector3.Lerp(f.a,f.b,u);
            Merge(k,Vector3.Lerp(edge,f.c,t),f,Mathf.RoundToInt((1-u)*(1-t)*12)+16*Mathf.RoundToInt(u*(1-t)*12));
            if(row==0||col==0||cut)return;
            Face(k-cols-2,k-1,k);Face(k-cols-2,k,k-cols-1);
        }

        internal void Reed(Vector3 a,Vector3 b,float start,float end,Color32 basal,Color32 tip)
        {
            var axis=(b-a).normalized;
            if(axis.sqrMagnitude<.5f)return;
            var x=Side(axis);
            var y=Vector3.Cross(axis,x);
            var circle=rings[6];
            int first=vertexCount;
            for(int i=0;i<circle.Length;i++)
            {
                var normal=x*circle[i].x+y*circle[i].y;
                int k=Vertex(a+normal*start,normal,basal);
                Vertex(b+normal*end,normal,tip);
                int next=first+2*((i+1)%circle.Length);
                Face(k,next,k+1);
                Face(k+1,next,next+1);
            }
            Pinch(first,vertexCount,(a+b)*.5f);
        }

        internal void Patch(in Facet f)=>facets.Add(f);
        internal void Rib(in Facet f,int col,int cols,int row,int rows,Vector3 pos,Vector3 n,Color32 color,float flex,bool cut=false)
        {
            float u=col/(float)cols,t=row/(float)rows;
            int k=Vertex(pos,n,color,2*u-1,t,flex*(.32f+.68f*t),f.kind);
            var edge=Vector3.Lerp(f.a,f.b,u);
            Merge(k,Vector3.Lerp(edge,f.c,t),f,Mathf.RoundToInt((1-u)*(1-t)*12)+16*Mathf.RoundToInt(u*(1-t)*12));
            if(row==0||col==0||cut)return;
            Face(k-cols-2,k-1,k);Face(k-cols-2,k,k-cols-1);
        }

        // A spray is rooted on the checked branch. The outermost points stay
        // inside its free crown sphere, including the small wind excursion.
        void Flush(Vector3 c,Vector3 n,float r,float bloom)
        {
            var x=Side(n);var y=Vector3.Cross(n,x);
            float angle=Unit()*6.283185f;
            float warmth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.73f,
                Mathf.PerlinNoise(c.x*.89f+c.z*.48f+8,c.y*1.1f-c.z*.62f+3)));
            float flex=r*.044f;
            // Lower foliage shields the branch. The tips fan out past the inflorescence.
            int leaves=r<.075f?3:r<.15f?4:6;
            for(int j=0;j<leaves;j++)
            {
                // Alternate along the shoot, with a slow turn about its axis.
                float t=angle+j*2.86f+(Unit()-.5f)*.52f;
                var radial=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                var side=Vector3.Cross(n,radial);
                float u=j/(float)leaves;
                var start=c-n*r*(.73f-.70f*u);
                float rise=.18f+.49f*u+Unit()*.22f;
                var dir=(radial+n*rise-Vector3.up*.14f).normalized;
                var normal=(Vector3.Cross(dir,side)+n*.35f+Vector3.up*.46f).normalized;
                var mid=Color32.Lerp(Ink(0x084433),Ink(0x91ba39),Mathf.Clamp01(.07f+u*.34f+Unit()*.48f+dir.y*.16f));
                Blade(start,dir,side,normal,r*(.67f+.245f*Unit()),mid,flex*(.28f+.65f*u));
            }

            if(slot!=0)slot++;
            float bloomLoad=Mathf.Clamp01(bloom*1.32f+Unit()*.42f-.21f);
            int buds=Mathf.RoundToInt(bloomLoad*(r<.07f?2:r<.14f?4:r<.21f?6:9));
            if(bloom<.15f && Unit()>bloom*3)buds=0;
            // Leave small sprays intact. Space the flared flowers over the
            // same hemisphere, without enlarging them after thinning.
            int heads=buds<=3?buds:Mathf.RoundToInt(buds*.7f);
            for(int j=0;j<heads;j++)
            {
                float t=angle+j*2.399963f+Unit()*.36f;
                var radial=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                var side=Vector3.Cross(n,radial);
                float h=1-.99f*(j+.23f*Unit())/heads;
                var d=radial*Mathf.Sqrt(1-h*h)+n*h;
                // Outward-facing cups, with a little lift towards the sun.
                var facing=(d+n*.18f+Vector3.up*(.26f+.17f*radial.x)).normalized;
                var axis=Vector3.Cross(facing,side).normalized;
                side=Vector3.Cross(axis,facing);
                // Bracts share a maturity, but the three tubes open in sequence.
                float age=Unit();
                float size=r*(.37f+.138f*age)*(buds<4?1.05f:1);
                var throat=c+d*r*(.34f+.12f*Unit());
                float travel=flex*(.79f+.21f*Unit());
                int stalk=Vertex(c,n,Ink(0x505830),0,0,flex*.45f);
                Vertex(throat-side*size*.14f,d,Ink(0x901648),0,0,travel*.68f);
                Vertex(throat+side*size*.14f,d,Ink(0xb32156),0,0,travel*.68f);
                Face(stalk,stalk+1,stalk+2);
                Pinch(stalk,stalk+3,throat);

                float shade=Unit()*.29f+h*.32f+d.y*.20f+.34f*age;
                var cool=Color32.Lerp(Ink(0x85034c),Ink(0xff42bb),shade);
                var warm=Color32.Lerp(Ink(0xa70446),Ink(0xff717c),shade);
                var rose=Color32.Lerp(cool,warm,.08f+warmth*.68f);
                rose.a=(byte)(142+113*h); // skylight available to the outer sprays
                float turn=Unit()*6.283185f;
                for(int k=0;k<3;k++)
                {
                    float phase=turn+k*2.094395f+.1f*(k-1)*(1-age);
                    var spoke=side*Mathf.Cos(phase)+axis*Mathf.Sin(phase);
                    var across=Vector3.Cross(facing,spoke);
                    float lift=.31f+1.09f*(1-age)+.51f*Unit();
                    var dir=(spoke+facing*lift).normalized;
                    var normal=(Vector3.Cross(dir,across)+facing*.42f+d*.18f).normalized;
                    var pigment=Color32.Lerp(rose,Ink(0xffb4cd),Unit()*.21f);
                    float len=size*(.85f+.15f*Unit());
                    petalRoots[k]=vertexCount;
                    Bract(throat,dir,across,normal,len,pigment,travel);
                    petalTips[k]=vertexCount-1;
                    if(len>.035f)
                    {
                        float stage=age-.29f*k;
                        Floret(throat,facing,spoke,across,len,travel,stage);
                    }
                }
                MergeHead(throat,facing,rose);
            }
            if(slot!=0)slot--;
        }

        // Use a central crease instead of a planar diamond. Each lobe has a
        // broad shoulder, a rolled lip and a tapered point. Normals blend
        // into the parent spray so the whole cluster lights as a volume.
        void Blade(Vector3 start,Vector3 dir,Vector3 side,Vector3 normal,float length,
                          Color32 pigment,float travel,bool basal=false)
        {
            const float kind=1;
            int first=vertexCount;
            // The oriented side follows the spray, independent of the
            // art-directed lighting normal. Let the distal third droop.
            var fold=Vector3.Cross(dir,side).normalized;
            side=Vector3.Cross(fold,dir);
            // Reserve part of the existing clearance for a short petiole.
            if(length>.066f)
            {
                var petioleEnd=start+(dir*.135f+fold*.027f)*length;
                var w=side*(length*.016f);
                int stem=Vertex(start,normal,Ink(0x4d6921),0,0,travel*.34f);
                Vertex(petioleEnd-w,normal,Ink(0x82a739),0,0,travel*.34f);
                Vertex(petioleEnd+w,normal,Ink(0x82a739),0,0,travel*.34f);
                Face(stem,stem+1,stem+2);
                start=petioleEnd;
                length*=.86f;
            }
            var span=side*(length*.285f);
            var ridge=start+(dir*.49f+fold*.145f)*length;
            var shoulder=start+(dir*.33f+fold*.125f)*length;
            var lip=start+(dir*.644f+fold*.096f)*length;
            var end=start+(dir*.96f-fold*.18f+side*(.075f*dir.y))*length;
            var root=Ink(0x315925);
            var tip=Color32.Lerp(pigment,Ink(0xb8d752),.22f);
            var left=(normal-side*.31f).normalized;var right=(normal+side*.31f).normalized;
            var tipNormal=(normal+dir*.61f).normalized;
            int a=Vertex(start,(normal-dir*.49f).normalized,root,0,0,travel*.34f,kind);
            // Small leaves are below the scale at which a second fold reads.
            if(length<.048f)
            {
                Vertex(ridge-span,left,pigment,-1,.49f,travel*.76f,kind);
                Vertex(ridge+span,right,pigment,1,.49f,travel*.76f,kind);
                Vertex(end,tipNormal,tip,0,1,travel,kind);
                Face(a,a+1,a+3);Face(a,a+3,a+2);
                MergeBlade(first,a,start,dir,span,end,normal,pigment,length,basal);
                return;
            }
            Vertex(shoulder-span*.96f,left,pigment,-1,.33f,travel*.72f,kind);
            Vertex(shoulder+span,right,pigment,1,.33f,travel*.72f,kind);
            Vertex(ridge+fold*(length*.047f),normal,pigment,0,.49f,travel*.76f,kind);
            Vertex(lip-span*.88f,(left+dir*.31f).normalized,pigment,-.88f,.644f,travel*.96f,kind);
            Vertex(lip+span*.81f,(right+dir*.31f).normalized,pigment,.81f,.644f,travel*.96f,kind);
            Vertex(end,tipNormal,tip,0,1,travel,kind);
            Face(a,a+1,a+3);Face(a,a+3,a+2);
            Face(a+1,a+4,a+3);Face(a+3,a+5,a+2);
            Face(a+4,a+6,a+3);Face(a+3,a+6,a+5);
            MergeBlade(first,a,start,dir,span,end,normal,pigment,length,basal);
        }

        // A dark, slender tube rises along each bract. A closed bud
        // and an open cream-coloured mouth share the same narrow base.
        void Floret(Vector3 p,Vector3 n,Vector3 spoke,Vector3 across,float size,float flex,float stage)
        {
            float age=Mathf.Clamp01(stage+.37f);
            var axis=(n+spoke*(.21f+.23f*age)).normalized;
            var tip=p+axis*(size*(.36f+.26f*age));
            var x=Vector3.Cross(across,axis);
            float radius=size*.034f;
            var dye=Color32.Lerp(Ink(0x6b1640),Ink(0xa93e55),age);
            // Fine tubes taper into the throat. Drop the tube at distance,
            // retaining a tiny cream pentagon only for open flowers.
            void Tri(List<int> indices,int i,int j,int k)
            {
                indices.Add(i);indices.Add(j);indices.Add(k);
            }
            int a=Vertex(p,n,Ink(0x702445),0,0,flex*.68f,3);
            Vertex(tip+x*radius,axis,dye,0,0,flex*.88f,3);
            Vertex(tip+(across*.87f-x*.5f)*radius,axis,dye,0,0,flex*.88f,3);
            Vertex(tip-(across*.87f+x*.5f)*radius,axis,dye,0,0,flex*.88f,3);
            Tri(fine,a,a+1,a+2);Tri(fine,a,a+2,a+3);Tri(fine,a,a+3,a+1);
            Tri(medium,a,a+1,a+2);Tri(medium,a,a+2,a+3);Tri(medium,a,a+3,a+1);
            for(int i=a;i<a+4;i++)vertices[i].collapse=new Vector4(tip.x,tip.y,tip.z,-2);
            if(stage<.33f)
            {
                Tri(fine,a+1,a+2,a+3);
                Tri(medium,a+1,a+2,a+3);
                return;
            }
            var center=tip+axis*(size*.008f);
            int hub=Vertex(center,axis,Ink(0xc4832e),0,0,flex*.88f,3);
            float opening=Mathf.Lerp(.52f,1,Mathf.InverseLerp(.33f,.64f,stage));
            for(int j=0;j<10;j++)
            {
                float angle=.62831853f*j;
                var v=x*Mathf.Cos(angle)+across*Mathf.Sin(angle);
                bool peak=(j&1)==0;
                var lip=v*((peak?.099f:.078f)*opening)+axis*(peak?.046f:.033f);
                Vertex(center+lip*size,(axis+.42f*v).normalized,Ink(peak?0xfffdeb:0xffebac),0,1,flex*.88f,3);
                if(!peak)
                {
                    var neighbor=vertices[vertexCount-2].position;
                    vertices[vertexCount-1].collapse=new Vector4(neighbor.x,neighbor.y,neighbor.z,-1);
                }
                Tri(fine,hub,hub+1+j,hub+1+(j+1)%10);
                if(peak)Tri(medium,hub,hub+1+j,hub+1+(j+2)%10);
            }
            Tri(coarse,hub+1,hub+3,hub+5);
            Tri(coarse,hub+1,hub+5,hub+7);
            Tri(coarse,hub+1,hub+7,hub+9);
            // The open mouth settles into its pentagon before contracting.
            var flat=center+axis*(size*.046f);
            var mouthNormal=EncodeNormal(axis);
            Merge(hub,flat,mouthNormal,Ink(0xffedbb));
            for(int i=hub+1;i<vertexCount;i+=2)
                Merge(i,flat,mouthNormal,Ink(0xffedbb));
        }
        // This index range lives in the woody mesh, which already follows
        // every joint. No distant geometry is generated on camera movement.
        readonly List<int> distant=new();
        void DistantFace(int a,int b,int c)
        {
            distant.Add(a);distant.Add(b);distant.Add(c);
        }

        // Final geometry is the endpoint of the existing triangles. Keep the
        // triangle in pot space so unchanged tiles can contribute to one draw
        // even after clipping renumbers the joints and animation slots.
        internal struct Facet
        {
            internal Vector3 a,b,c;
            internal Color32 normal,color;
            internal int kind;
            internal Facet(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Color32 color,int kind)
            {
                this.a=a;this.b=b;this.c=c;this.color=color;this.kind=kind;
                normal=EncodeNormal(n);
            }
        }
        static Color32 EncodeNormal(Vector3 n)=>new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
        readonly List<Facet> facets=new();
        void Merge(int index,Vector3 p,Color32 normal,Color32 color)
        {
            ref var v=ref vertices[index];
            // w still holds the near petal bend. Only the two poles and
            // central row survive the preceding folds, freeing their xyz.
            v.collapse=new Vector4(p.x,p.y,p.z,v.collapse.w);
            v.endNormal=normal;
            v.endColor=color;
        }
        // Two barycentric weights in twelfths, packed into the spare
        // normal byte. This represents corners, midpoints and centre exactly.
        const int CornerA=12,CornerB=12*16,CornerC=0,Centroid=(CornerA+CornerB+CornerC)/3;
        static readonly int[] cornersUV={CornerA,CornerB,CornerC};
        void Merge(int index,Vector3 p,in Facet face,int uv=Centroid)
        {
            var normal=face.normal;
            normal.a=(byte)(uv+1);
            Merge(index,p,normal,face.color);
        }
        void Pinch(int begin,int end,Vector3 p)
        {
            for(int i=begin;i<end;i++)Merge(i,p,EncodeNormal(vertices[i].normal),vertices[i].color);
        }

        void AppendFacet(in Facet f,int joint)
        {
            slot=joint==0?0:joint+f.kind-1;
            var n=new Vector3(f.normal.r,f.normal.g,f.normal.b)*(2f/255)-Vector3.one;
            int a=Vertex(f.a,n,f.color,0,0,0,f.kind);
            Vertex(f.b,n,f.color,0,0,0,f.kind);
            Vertex(f.c,n,f.color,0,0,0,f.kind);
            Merge(a,f.a,f,CornerA);Merge(a+1,f.b,f,CornerB);Merge(a+2,f.c,f,CornerC);
            DistantFace(a,a+1,a+2);
        }

        void AppendFacets(List<Spray> group,Spray[] cached)
        {
            for(int i=0;i<group.Count;i++)
                foreach(var face in cached[i].facets)AppendFacet(face,group[i].slot);
        }

        // Fold both margins onto one tapered leaf. The two shoulders and
        // tip survive. All other triangles become coplanar or degenerate.
        void MergeBlade(int first,int root,Vector3 start,Vector3 dir,Vector3 span,
                        Vector3 end,Vector3 n,Color32 color,float length,bool basal)
        {
            var basePoint=start+dir*(length*.105f);
            var face=new Facet(basePoint-span*1.32f,basePoint+span*1.32f,end,n,color,1);
            Pinch(first,root,start);
            const int baseUV=(CornerA+CornerB)/2;
            Merge(root,basePoint,face,baseUV);
            Merge(root+1,face.a,face,CornerA);Merge(root+2,face.b,face,CornerB);
            if(vertexCount-root==7)
            {
                Merge(root+3,basePoint,face,baseUV);
                Merge(root+4,face.a,face,CornerA);Merge(root+5,face.b,face,CornerB);
            }
            Merge(vertexCount-1,end,face,CornerC);
            if(basal)AppendFacet(face,slot);
            else facets.Add(face);
        }

        // Share edges between the three bracts. Their six folded halves
        // tile exactly one face with a common centre and three outer tips.
        readonly int[] petalRoots=new int[3],petalTips=new int[3];
        readonly Vector3[] corners=new Vector3[3];
        void MergeHead(Vector3 throat,Vector3 facing,Color32 rose)
        {
            // Estimate coverage from the two diagonals of each folded
            // bract. Blend face-on and oblique area so a tightly closed
            // bud does not flatten into a full-size open flower.
            float area2=0,height=0;
            for(int k=0;k<3;k++)
            {
                int rib=(petalRoots[k]+petalTips[k])/2;
                var tip=vertices[petalTips[k]].position-throat;
                var span=vertices[rib+1].position-vertices[rib-1].position;
                var area=Vector3.Cross(tip,span);
                area2+=.5f*(area.magnitude+Mathf.Abs(Vector3.Dot(area,facing)));
                height+=Vector3.Dot(vertices[rib].position-throat,facing);
                corners[k]=Vector3.ProjectOnPlane(tip,facing);
            }
            float triangle2=Vector3.Cross(corners[1]-corners[0],corners[2]-corners[0]).magnitude;
            float scale=Mathf.Sqrt(area2/Mathf.Max(triangle2,1e-9f));
            var center=throat+facing*(height/3);
            for(int k=0;k<3;k++)corners[k]=center+corners[k]*scale;
            var face=new Facet(corners[0],corners[1],corners[2],facing,rose,2);
            facets.Add(face);
            center=(face.a+face.b+face.c)/3;
            for(int k=0;k<3;k++)
            {
                int root=petalRoots[k],tip=petalTips[k],rib=(root+tip)/2;
                var outer=corners[k];
                Merge(root,center,face);
                int left=(k+2)%3,right=(k+1)%3;
                Merge(rib-1,(corners[left]+outer)*.5f,face,(cornersUV[left]+cornersUV[k])/2);
                Merge(rib,outer,face,cornersUV[k]);
                Merge(rib+1,(outer+corners[right])*.5f,face,(cornersUV[right]+cornersUV[k])/2);
                Merge(tip,outer,face,cornersUV[k]);
            }
        }

        // Collapse intervening cross-sections to the end of the span.
        // Reuse actual ring indices for the final double-sided strip.
        void FlattenRing(Ring ring,Vector3 center,Vector3 width,Vector3 normal,Color32 bark)
        {
            var encoded=EncodeNormal(normal);
            for(int i=0;i<ring.sides;i++)
                Merge(ring.first+i,center+(i<ring.sides/2?width:-width),encoded,bark);
        }
        // One vertex stream and one draw. Different index ranges select rows
        // of the same petal. All buffers below are scratch space for Render.
        readonly List<int> fine=new(),medium=new(),coarse=new(),packed=new();
        readonly List<ushort> narrow=new();
        internal Bounds Flowers=>flowers;
        internal bool HasPetals=>hasPetals;
        bool hasPetals;
        Bounds flowers;

        void BeginPetals()
        {
            narrow.Clear();fine.Clear();medium.Clear();coarse.Clear();packed.Clear();distant.Clear();
            hasPetals=false;
        }

        // The two poles and the widest rib are permanent. Each extra rib
        // slides into the corresponding three vertices of an adjacent rib.
        // Numbering is in eighths, independent of the maximum detail of a bud.
        void Bract(Vector3 start,Vector3 dir,Vector3 side,Vector3 normal,float length,Color32 pigment,float travel)
        {
            if(!hasPetals){flowers=new Bounds(start,Vector3.zero);hasPetals=true;}
            flowers.Encapsulate(start);
            int stride=length<.023f?4:length<.052f?2:1;
            var fold=Vector3.Cross(dir,side);
            if(Vector3.Dot(fold,normal)<0)fold=-fold;
            var left=(normal+side*.31f).normalized;
            var right=(normal-side*.31f).normalized;
            float twist=Vector3.Dot(side,new Vector3(.095f,-.093f,.061f));
            // A steep throat opens into a spreading shoulder, then the lip
            // turns away from the flower axis. Vary the arch without new RNG.
            float arch=.142f+twist*.29f;
            const float curl=.086f;
            // Broad shoulders low on the bract and a drawn-out apex. A
            // shallow valley at the vein gives the two paper wings a fold.
            float breadth=.403f+.31f*twist;
            // All rows on one margin need the same correction, including
            // the ones sliding onto a surviving row. Store the half-span
            // in 2 mm steps and the starting level in the old +/-1 field.
            int Span(float x)=>Mathf.Clamp(Mathf.RoundToInt(x*500),-63,63)+63;
            var halfSpan=side*(length*breadth);
            int margin=Span(halfSpan.x)|(Span(halfSpan.y)<<7)|(Span(halfSpan.z)<<14)|((stride/2)<<21);
            int root=Vertex(start,normal,pigment,0,0,travel,2);
            for(int k=stride;k<8;k+=stride)
            {
                float t=k*.125f;
                float arc=4*t*(1-t);
                float width=length*breadth*Mathf.Sqrt(arc)*(1.19f-.39f*t)*(1-.23f*t*t*t);
                var rib=start+length*(dir*(.97f*t)+side*(twist*(arc*.43f+.32f*t))+fold*(arch*arc-curl*t*t*t));
                float wave=(k%3-1)*.027f;
                var roll=fold*(length*arc*(.135f-.10f*t+wave));
                var skew=fold*(length*arc*(twist*(2*t-1)+wave*.84f));
                // Let the highlights follow the turned margins; the packed
                // bend axis still controls the lengthwise arch at every LOD.
                var bent=dir*(twist*(.7f-1.4f*t));
                Vertex(rib-side*width+roll-skew,(left+bent).normalized,pigment,-margin,t,travel,2);
                Vertex(rib,normal,pigment,0,t,travel,2);
                Vertex(rib+side*(width*(.93f+twist*.47f))+roll+skew,(right-bent).normalized,pigment,margin,t,travel,2);
            }
            int tip=Vertex(start+length*(dir*.97f-fold*curl+side*(twist*.32f)),normal,pigment,0,1,travel,2);
            flowers.Encapsulate(vertices[tip].position);

            // UV1.xyz is the surviving position. The integer part of |w|
            // stores the bend axis (3 x 7 bits) and arch (1 bit). Quarter
            // steps in the fraction remain exact in a 32-bit float.
            int Pack(float x)=>Mathf.RoundToInt(x*63)+63;
            int axis=Pack(dir.x)|(Pack(dir.y)<<7)|(Pack(dir.z)<<14)|(arch>.142f?1<<21:0);
            var fixedRib=new Vector4(0,0,0,axis);
            vertices[root].collapse=fixedRib;
            for(int k=stride;k<8;k+=stride)
            {
                int target=k==1?2:k==7?6:4;
                int index=root+1+3*(target/stride-1);
                float code=k==4?axis:(axis+target*.125f)*((k&1)==1?-1:1);
                for(int j=0;j<3;j++)
                {
                    var point=vertices[index+j].position;
                    vertices[root+1+3*(k/stride-1)+j].collapse=new Vector4(point.x,point.y,point.z,code);
                }
            }
            vertices[tip].collapse=fixedRib;
            Strip(fine,root,tip,1);
            Strip(medium,root,tip,Mathf.Max(1,2/stride));
            Strip(coarse,root,tip,4/stride);
        }

        static void Strip(List<int> list,int root,int tip,int step)
        {
            int a=root+1+(step-1)*3;
            list.Add(root);list.Add(a);list.Add(a+1);
            list.Add(root);list.Add(a+1);list.Add(a+2);
            for(int b=a+step*3;b<tip;b+=step*3)
            {
                for(int j=0;j<2;j++)
                {
                    list.Add(a+j);list.Add(b+j);list.Add(a+j+1);
                    list.Add(a+j+1);list.Add(b+j);list.Add(b+j+1);
                }
                a=b;
            }
            list.Add(a);list.Add(tip);list.Add(a+1);
            list.Add(a+1);list.Add(tip);list.Add(a+2);
        }

        void PackLevels()
        {
            packed.AddRange(fine);packed.AddRange(triangles);
            if(hasPetals)
            {
                // Adjacent levels share the unchanged scaffold.
                packed.AddRange(medium);packed.AddRange(triangles);packed.AddRange(coarse);
            }
            else packed.AddRange(distant);
            if(vertexCount<65535)
                foreach(int index in packed)narrow.Add((ushort)index);
        }

        internal void Upload(Mesh mesh,SubMeshDescriptor[] levels)
        {
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            mesh.SetVertexBufferParams(vertexCount,layout);
            mesh.SetVertexBufferData(vertices,0,0,vertexCount,0,flags);
            mesh.SetIndexBufferParams(packed.Count,vertexCount<65535?IndexFormat.UInt16:IndexFormat.UInt32);
            if(vertexCount<65535)mesh.SetIndexBufferData(narrow,0,0,narrow.Count,flags);
            else mesh.SetIndexBufferData(packed,0,0,packed.Count,flags);
            mesh.subMeshCount=1;
            mesh.bounds=bounds;
            SubMeshDescriptor Level(int start,int count)=>new SubMeshDescriptor(start,count+triangles.Count)
                {bounds=this.bounds,vertexCount=this.vertexCount};
            levels[0]=Level(0,fine.Count);
            levels[2]=default;
            if(distant.Count>0)
            {
                levels[2]=new SubMeshDescriptor(triangles.Count,distant.Count)
                    {bounds=bounds,vertexCount=vertexCount};
            }
            if(!hasPetals)return;
            levels[1]=Level(fine.Count,medium.Count);
            levels[2]=Level(fine.Count+triangles.Count+medium.Count,coarse.Count);
        }
        // Derived only on mesh rebuild. Parents precede their children in the save,
        // including separate subtrees left attached to the wall by the shears.
        struct Joint
        {
            public float load, radius;
            public int leader;
            public bool canLift;
            public Vector3 center, tangent;
            public Ring end;
        }
        struct Ring
        {
            public int first, sides;
            public Vector3 axis;
        }
        Joint[] wood;
        readonly Vector3[] curve=new Vector3[5];
        readonly float[] widths=new float[5];
        const float StemClearance=.016f; // radius already swept by VineGrowth

        void PrepareStems(List<Sample> tree)
        {
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                wood[i]=new Joint { leader=-1, center=s.point, canLift=s.parent>=0 && s.foliage>0 };
            }
            // Pipe-model approximation. A long shoot and a leafy fork both
            // contribute, even when the brush has thinned the last segment.
            for(int i=tree.Count-1;i>=0;i--)
            {
                var s=tree[i];
                if(s.parent<0)continue;
                ref var node=ref wood[i];
                ref var parent=ref wood[s.parent];
                var p=tree[s.parent];
                node.load+=Mathf.Clamp((s.point-p.point).magnitude,.03f,.35f)
                           +s.Strength*(s.foliage>0?.78f:.12f);
                parent.load+=node.load;
                if(parent.leader<0 || node.load>wood[parent.leader].load)parent.leader=i;
                if(s.foliage==0 || Vector3.Dot(s.normal,p.normal)<.93f)parent.canLift=false;
            }
            bool atPot=(tree[0].point-ClimbingVine.Bud).sqrMagnitude<=.0001f;
            // The seed's own normal is arbitrary. Its only outgoing branch
            // supplies the checked free space above the lip of the pot.
            if(atPot && children[0]==1)wood[0].canLift=tree[wood[0].leader].foliage>0;
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                ref var j=ref wood[i];
                float radius=.0023f+.00285f*Mathf.Sqrt(j.load/(1+j.load/106f));
                if(j.leader<0)radius*=.48f;
                if(children[i]>1)radius*=1.04f;
                if(s.parent>=0)radius=Mathf.Min(radius,wood[s.parent].radius*1.045f);
                // Only move out into a saved crown when all incident surfaces
                // agree. At corners the original swept stem is the safe bound.
                if(j.canLift && radius>.012f)
                {
                    float lift=Mathf.Min(.042f,radius*1.25f);
                    var outward=i==0?tree[j.leader].normal:s.normal;
                    j.center+=outward.normalized*lift;
                    radius=Mathf.Min(radius,.005f+lift*.80f);
                }
                else radius=Mathf.Min(radius,StemClearance);
                j.radius=radius;
            }
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                ref var j=ref wood[i];
                var incoming=s.parent>=0?(j.center-wood[s.parent].center).normalized:Vector3.zero;
                var outgoing=j.leader>=0?(wood[j.leader].center-j.center).normalized:Vector3.zero;
                j.tangent=(incoming+outgoing).normalized;
                if(j.tangent.sqrMagnitude<.5f)j.tangent=s.parent>=0?incoming:outgoing;
            }
            if(atPot && wood[0].radius>StemClearance)
            {
                // A mature plant grows a continuous foot around the baked seedling.
                ref var root=ref wood[0];
                var soil=ClimbingVine.Bud-Vector3.up*.145f;
                var bottom=Section(soil,Vector3.up,Vector3.right,root.radius*1.32f);
                var waist=Section(Vector3.Lerp(soil,root.center,.54f),Vector3.up,Vector3.right,root.radius*1.04f);
                root.tangent=(Vector3.up+root.tangent).normalized;
                root.end=Section(root.center,root.tangent,waist.axis,root.radius);
                Join(bottom,waist);Join(waist,root.end);
            }
            else if(!atPot)
            {
                Vector3 p=tree[0].point;
                var bottom=Section(p-Vector3.up*.15f,Vector3.up,Vector3.right,.016f);
                Join(bottom,Section(p,Vector3.up,Vector3.right,wood[0].radius));
            }
        }

        // Clamp the entire ring, not just the centreline. The original stem
        // capsule overlaps the outward crown capsule at each support sample.
        static Vector3 Fit(Vector3 delta,Vector3 n,float capacity,float radius)
        {
            var narrow=Vector3.ClampMagnitude(delta,Mathf.Max(0,StemClearance-radius));
            if(capacity<=0)return narrow;
            var c=n*capacity;
            var lifted=c+Vector3.ClampMagnitude(delta-c,capacity+.004f-radius);
            return radius<=StemClearance && (narrow-delta).sqrMagnitude<(lifted-delta).sqrMagnitude?narrow:lifted;
        }

        Vector3 OnStem(int spans,float u)
        {
            float f=u*spans;
            int k=Mathf.Min((int)f,spans-1);
            return Vector3.LerpUnclamped(curve[k],curve[k+1],f-k);
        }

        int Sweep(List<Sample> tree,int i,int parentSlot,int branchSlot)
        {
            var s=tree[i];
            ref var from=ref wood[s.parent];
            ref var to=ref wood[i];
            var a=from.center;var b=to.center;
            var dir=(b-a).normalized;
            float length=(b-a).magnitude;
            bool continuing=from.leader==i && from.end.sides!=0;
            var start=continuing?from.tangent:(dir+from.tangent*.38f).normalized;
            float r0=continuing?from.radius:Mathf.Min(from.radius,to.radius*1.32f+.0014f);
            float r1=to.radius;
            float bend=1-Mathf.Min(Vector3.Dot(start,dir),Vector3.Dot(to.tangent,dir));
            bool woody=Mathf.Max(r0,r1)>.012f;
            int spans=length<.066f?1:woody && bend>.13f?4:bend>.12f?3:woody || bend>.025f?2:1;
            curve[0]=a;curve[spans]=b;
            widths[0]=r0;widths[spans]=r1;
            var n=s.normal.normalized;
            float room=ClimbingVine.Reach(s.foliage);
            var side=Vector3.Cross(n,dir).normalized;
            // A slow sideways wander breaks up ruler-straight runs without
            // consuming any of the random sequence used for flowers.
            float drift=Mathf.Sin(b.x*6.7f+b.y*4.3f-b.z*5.8f)*Mathf.Min(length*.065f,.017f);
            float handle=length*.42f;
            for(int j=1;j<spans;j++)
            {
                float u=j/(float)spans,v=1-u;
                float belly=4*u*v;
                float r=Mathf.LerpUnclamped(r0,r1,u)*(1-.045f*belly);
                var rest=Vector3.LerpUnclamped(tree[s.parent].point,s.point,u);
                var point=Vector3.LerpUnclamped(a,b,u*u*(3-2*u))+
                          (start*v-to.tangent*u)*(3*u*v*handle)+side*(drift*belly);
                widths[j]=r;
                curve[j]=rest+Fit(point-rest,n,room,r);
            }
            slot=parentSlot;
            var ring=continuing?from.end:Section(a,start,Side(start),r0);
            var first=ring;
            var across=side.sqrMagnitude>.5f?side:ring.axis;
            if(Vector3.Dot(across,ring.axis)<0)across=-across;
            if(!continuing || vertices[ring.first].endNormal.a==0)
                FlattenRing(ring,a,across*r0,n,vertices[ring.first].color);
            slot=branchSlot;
            for(int j=1;j<=spans;j++)
            {
                var tangent=j==spans?to.tangent:(curve[j+1]-curve[j-1]).normalized;
                var next=Section(curve[j],tangent,ring.axis,widths[j]);
                FlattenRing(next,b,across*r1,n,vertices[next.first].color);
                Join(ring,next);
                ring=next;
            }
            to.end=ring;
            DistantFace(first.first,first.first+first.sides/2,ring.first);
            DistantFace(ring.first,first.first+first.sides/2,ring.first+ring.sides/2);
            if(to.leader<0)
                for(int j=2;j<ring.sides;j++)Face(ring.first,ring.first+j-1,ring.first+j);
            return spans;
        }

        static readonly Vector2[][] rings={null,null,null,UnitRing(3),UnitRing(4),null,UnitRing(6)};
        static Vector2[] UnitRing(int sides)
        {
            var result=new Vector2[sides];
            for(int k=0;k<sides;k++)
            {
                float t=k*6.2831853f/sides;
                result[k]=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
            }
            return result;
        }

        // Project the previous ring axis onto the new cross-section to avoid
        // abrupt twists. Only the older, thicker branches need extra sides.
        Ring Section(Vector3 p,Vector3 tangent,Vector3 axis,float radius)
        {
            if(tangent.sqrMagnitude<.5f)tangent=Vector3.up;
            var x=Vector3.ProjectOnPlane(axis,tangent);
            x=x.sqrMagnitude<.001f?Side(tangent):x.normalized;
            var y=Vector3.Cross(tangent,x);
            int sides=radius>.016f?6:radius>.005f?4:3;
            int first=vertexCount;
            var bark=Color32.Lerp(Ink(0x839333),Ink(0x834934),Mathf.InverseLerp(.002f,.008f,radius));
            bark=Color32.Lerp(bark,Ink(0x553324),Mathf.InverseLerp(.008f,.032f,radius));
            var unit=rings[sides];
            var ridge=Color32.Lerp(bark,Ink(0xd79a63),.16f);
            for(int k=0;k<sides;k++)
            {
                var radial=x*unit[k].x+y*unit[k].y;
                var tone=k%3==0?ridge:bark;
                Vertex(p+radial*radius,radial,tone);
            }
            return new Ring{first=first,sides=sides,axis=x};
        }

        // Stitch unlike resolutions without duplicating the ring at each joint.
        void Join(Ring a,Ring b)
        {
            int i=0,j=0;
            while(i<a.sides || j<b.sides)
            {
                int u=a.first+i%a.sides,v=b.first+j%b.sides;
                if((i+1)*b.sides<=(j+1)*a.sides)
                    Face(u,a.first+(++i)%a.sides,v);
                else Face(u,b.first+(++j)%b.sides,v);
            }
        }
        // A cut can renumber the entire sample list. Compare the actual inputs
        // to a spray instead of array indices or transient animation slots.
        internal struct Spray
        {
            public Vector3 a,b,n,bow;
            public int steps,slot;
            public uint random;
            public float capacity,reach,bloom;
            public Facet[] facets;

            public Vector3 Center(int j,out float u,out float r)
            {
                u=(j+.58f)/steps;
                var offset=bow*(1-Mathf.Abs(2*u-1));
                r=offset==Vector3.zero?reach:Mathf.Min(reach,capacity-offset.magnitude);
                return Vector3.Lerp(a,b,u)+offset+n*r;
            }

            public bool SameShape(in Spray other)=>
                a.Equals(other.a) && b.Equals(other.b) && n.Equals(other.n) && bow.Equals(other.bow)
                && steps==other.steps && random==other.random && capacity==other.capacity
                && reach==other.reach && bloom==other.bloom;
        }

        readonly Dictionary<Vector3Int,List<Spray>> groups=new();
        readonly Stack<List<Spray>> lists=new();
        readonly List<VineGeometry> buffers=new();
        internal readonly Dictionary<Vector3Int,VineGeometry> changed=new();
        internal Dictionary<Vector3Int,Spray[]> result;

        void BeginTiles()
        {
            foreach(var group in groups.Values){group.Clear();lists.Push(group);}
            groups.Clear();
            changed.Clear();
            result=new();
        }

        void QueueSpray(Spray spray)
        {
            // Pot-local grid. Moving a plant doesn't change the batching.
            var key=Vector3Int.RoundToInt((spray.a+spray.b)*(.5f/1.25f));
            if(!groups.TryGetValue(key,out var group))
                groups.Add(key,group=lists.Count>0?lists.Pop():new List<Spray>());
            group.Add(spray);
        }

        static bool Matches(List<Spray> group,Spray[] prior)
        {
            if(group.Count!=prior.Length)return false;
            for(int i=0;i<prior.Length;i++)
                if(!group[i].SameShape(prior[i]))return false;
            return true;
        }

        void BuildTiles(Dictionary<Vector3Int,Spray[]> previous,CancellationToken token)
        {
            foreach(var entry in groups)
            {
                var key=entry.Key;
                var group=entry.Value;
                if(previous!=null && previous.TryGetValue(key,out var prior) && Matches(group,prior))
                {
                    result.Add(key,prior);
                    AppendFacets(group,prior);
                    continue;
                }

                int index=changed.Count;
                if(index==buffers.Count)buffers.Add(new VineGeometry());
                var tile=buffers[index];
                tile.species=species;
                tile.ResetBuffers();
                var cached=group.ToArray();
                for(int i=0;i<cached.Length;i++)
                {
                    token.ThrowIfCancellationRequested();
                    tile.facets.Clear();
                    tile.GenerateSpray(cached[i]);
                    cached[i].facets=tile.facets.ToArray();
                }
                AppendFacets(group,cached);
                tile.PackLevels();
                tile.bounds.Expand(.04f);
                changed.Add(key,tile);
                result.Add(key,cached);
            }
        }
        internal bool Empty=>vertexCount==0;
    }
}
