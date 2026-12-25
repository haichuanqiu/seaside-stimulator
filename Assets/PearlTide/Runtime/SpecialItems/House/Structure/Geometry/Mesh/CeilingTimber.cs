using System;
using System.Collections.Generic;
using UnityEngine;
using PearlClipperLib;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class CeilingTimber
    {
        // One immutable centerline network per floor, shared by separate material batches.
        internal sealed class Layout
        {
            readonly List<(string id,IReadOnlyList<PlanarSurface> faces,int style)> batches=new();
            readonly Lazy<Frame> frame;
            internal string Key {get;private set;}
            internal Layout()
            {
                frame=new Lazy<Frame>(()=>
                {
                    var result=new Frame();
                    foreach(var batch in batches)result.Trace(batch.id,batch.faces,batch.style);
                    result.Connect();
                    return result;
                });
            }
            internal void Add(string id,IReadOnlyList<PlanarSurface> faces,int style)
            {
                batches.Add((id,faces,style));
                Key+="/"+id+":"+style;
            }
            internal PlanarSurfaceMeshBuilder.Buffers Build(string id,IReadOnlyList<PlanarSurface> faces,
                PlanarSurfaceMeshBuilder.Buffers lining,Matrix4x4 local)
            {
                // Retain the exact stitched wall/roof boundary.
                var mesh=new PlanarSurfaceMeshBuilder.Buffers();
                lining??=PlanarSurfaceMeshBuilder.Prepare(faces,local);
                mesh.vertices.AddRange(lining.vertices);
                mesh.normals.AddRange(lining.normals);
                mesh.colors.AddRange(lining.colors);
                mesh.indices.AddRange(lining.indices);
                for(int i=0;i<mesh.vertices.Count;i++)
                {
                    var n=mesh.normals[i];
                    var axis=Vector3.Cross(Vector3.up,n).normalized;
                    if(axis.sqrMagnitude<.5f)axis=Vector3.right;
                    var p=mesh.vertices[i];
                    mesh.uv.Add(new Vector2(Vector3.Dot(p,axis),Vector3.Dot(p,Vector3.Cross(n,axis))));
                }
                var output=new Sweep(mesh,local);
                foreach(var line in frame.Value.lines)
                    if(line.owner==id)output.Member(line);
                foreach(var hub in frame.Value.hubs)
                    if(hub.owner==id)output.Crown(hub.point,hub.depth);
                return mesh;
            }
        }

        const float Snap=.004f;
        const float CrownRadius=.29f;
        static Vector3 Plan(Vector3 p)=>new Vector3(p.x,0,p.z);

        sealed class Line
        {
            public string owner;
            public int style;
            public Vector3 a,b;
            public Vector3 bearingA,bearingB;
            public bool rafter,round;
            public float width,depth;
            public End start,finish;
            public float Run=>Plan(b-a).magnitude;
            public Vector3 Direction=>Plan(b-a).normalized;
        }

        sealed class End
        {
            public Line line;
            public Vector3 point,dir,side;
            public float pitch;
            // Vectors from the axis to either side of the cut. Adjacent members
            // share the same vectors at a miter, including the vertical component.
            public Vector3 left,right;
            public bool open;
            public End(Line line,bool first)
            {
                this.line=line;
                point=first?line.a:line.b;
                dir=first?line.Direction:-line.Direction;
                pitch=((first?line.b:line.a).y-point.y)/line.Run;
                side=Vector3.Cross(Vector3.down,dir);
                left=side*(line.width*.5f);right=-left;
            }
            public Vector3 At(float x,float y)=>point+(x>0?left:right)*Mathf.Abs(x)+Vector3.down*(line.depth*y);
            public void Cut(float distance,float skew=0)
            {
                var axis=dir+Vector3.up*pitch;
                point+=axis*distance;
                left+=axis*skew;
                right-=axis*skew;
            }
        }

        sealed class Frame
        {
            public readonly List<Line> lines=new();
            public readonly List<(string owner,Vector3 point,float depth)> hubs=new();
            readonly List<Vector3> nodes=new();
            readonly List<Line> rafters=new();
            Vector3 Weld(Vector3 p)
            {
                foreach(var q in nodes)if((q-p).sqrMagnitude<=Snap*Snap)return q;
                nodes.Add(p);
                return p;
            }

            // Fuse partially coincident segments, including reversed and subdivided
            // copies of the same valley from the adjoining room.
            void Edge(string owner,int style,Vector3 a,Vector3 b)
            {
                if(Plan(b-a).sqrMagnitude<Snap*Snap)return;
                var dir=(b-a).normalized;
                for(int i=lines.Count-1;i>=0;i--)
                {
                    var old=lines[i];
                    if(Vector3.Cross(old.a-a,dir).sqrMagnitude>Snap*Snap ||
                       Vector3.Cross(old.b-a,dir).sqrMagnitude>Snap*Snap)continue;
                    var u=old.a;var v=old.b;
                    if(Vector3.Dot(v-u,dir)<0)(u,v)=(v,u);
                    if(Vector3.Dot(u-b,dir)>Snap || Vector3.Dot(a-v,dir)>Snap)continue;
                    if(Vector3.Dot(u-a,dir)<0)a=u;
                    if(Vector3.Dot(v-b,dir)>0)b=v;
                    lines.RemoveAt(i);
                    owner=old.owner;style=old.style;
                }
                lines.Add(new Line{owner=owner,style=style,a=a,b=b});
            }

            public void Trace(string owner,IReadOnlyList<PlanarSurface> faces,int style)
            {
                // A slope may be triangulated or split by a neighbouring roof.
                // Its internal diagonals must not become valleys or rafter stops.
                var slopes=new List<(PlaneData plane,Paths64 paths)>();
                foreach(var face in faces)
                {
                    var source=face.Plane;
                    if(source.Normal.y>-.15f || face.Region.IsEmpty)continue;
                    int index=slopes.FindIndex(s=>(s.plane.Normal-source.Normal).sqrMagnitude<1e-8f &&
                        Mathf.Abs(Vector3.Dot(s.plane.Origin-source.Origin,source.Normal))<Snap);
                    if(index<0){index=slopes.Count;slopes.Add((source,new Paths64()));}
                    var target=slopes[index];
                    foreach(var path in face.Region.CopyPaths())
                    {
                        bool positive=Clipper.IsPositive(path);
                        for(int i=0;i<path.Count;i++)
                            path[i]=GeometryMath.Point(target.plane.Project(source.Unproject(GeometryMath.Vector(path[i]))));
                        if(positive!=Clipper.IsPositive(path))path.Reverse();
                        target.paths.Add(path);
                    }
                }
                foreach(var (plane,paths) in slopes)
                {
                    var axis=Vector3.Cross(Vector3.up,plane.Normal).normalized;
                    if(axis.sqrMagnitude<.5f)axis=Vector3.right;
                    var slope=Vector3.Cross(plane.Normal,axis);
                    var edges=new List<(Vector3 a,Vector3 b)>();
                    float min=float.MaxValue,max=float.MinValue;
                    var region=Clipper.Union(paths,FillRule.NonZero);
                    if(paths.Count>1)
                    {
                        // Close sub-millimetre cracks from reprojecting the two faces.
                        double gap=.0005*GeometryMath.Scale;
                        region=Clipper.InflatePaths(region,gap,JoinType.Miter,EndType.Polygon);
                        region=Clipper.InflatePaths(region,-gap,JoinType.Miter,EndType.Polygon);
                    }
                    foreach(var path in Clipper.SimplifyPaths(region,.001*GeometryMath.Scale))
                    {
                        if(Math.Abs(Clipper.Area(path))<.12*GeometryMath.Scale*GeometryMath.Scale)continue;
                        for(int i=0;i<path.Count;i++)
                        {
                            var a=plane.Unproject(GeometryMath.Vector(path[i]));
                            var b=plane.Unproject(GeometryMath.Vector(path[(i+1)%path.Count]));
                            float x=Vector3.Dot(a,axis);
                            min=Mathf.Min(min,x);max=Mathf.Max(max,x);
                            edges.Add((a,b));
                            Edge(owner,style,Weld(a),Weld(b));
                        }
                    }
                    if(slopes.Count>=6 || style==1 || max-min<2.25f || edges.Count<=3)continue;
                    // Even-odd spans respect holes in the actual clipped roof.
                    int count=Mathf.RoundToInt((max-min)/(style==0?.86f:1.55f));
                    var hits=new List<float>();
                    for(int j=1;j<count;j++)
                    {
                        float x=Mathf.Lerp(min,max,(float)j/count);
                        hits.Clear();
                        foreach(var edge in edges)
                        {
                            float l=Vector3.Dot(edge.a,axis),r=Vector3.Dot(edge.b,axis);
                            if((l<x)==(r<x))continue;
                            hits.Add(Vector3.Dot(Vector3.Lerp(edge.a,edge.b,(x-l)/(r-l)),slope));
                        }
                        hits.Sort();
                        var start=axis*x+plane.Normal*Vector3.Dot(plane.Normal,plane.Origin);
                        for(int k=1;k<hits.Count;k+=2)
                            if(hits[k]-hits[k-1]>.58f)
                                rafters.Add(new Line{owner=owner,style=style,rafter=true,
                                    a=start+slope*hits[k-1],b=start+slope*hits[k],
                                    width=style==0?.076f:.105f,depth=style==0?.185f:.145f});
                    }
                }
            }

            public void Connect()
            {
                // Keep the original bearing segments for matching rafters. A
                // return shorter than the timber width belongs inside the joint.
                var degree=new Dictionary<Vector3,int>();
                foreach(var l in lines)
                {
                    l.bearingA=l.a;l.bearingB=l.b;
                    degree.TryGetValue(l.a,out int a);degree[l.a]=a+1;
                    degree.TryGetValue(l.b,out int b);degree[l.b]=b+1;
                }
                foreach(var l in lines)
                {
                    if(l.Run>=(l.style==1?.118f:.21f))continue;
                    bool fromA=degree[l.a]==2 && degree[l.b]>=3;
                    if(!fromA && !(degree[l.b]==2 && degree[l.a]>=3))continue;
                    var keep=fromA?l.b:l.a;var drop=fromA?l.a:l.b;
                    foreach(var other in lines)
                    {
                        if(other.a==drop)other.a=keep;
                        if(other.b==drop)other.b=keep;
                    }
                }
                lines.RemoveAll(l=>l.Run<.025f);
                var fans=new Dictionary<Vector3,List<Line>>();
                foreach(var line in lines)
                {
                    line.width=line.style==1?.118f:.21f;
                    line.depth=line.style==1?.145f:.27f;
                    line.round=line.style==2;
                    if(Mathf.Abs(line.a.y-line.b.y)<.15f || line.Run<.8f)continue;
                    if(line.a.y<line.b.y)(line.a,line.b)=(line.b,line.a);
                    if(!fans.TryGetValue(line.a,out var fan))fans.Add(line.a,fan=new List<Line>());
                    fan.Add(line);
                }
                foreach(var pair in fans)
                {
                    var fan=pair.Value;
                    if(fan.Count<5)continue;
                    float Angle(Line l)=>Mathf.Atan2(l.Direction.z,l.Direction.x);
                    fan.Sort((a,b)=>Angle(a).CompareTo(Angle(b)));
                    int rays=Mathf.Max(3,Mathf.RoundToInt(fan.Count/(fan[0].style==0?2f:3f)));
                    float depth=0;
                    var selected=new HashSet<Line>();
                    for(int j=0;j<rays;j++)
                    {
                        var line=fan[Mathf.RoundToInt(j*fan.Count/(float)rays)];
                        selected.Add(line);
                        float pitch=(line.a.y-line.b.y)/line.Run;
                        // Bound the footprint at the hub even for high facet counts.
                        line.width=Mathf.Min(line.width,1.75f*CrownRadius*Mathf.Tan(Mathf.PI/rays));
                        if(j%2!=0){line.width*=.57f;line.depth*=.7f;line.round=false;}
                        float run=Mathf.Sqrt(CrownRadius*CrownRadius-line.width*line.width*.25f)-.006f;
                        depth=Mathf.Max(depth,run*pitch+line.depth);
                        line.a+=line.Direction*run+Vector3.down*(run*pitch);
                    }
                    foreach(var line in fan)if(!selected.Contains(line))lines.Remove(line);
                    hubs.Add((fan[0].owner,pair.Key,depth+.025f));
                }

                var joints=new Dictionary<Vector3,List<End>>();
                void Add(End end)
                {
                    if(!joints.TryGetValue(end.point,out var joint))joints.Add(end.point,joint=new List<End>());
                    joint.Add(end);
                }
                foreach(var line in lines)
                {
                    Add(line.start=new End(line,true));
                    Add(line.finish=new End(line,false));
                }
                foreach(var joint in joints.Values)
                {
                    if(joint.Count==1){Butt(joint[0],lines.Count);continue;}
                    Miter(joint);
                }
                int supports=lines.Count;
                foreach(var line in rafters)
                {
                    line.start=new End(line,true);line.finish=new End(line,false);
                    if(!Butt(line.start,supports) || !Butt(line.finish,supports))continue;
                    if(Vector3.Dot(line.finish.point-line.start.point,line.Direction)>.3f)
                        lines.Add(line);
                }
            }

            // Cut against the side plane of the through member. Solve along the
            // branch axis at both edges, so an oblique jack gets a true skew cut.
            bool Butt(End branch,int supports)
            {
                float distance=0,skew=0;
                for(int i=0;i<supports;i++)
                {
                    var support=lines[i];
                    if(support==branch.line)continue;
                    var axis=support.Direction;
                    var original=support.bearingB-support.bearingA;
                    float t=Vector3.Dot(branch.point-support.bearingA,original)/original.sqrMagnitude;
                    if(t<-.001f || t>1.001f)continue;
                    if((Vector3.Lerp(support.bearingA,support.bearingB,t)-branch.point).sqrMagnitude>Snap*Snap*4)continue;
                    var delta=branch.point-support.a;
                    var side=Vector3.Cross(Vector3.down,axis);
                    float sin=Vector3.Dot(branch.dir,side);
                    if(Mathf.Abs(sin)<.12f)continue;
                    float run=(Mathf.Sign(sin)*support.width*.5f-Vector3.Dot(delta,side))/sin;
                    if(run<=distance)continue;
                    distance=run;
                    skew=-Vector3.Dot(branch.left,side)/sin;
                }
                if(distance<=0 || distance+Mathf.Abs(skew)>.46f*branch.line.Run)return false;
                branch.Cut(distance,skew);
                return true;
            }

            // Each angular sector owns one shared edge of the joint. Two ends
            // give a bisector cut. Three or more give a fan of matching half cuts.
            static void Miter(List<End> ends)
            {
                float Angle(End e)=>Mathf.Atan2(e.dir.z,e.dir.x);
                ends.Sort((a,b)=>Angle(a).CompareTo(Angle(b)));
                bool open=ends.TrueForAll(e=>ends[0].line.round==e.line.round && ends[0].line.depth==e.line.depth);
                for(int i=0;i<ends.Count;i++)
                {
                    var a=ends[i];var b=ends[(i+1)%ends.Count];
                    float angle=Mathf.Repeat(Angle(b)-Angle(a),2*Mathf.PI);
                    float half=Mathf.Min(a.line.width,b.line.width)*.5f;
                    var bisector=a.side*Mathf.Sin(angle*.5f)+a.dir*Mathf.Cos(angle*.5f);
                    float limit=Mathf.Min(half*3,.43f*Mathf.Min(a.line.Run,b.line.Run)/Mathf.Max(.001f,Mathf.Abs(Mathf.Cos(angle*.5f))));
                    var offset=bisector*Mathf.Min(limit,half/Mathf.Max(.001f,Mathf.Sin(angle*.5f)));
                    offset.y=(Vector3.Dot(offset,a.dir)*a.pitch+Vector3.Dot(offset,b.dir)*b.pitch)*.5f;
                    a.left=b.right=offset;
                    a.open=open;
                }
            }
        }

        sealed class Sweep
        {
            readonly PlanarSurfaceMeshBuilder.Buffers mesh;
            readonly Matrix4x4 local,normals;
            public Sweep(PlanarSurfaceMeshBuilder.Buffers mesh,Matrix4x4 local)
            {
                this.mesh=mesh;this.local=local;normals=local.inverse.transpose;
            }

            // Start on the upper centre and include both centre points so
            // each half of a multi-way cut has an explicit seam.
            static readonly Vector2[] sawn={
                new(0,0),new(.86f,0),new(1,.055f),new(1,.945f),new(.86f,1),
                new(0,1),new(-.86f,1),new(-1,.945f),new(-1,.055f),new(-.86f,0)
            };
            static Vector2 Profile(int i,bool round)
            {
                if(!round)return sawn[i];
                float angle=i*Mathf.PI/8;
                return new Vector2(Mathf.Sin(angle),.5f-.5f*Mathf.Cos(angle));
            }

            public void Member(Line line)
            {
                var a=line.start;var b=line.finish;
                var axis=(line.b-line.a).normalized;
                float seed=Mathf.Repeat(line.a.x*.71f+line.a.z*.57f+line.b.x*.32f+line.b.z*.63f,1f)*8;
                int count=line.round?16:sawn.Length;
                float v=0;
                for(int i=0;i<count;i++)
                {
                    var p=Profile(i,line.round);var q=Profile((i+1)%count,line.round);
                    var u=a.At(p.x,p.y);var w=a.At(q.x,q.y);
                    var r=b.At(-p.x,p.y);var s=b.At(-q.x,q.y);
                    var edge=a.side*((q.x-p.x)*line.width*.5f)+Vector3.down*((q.y-p.y)*line.depth);
                    float next=v+edge.magnitude;
                    // Lofted miters can change pitch across the section. Shade
                    // from the two actual triangles, not an uncut extrusion.
                    var n1=Vector3.Cross(w-u,s-u).normalized;
                    var n2=Vector3.Cross(s-u,r-u).normalized;
                    var normal=(n1+n2).normalized;
                    float Along(Vector3 pos)=>seed+Vector3.Dot(pos-line.a,line.Direction)/Vector3.Dot(axis,line.Direction);
                    int f=mesh.vertices.Count;
                    Vertex(u,normal,Along(u),v,p.y,line.width);
                    Vertex(w,n1,Along(w),next,q.y,line.width);
                    Vertex(s,normal,Along(s),next,q.y,line.width);
                    Vertex(r,n2,Along(r),v,p.y,line.width);
                    Tri(f,f+1,f+2);Tri(f,f+2,f+3);
                    if(!a.open)Cap(a.point+Vector3.down*line.depth*.5f,w,u,line.width);
                    if(!b.open)Cap(b.point+Vector3.down*line.depth*.5f,r,s,line.width);
                    v=next;
                }
            }

            public void Crown(Vector3 peak,float depth)
            {
                // Turned centre with a stepped lower rim, sized to the incoming pitches.
                var profile=new[]{(CrownRadius,0f),(CrownRadius,depth),(.266f,depth+.023f),
                    (.221f,depth+.023f),(.221f,depth+.067f),(.20f,depth+.085f)};
                const int count=32;
                for(int i=0;i<count;i++)
                {
                    Vector3 Point(int k,int j)
                    {
                        float angle=k*2*Mathf.PI/count;
                        var (radius,drop)=profile[j];
                        return peak+new Vector3(Mathf.Cos(angle)*radius,-drop,Mathf.Sin(angle)*radius);
                    }
                    for(int j=1;j<profile.Length;j++)
                    {
                        var a=Point(i,j-1);var b=Point(i+1,j-1);
                        var c=Point(i+1,j);var d=Point(i,j);
                        var n=Vector3.Cross(b-a,d-a).normalized;
                        int f=mesh.vertices.Count;
                        Vertex(a,n,0,0,.65f,.56f);Vertex(b,n,.06f,0,.65f,.56f);
                        Vertex(c,n,.06f,.1f,.65f,.56f);Vertex(d,n,0,.1f,.65f,.56f);
                        Tri(f,f+1,f+2);Tri(f,f+2,f+3);
                    }
                    int last=profile.Length-1;
                    Cap(peak,Point(i+1,0),Point(i,0),.56f);
                    Cap(peak+Vector3.down*profile[last].Item2,Point(i,last),Point(i+1,last),.4f);
                }
            }

            void Cap(Vector3 center,Vector3 a,Vector3 b,float width)
            {
                var normal=Vector3.Cross(a-center,b-center).normalized;
                int f=mesh.vertices.Count;
                Vertex(center,normal,0,0,.5f,width);
                Vertex(a,normal,width,0,.5f,width);
                Vertex(b,normal,0,width,.5f,width);
                Tri(f,f+1,f+2);
            }
            void Vertex(Vector3 p,Vector3 n,float u,float v,float height,float width)
            {
                mesh.vertices.Add(local.MultiplyPoint3x4(p));
                mesh.normals.Add(normals.MultiplyVector(n).normalized);
                mesh.uv.Add(new Vector2(u,v));
                mesh.colors.Add(new Color(height,Mathf.Clamp01(-n.y),width,0));
            }
            void Tri(int a,int b,int c)
            {
                mesh.indices.Add(a);mesh.indices.Add(b);mesh.indices.Add(c);
            }
        }
    }
}
