using System.Collections.Generic;
using System.Threading.Tasks;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // All distances in house metres. Only the render mesh gets the relief.
    internal sealed class WallCladding
    {
        readonly PlanarSurfaceMeshBuilder.Buffers mesh=new();
        Vector3 across,up,normal,origin;
        Paths64 outline;
        Vector2 min,max;
        readonly int pattern;
        WallCladding(int pattern){this.pattern=pattern;}

        public static int Pattern(Material finish)=>finish && finish.shader.name=="PearlTide/Coral Bay/Island Siding"
            ? Mathf.RoundToInt(finish.GetFloat("_Pattern")) : -1;

        // Editable blocks use scaled unit boxes. Lay out in metres and replace only the outer cap.
        readonly Paths64 previewJoins=new();
        static readonly System.Threading.SemaphoreSlim workers=new(2);
        static int uploadedFrame=-1;
        public static async void Schedule(System.Func<bool> valid,System.Func<PlanarSurfaceMeshBuilder.Buffers> prepare,
            string label,System.Action<Mesh> apply)
            =>await Generate(valid,prepare,label,apply);
        internal static async Task Generate(System.Func<bool> valid,System.Func<PlanarSurfaceMeshBuilder.Buffers> prepare,
            string label,System.Action<Mesh> apply)
        {
            try
            {
                await Awaitable.NextFrameAsync();
                if(!valid())return;
                await workers.WaitAsync();
                PlanarSurfaceMeshBuilder.Buffers buffers;
                try
                {
                    if(!valid())return;
                    buffers=await PearlTide.Simulation.PlayerWork.Run(prepare);
                }
                finally {workers.Release();}
                if(buffers==null)return;
                while(valid() && uploadedFrame==Time.frameCount)await Awaitable.NextFrameAsync();
                if(!valid())return;
                uploadedFrame=Time.frameCount;
                apply(buffers.Upload(label));
            }
            catch(System.Exception error){Debug.LogException(error);}
        }

        public static System.Func<PlanarSurfaceMeshBuilder.Buffers> Preview(Mesh source,Vector3 scale,Vector3 outward,int pattern,Transform wall,List<(Vector4 bounds,bool joined)> returns)
        {
            var builder=new WallCladding(pattern);
            if(returns!=null)foreach(var (cut,joined) in returns)
                (joined?builder.previewJoins:builder.previewPosts).Add(GeometryMath.Rectangle(cut.x,cut.y,cut.z,cut.w));
            var data=builder.mesh;
            var metric=Matrix4x4.Scale(scale);
            var local=metric.inverse;
            var bounds=source.bounds;
            var plane=new PlaneData(metric.MultiplyPoint3x4(bounds.center+Vector3.Scale(outward,bounds.extents)),
                Vector3.Cross(Vector3.up,outward),Vector3.up,outward);
            var caps=new Paths64();
            var vertices=source.vertices;
            var triangles=source.triangles;
            var normals=source.normals;var uv=source.uv;
            builder.normal=outward;builder.across=plane.AxisU;builder.origin=plane.Origin;
            float extent=Vector3.Dot(metric.MultiplyVector(bounds.extents),plane.AxisU);
            builder.min=new Vector2(-Mathf.Abs(extent),bounds.min.y*scale.y);
            builder.max=new Vector2(Mathf.Abs(extent),bounds.max.y*scale.y);
            builder.PreviewCorners(wall,builder.previewPosts);
            return Prepare;
            PlanarSurfaceMeshBuilder.Buffers Prepare()
            {
            Point64 Project(int index)=>GeometryMath.Point(plane.Project(metric.MultiplyPoint3x4(vertices[index])));
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized;
                if(Vector3.Dot(n,outward)>.9999f)caps.Add(new Path64{Project(a),Project(b),Project(c)});
                else {data.indices.Add(a);data.indices.Add(b);data.indices.Add(c);}
            }
            if(caps.Count==0)return null;
            data.vertices.AddRange(vertices);data.normals.AddRange(normals);data.uv.AddRange(uv);
            foreach(var v in vertices)data.colors.Add(Color.white);
            var region=new PolygonSet2D(Clipper.Union(caps,FillRule.NonZero));
            builder.Panel(new PlanarSurface(plane,region,"wall","preview",0,SurfaceKind.ExteriorWall),null);
            for(int i=vertices.Length;i<data.vertices.Count;i++)
            {
                data.vertices[i]=local.MultiplyPoint3x4(data.vertices[i]);
                data.normals[i]=metric.MultiplyVector(data.normals[i]).normalized;
            }
            return data;
            }
        }

        public static PlanarSurfaceMeshBuilder.Buffers Build(IReadOnlyList<PlanarSurface> faces,int pattern,CoreOccupancyData core)
        {
            var builder=new WallCladding(pattern);
            foreach(var face in faces)if(!face.Region.IsEmpty)builder.Panel(face,core);
            return builder.mesh;
        }

        static float Seed(int x,int y)
        {
            unchecked
            {
                uint v=(uint)(x*73856093 ^ y*19349663 ^ 197);
                v=(v^(v>>16))*0x7feb352d;
                v=(v^(v>>15))*0x846ca68b;
                return ((v^(v>>16))&65535)/65535f;
            }
        }

        void Panel(PlanarSurface face,CoreOccupancyData core)
        {
            normal=face.Plane.Normal;
            across=Vector3.Cross(Vector3.up,normal).normalized;
            if(across==Vector3.zero)across=Vector3.right;
            up=Vector3.Cross(normal,across);
            origin=normal*Vector3.Dot(face.Plane.Origin,normal);
            min=Vector2.positiveInfinity;max=Vector2.negativeInfinity;
            outline=Project(face,face.Region,true);
            // A recessed backing remains visible through joints, never through openings.
            Draw(outline,0,1,0,0,pattern==5?1.35f:.48f,0,Part.Backing);
            if(outline.Count==0 || Mathf.Abs(normal.y)>.98f)return;
            Trim(face,core);
            if(pattern==1)
            {
                for(int j=Mathf.FloorToInt(min.x/.43f);j<=Mathf.CeilToInt(max.x/.43f);j++)
                {
                    float x=j*.43f;
                    Board(x+.043f,x+.387f,min.y,max.y,.014f,.014f,Seed(j,1));
                    float seed=Seed(j,2);
                    Board(x-.034f,x+.034f,min.y,max.y,.052f,.052f,seed,1.08f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float edge=x+side*.034f;
                        Piece(GeometryMath.Rectangle(edge+Mathf.Min(0,side)*.009f,edge+Mathf.Max(0,side)*.009f,min.y,max.y),
                            min.y,max.y,.052f,.052f,seed,1.08f,-side,edge);
                    }
                }
            }
            else if(pattern==0)
            {
                for(int j=Mathf.FloorToInt(min.y/.29f);j<=Mathf.FloorToInt(max.y/.29f);j++)
                    Board(min.x,max.x,j*.29f,(j+1)*.29f,.047f,.009f,Seed(j,3));
            }
            else Courses();
        }

        Paths64 Project(PlanarSurface face,PolygonSet2D region,bool panel)
        {
            var paths=region.CopyPaths();
            foreach(var loop in paths)
            {
                // Openings wind opposite to the wall, so strips lie outside the glass.
                bool positive=(Clipper.Area(loop)>0)==panel;
                for(int i=0;i<loop.Count;i++)
                {
                    var p=face.Plane.Unproject(GeometryMath.Vector(loop[i]));
                    var q=new Vector2(Vector3.Dot(p,across),Vector3.Dot(p,up));
                    if(panel){min=Vector2.Min(min,q);max=Vector2.Max(max,q);}
                    loop[i]=GeometryMath.Point(q);
                }
                if((Clipper.Area(loop)>0)!=positive)loop.Reverse();
            }
            return paths;
        }

        readonly List<(float x,float low,float high,Vector3 tip)> miters=new();
        readonly Paths64 previewPosts=new();
        void Trim(PlanarSurface face,CoreOccupancyData core)
        {
            if(core!=null)miters.Clear();
            var strips=new Paths64();
            var endStrips=new Paths64();
            // Splitting the wall for per-room finishes creates artificial vertical edges.
            // Only real aperture edges need trim. CornerPosts uses the floor union.
            var edges=pattern<=3 && face.OpeningCuts!=null?Project(face,face.OpeningCuts,false):outline;
            if(pattern<=3)foreach(var loop in edges)for(int j=0;j<loop.Count;j++)
            {
                var a=GeometryMath.Vector(loop[j]);
                var b=GeometryMath.Vector(loop[(j+1)%loop.Count]);
                if(Mathf.Abs(a.x-b.x)>.0002f || Mathf.Abs(a.y-b.y)<.22f)continue;
                float x=a.x+Mathf.Sign(a.y-b.y)*.12f;
                bool atEnd=previewJoins.Count>0 && (Mathf.Abs(a.x-min.x)<JoinTolerance || Mathf.Abs(a.x-max.x)<JoinTolerance);
                (atEnd?endStrips:strips).Add(GeometryMath.Rectangle(Mathf.Min(a.x,x),Mathf.Max(a.x,x),Mathf.Min(a.y,b.y),Mathf.Max(a.y,b.y)));
            }
            var posts=core==null?previewPosts:new Paths64();
            if(core!=null && Mathf.Abs(normal.y)<.001f)
            {
                foreach(var floor in core.Floors)
                {
                    if(floor.FloorIndex!=face.FloorIndex)continue;
                    float low=Mathf.Max(min.y,floor.BottomY);
                    float high=face.GroupId.StartsWith("Gable")?max.y:Mathf.Min(max.y,floor.TopY);
                    if(high<=low)continue;
                    foreach(var boundary in floor.OuterBoundaries)
                        CornerPosts(boundary.Vertices,low,high,posts);
                }
            }
            if(previewJoins.Count>0)
            {
                posts=Clipper.Difference(posts,previewJoins,FillRule.NonZero);
                // A window jamb close to a joint is still a real edge.
                strips.AddRange(Clipper.Difference(endStrips,previewJoins,FillRule.NonZero));
            }
            if(posts.Count>0)
            {
                Draw(Clipper.Intersect(outline,posts,FillRule.NonZero),min.y,max.y,PostDepth,PostDepth,1.18f,.5f,Part.Post);
                outline=Clipper.Difference(outline,posts,FillRule.NonZero);
            }
            if(strips.Count==0)return;
            Draw(Clipper.Intersect(outline,strips,FillRule.NonZero),min.y,max.y,.068f,.068f,1.15f,.5f,Part.Trim);
            outline=Clipper.Difference(outline,strips,FillRule.NonZero);
        }

        const float PostDepth=.092f;
        const float JoinTolerance=.003f;
        // A preview has separate boxes, so find the intersections of their finite
        // outside faces before the finished floor boundary is available.
        public static void PreviewReturns(HouseVisualPart part,IReadOnlyList<HouseVisualPart> walls,List<(Vector4 bounds,bool joined)> cuts)
        {
            var wall=part.transform;
            var n=wall.TransformDirection(part.outwardNormal);
            var axis=Vector3.Cross(Vector3.up,n);
            var center=wall.TransformPoint(part.outwardNormal*.5f);
            float half=wall.TransformVector(Vector3.Cross(Vector3.up,part.outwardNormal)).magnitude*.5f;
            foreach(var other in walls)
            {
                if(!other || other.transform.parent==wall.parent)continue;
                var t=other.transform;
                var m=t.TransformDirection(other.outwardNormal);
                float dot=Vector3.Dot(axis,m);
                var delta=t.TransformPoint(other.outwardNormal*.5f)-center;
                float height=t.lossyScale.y*.5f;
                if(Mathf.Abs(delta.y)>=height+wall.lossyScale.y*.5f)continue;
                void Join(float edge)
                {
                    // Include the offset from the block axis to the outside
                    // face, plus the full width of a re-entrant corner return.
                    float padding=PostDepth+.16f+.1f;
                    cuts.Add((new Vector4(edge-padding,edge+padding,delta.y-height-.04f,delta.y+height+.04f),true));
                }
                if(Mathf.Abs(dot)<.02f)
                {
                    // Blocks snap on their axes. Scaling a room also scales its
                    // preview thickness, so its outer skin can be offset.
                    if(other.floorIndex!=part.floorIndex || Vector3.Dot(n,m)<.9999f ||
                        Mathf.Abs(Vector3.Dot(t.position-wall.position,n))>JoinTolerance)continue;
                    float reach=t.TransformVector(Vector3.Cross(Vector3.up,other.outwardNormal)).magnitude*.5f;
                    float mid=Vector3.Dot(t.position-wall.position,axis);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        // Suppress both the short wall's end and the perpendicular
                        // return on the long wall when one block overlaps another.
                        float otherEnd=sign*mid+reach;
                        if(sign*mid-reach>half+JoinTolerance || otherEnd < -half-JoinTolerance ||
                            Mathf.Abs(otherEnd-half)<=JoinTolerance)continue;
                        Join(sign*Mathf.Min(otherEnd,half));
                    }
                    continue;
                }
                float x=Vector3.Dot(delta,m)/dot;
                var tangent=Vector3.Cross(Vector3.up,other.outwardNormal);
                float inset=t.TransformVector(tangent).magnitude*.5f-Mathf.Abs(Vector3.Dot(axis*x-delta,t.TransformDirection(tangent)));
                if(inset<=0)continue;
                // A transverse wall terminating against a continuous facade
                // would otherwise extend its own miter through the siding.
                float axisEnd=Vector3.Dot(t.position-wall.position,m)/dot;
                if(other.floorIndex==part.floorIndex && inset>.1f && Mathf.Abs(dot)>.9999f &&
                    Mathf.Abs(axisEnd-Mathf.Sign(dot)*half)<.1f)
                {
                    Join(axisEnd);
                    continue;
                }
                if(Mathf.Abs(x)>=half)continue;
                float end=x+PostDepth*(1-Vector3.Dot(n,m))/dot+Mathf.Sign(dot)*.16f;
                cuts.Add((new Vector4(Mathf.Min(x,end),Mathf.Max(x,end),delta.y-height,delta.y+height),false));
            }
        }

        // In block editing the box ends may stop half a wall thickness short of the
        // neighbouring outer plane. Intersect the actual offset planes in local metres.
        void PreviewCorners(Transform wall,Paths64 posts)
        {
            foreach(int sign in new[]{-1,1})
            {
                float x=sign<0?min.x:max.x;
                var root=origin+across*x;
                float best=.15f;
                float end=x;
                foreach(Transform sibling in wall.parent)
                {
                    if(sibling==wall || !sibling.TryGetComponent<HouseVisualPart>(out var part) || part.kind!=HouseVisualPartKind.Wall)continue;
                    var n=wall.InverseTransformDirection(sibling.TransformDirection(part.outwardNormal));
                    float dot=Vector3.Dot(n,across);
                    if(sign*dot<.08f)continue;
                    var point=wall.InverseTransformDirection(sibling.TransformPoint(part.outwardNormal*.5f)-wall.position);
                    float gap=Vector3.Dot(point-root,n)/dot;
                    if(Mathf.Abs(gap)>=best)continue;
                    best=Mathf.Abs(gap);
                    end=x+gap+PostDepth*(1-Vector3.Dot(n,normal))/dot;
                }
                if(best>=.15f)continue;
                miters.Add((x,min.y,max.y,origin+across*end+normal*PostDepth));
                posts.Add(GeometryMath.Rectangle(sign<0?x:x-.12f,sign<0?x+.12f:x,min.y,max.y));
            }
        }

        void CornerPosts(IReadOnlyList<Vector2> points,float low,float high,Paths64 posts)
        {
            var n=new Vector2(normal.x,normal.z);
            var axis=new Vector2(across.x,across.z);
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];
                if(Mathf.Abs(Vector2.Dot(p,n)-Vector3.Dot(origin,normal))>JoinTolerance)continue;
                var left=points[(i+points.Count-1)%points.Count]-p;
                // A snapped seam can leave a microscopic step in the polygon union.
                // Evaluate the turn once, using the two full edges on either side.
                if(left.sqrMagnitude<=JoinTolerance*JoinTolerance)continue;
                int next=(i+1)%points.Count;
                while(next!=i && (points[next]-p).sqrMagnitude<=JoinTolerance*JoinTolerance)
                    next=(next+1)%points.Count;
                var right=points[next]-p;
                var a=left.normalized;var b=right.normalized;
                float sin=a.x*b.y-a.y*b.x;
                if(Mathf.Abs(sin)<.02f)continue;
                // Both walls share the intersection of their offset planes. Outer
                // corners extend to it, re-entrant corners stop short at it.
                var bisector=new Vector2(-a.y,a.x)+new Vector2(b.y,-b.x);
                var tip=p+bisector*(PostDepth/(1-Vector2.Dot(a,b)));
                float hidden=Mathf.Max(0,PostDepth*(1+Vector2.Dot(a,b))/sin);
                float x=Vector2.Dot(p,axis);
                void Return(Vector2 edge,Vector2 other)
                {
                    if(Vector2.Dot(n,other)*sin<=0 || Mathf.Abs(Vector2.Dot(n,edge.normalized))>.002f)return;
                    float span=Vector2.Dot(edge,axis);
                    if(Mathf.Abs(span)<.005f)return;
                    float end=x+Mathf.Sign(span)*Mathf.Min(Mathf.Abs(span),hidden+(sin>0?.16f:.12f));
                    miters.Add((x,low,high,new Vector3(tip.x,0,tip.y)));
                    posts.Add(GeometryMath.Rectangle(Mathf.Min(x,end)-.002f,Mathf.Max(x,end)+.002f,low,high));
                }
                Return(left,b);Return(right,a);
            }
        }

        void Courses()
        {
            bool stone=pattern==4,brick=pattern==5,fish=pattern==3;
            float h=stone?.27f:brick?.235f:fish?.285f:.405f;
            float Y(int j)=>h*(j+(stone?.55f*(Seed(j,12)-.5f):0));
            for(int row=Mathf.FloorToInt(min.y/h)-1;row<=Mathf.CeilToInt(max.y/h);row++)
            {
                float y=Y(row),top=Y(row+1);
                float width=stone?Mathf.Lerp(.39f,.85f,Seed(row,8)):brick?.535f:fish?.425f:.38f;
                float X(int k)=>width*(k+(row&1)*.5f+(fish?0:brick?.06f:.52f)*(Seed(k,row)-.5f));
                for(int k=Mathf.FloorToInt(min.x/width)-1;k<=Mathf.CeilToInt(max.x/width);k++)
                {
                    float seed=Seed(k+7,row+21);
                    float x=X(k),end=X(k+1);
                    if(stone||brick)
                    {
                        if(stone&&seed>.69f&&top-y>.29f)
                        {
                            float mid=(y+top)*.5f;
                            Block(x,end,y,mid,seed);Block(x,end,mid,top,1-seed);
                        }
                        else Block(x,end,y,top,seed);
                        continue;
                    }
                    // Each shingle overlaps the tapered head of the one below.
                    x+=.004f;end-=.004f;
                    float foot=y-(fish?0:.095f*seed);
                    var shape=new Path64();
                    if(fish)
                    {
                        for(int j=0;j<=10;j++)
                        {
                            float t=j*Mathf.PI/10;
                            shape.Add(GeometryMath.Point(new Vector2(Mathf.Lerp(x,end,.5f-.5f*Mathf.Cos(t)),y-.136f*Mathf.Sin(t))));
                        }
                        foot-=.136f;
                    }
                    else
                    {
                        shape.Add(GeometryMath.Point(new Vector2(x,foot)));
                        shape.Add(GeometryMath.Point(new Vector2(end,foot+.014f*(seed-.5f))));
                    }
                    shape.Add(GeometryMath.Point(new Vector2(end,top+.006f)));
                    shape.Add(GeometryMath.Point(new Vector2(x,top+.006f)));
                    Piece(shape,foot,top+.006f,.059f,.009f,seed,1);
                }
            }
        }

        void Block(float x,float end,float y,float top,float seed)
        {
            float gap=pattern==4?.006f:.009f;
            x+=gap;end-=gap;y+=gap;top-=gap;
            float c=.009f+seed*.012f;
            var shape=new Path64();
            void P(float u,float v)=>shape.Add(GeometryMath.Point(new Vector2(u,v)));
            P(x+c,y);P(end-c,y);P(end,y+c);P(end,top-c);P(end-c,top);P(x+c,top);P(x,top-c);P(x,y+c);
            float depth=.019f+seed*(pattern==4?.026f:.009f);
            Piece(shape,y,top,depth,depth,seed,1);
        }

        void Board(float x,float end,float y,float top,float bottom,float head,float seed,float tint=1)
            =>Piece(GeometryMath.Rectangle(x,end,y,top),y,top,bottom,head,seed,tint);

        void Piece(Path64 shape,float y,float top,float bottom,float head,float seed,float tint,float tilt=0,float pivot=0)
        {
            if(top<=min.y||y>=max.y||top-y<.0001f)return;
            var cut=Clipper.Intersect(outline,new Paths64{shape},FillRule.NonZero);
            if(cut.Count==0)return;
            float variation=pattern==2?.47f:pattern>=4?.30f:pattern==3?.19f:.07f;
            Draw(cut,y,top,bottom,head,tint+(seed-.5f)*variation,seed,Part.Course,tilt,pivot);
        }

        static bool Convex(Path64 loop)
        {
            if(loop.Count<3)return false;
            for(int i=0;i<loop.Count;i++)
            {
                var a=loop[i];var b=loop[(i+1)%loop.Count];var c=loop[(i+2)%loop.Count];
                if((b.X-a.X)*(c.Y-b.Y)<=(b.Y-a.Y)*(c.X-b.X))return false;
            }
            return true;
        }

        enum Part { Backing, Course, Post, Trim }

        void Draw(Paths64 paths,float y,float top,float bottom,float head,float tone,float seed,Part part,float tilt=0,float pivot=0)
        {
            if(paths.Count==0)return;
            // IslandSiding uses blue to shade the lap at the top of each course.
            // A post or jamb can span several wall and gable meshes without a lap.
            float course=part==Part.Course?1:0;
            float slope=(head-bottom)/(top-y);
            var front=(normal-up*slope-across*tilt).normalized;
            Vector3 At(Vector2 p,float d)
            {
                if(part==Part.Post && d>0)
                    foreach(var joint in miters)
                        if(Mathf.Abs(p.x-joint.x)<.003f && p.y>=joint.low-.001f && p.y<=joint.high+.001f)
                            return joint.tip+up*p.y;
                return origin+across*p.x+up*p.y+normal*d;
            }
            float Depth(Vector2 p)=>bottom+(p.y-y)*slope+(p.x-pivot)*tilt;
            void Vertex(Vector2 p,float d,Vector3 n,float brightness,float role)
            {
                mesh.vertices.Add(At(p,d));mesh.normals.Add(n);
                mesh.uv.Add(new Vector2(p.x,(p.y-y)/(top-y)));
                mesh.colors.Add(new Color(brightness,seed,role,-1));
            }
            // Most clipped pieces are convex. Share their front vertices and skip the polygon tessellator.
            if(paths.Count==1 && Convex(paths[0]))
            {
                int first=mesh.vertices.Count;
                foreach(var point in paths[0])
                {
                    var p=GeometryMath.Vector(point);
                    Vertex(p,Depth(p),front,tone,course);
                }
                for(int j=2;j<paths[0].Count;j++)
                {
                    mesh.indices.Add(first);mesh.indices.Add(first+j-1);mesh.indices.Add(first+j);
                }
            }
            else foreach(var tri in GeometryMath.Triangulate(new PolygonSet2D(paths)))
            {
                if(tri.Count!=3)continue;
                int first=mesh.vertices.Count;
                foreach(var point in tri)
                {
                    var p=GeometryMath.Vector(point);
                    Vertex(p,Depth(p),front,tone,course);
                }
                bool forward=Clipper.Area(tri)>0;
                mesh.indices.Add(first);mesh.indices.Add(first+(forward?1:2));mesh.indices.Add(first+(forward?2:1));
            }
            if(part==Part.Backing)return;
            foreach(var loop in paths)for(int j=0;j<loop.Count;j++)
            {
                var a=GeometryMath.Vector(loop[j]);var b=GeometryMath.Vector(loop[(j+1)%loop.Count]);
                var edge=b-a;
                if(edge.sqrMagnitude<1e-10f)continue;
                var n=(across*edge.y-up*edge.x).normalized;
                int i=mesh.vertices.Count;
                Vertex(a,0,n,tone*.52f,0);Vertex(b,0,n,tone*.52f,0);
                Vertex(b,Depth(b),n,tone*.84f,0);Vertex(a,Depth(a),n,tone*.84f,0);
                mesh.indices.Add(i);mesh.indices.Add(i+1);mesh.indices.Add(i+2);
                mesh.indices.Add(i);mesh.indices.Add(i+2);mesh.indices.Add(i+3);
            }
        }
    }
}
