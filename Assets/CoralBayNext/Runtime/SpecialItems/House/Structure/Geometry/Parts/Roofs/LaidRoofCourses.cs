using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    // Baked into one decoration mesh per roof. The structural shell still owns all collision.
    internal sealed class LaidRoofCourses : ISurfaceMaterialGenerator
    {
        internal enum Finish { Clay, SplitWood, Slate, StandingSeam, FlatClay }
        readonly Finish finish;
        public LaidRoofCourses(Finish finish){this.finish=finish;}
        public string Id => finish switch { Finish.Clay=>"laid-clay", Finish.SplitWood=>"split-wood", Finish.Slate=>"cut-slate", Finish.StandingSeam=>"folded-metal", _=>"flat-clay" };
        // One module in cross-section, from the left joint to the next joint.
        // Heights are metres. The broad pan and narrow, folded lock differ from the rounded clay roll.
        static readonly Vector2[] ZincProfile = {
            new(0,.036f),new(.026f,.036f),new(.039f,.004f),new(.071f,0),
            new(.90f,0),new(.954f,.003f),new(.968f,.039f),new(.992f,.039f),new(1,.036f)
        };
        static readonly Vector2[] FlatProfile = { new(0,0),new(1,0) };
        static readonly Vector2[] SpanishProfile = {
            new(0,.008f),new(.15f,0),new(.35f,.006f),new(.48f,.035f),new(.58f,.071f),
            new(.68f,.081f),new(.78f,.074f),new(.89f,.042f),new(1,.008f)
        };

        public BuildingPartResult Generate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core)
        {
            var result=new List<PlanarSurface>(source.Surfaces);
            string material="roof:"+part.Id, group="Tile courses "+part.Id;
            // Bound the course count on exceptionally large authoring scales.
            bool clay=finish==Finish.Clay, metal=finish==Finish.StandingSeam, flat=finish==Finish.FlatClay;
            bool profiled=clay || metal || flat;
            float extent=Mathf.Max(part.Width,Mathf.Max(part.Length,part.RidgeHeight));
            float scale=Mathf.Max(1f,extent/(profiled ? 24f : 42f));
            bool shingledRidge=finish==Finish.SplitWood && (part.Kind==BuildingPartKind.AdjustableRidgeRoof || part.Kind==BuildingPartKind.GableCover);
            float back=-part.Length*.5f,front=part.Length*.5f;
            if(shingledRidge && part.Kind==BuildingPartKind.GableCover)
            {
                back+=Mathf.Min(0,part.RidgeBackInset);
                front-=Mathf.Min(0,part.RidgeFrontInset);
            }
            else if(shingledRidge && (part.RidgeFrontInset<0 || part.RidgeBackInset<0 || part.WallOutline!=null ||
                part.FrontExtension!=0 || part.BackExtension!=0 || part.LeftExtension!=0 || part.RightExtension!=0))
            {
                var rim=HousePlanGeometry.RidgeEaves(HousePlanGeometry.Walls(part),(part.Width-part.WallWidth)*.5f,
                    (part.Length-part.WallLength)*.5f,part.RidgeBackInset,part.RidgeFrontInset,part.LeftExtension,part.RightExtension,part.FrontExtension,part.BackExtension);
                HousePlanGeometry.BoundsOf(rim,out var min,out var max);
                back=min.y;front=max.y;
            }
            float pitch=scale*(finish switch { Finish.SplitWood=>.95f, Finish.Slate=>.60f, Finish.FlatClay=>.38f, _=>.52f });
            var joins=profiled ? new Dictionary<(Vector3Int,Vector3Int),Vector3>() : null;
            var slateEdges=finish==Finish.Slate ? new List<SlateEdgeSection>() : null;
            foreach(var face in source.Surfaces)
            {
                if(face.MaterialId!=material || face.Region.IsEmpty || face.Plane.Normal.y<=.001f)continue;
                var uphill=Vector3.ProjectOnPlane(Vector3.up,face.Plane.Normal).normalized;
                if(uphill.y<.015f)continue;
                var across=Vector3.Cross(uphill,face.Plane.Normal).normalized;
                var eave=face.Plane.Origin-uphill*((face.Plane.Origin.y-part.Center.y)/uphill.y);
                eave-=across*Vector3.Dot(eave-part.Center,across);
                var frame=new PlaneData(eave,across,uphill,face.Plane.Normal);
                // Across is parallel to the ridge on its two main slopes. Only their free
                // gable ends get a verge; adjoining hips and interior cutouts stay tight.
                float along=Vector3.Dot(across,part.AxisZ);
                var verges=new Vector2(float.NegativeInfinity,float.PositiveInfinity);
                if(shingledRidge && Mathf.Abs(along)>.9999f)
                {
                    if(part.RidgeBackInset<.0001f)verges[along>0 ? 0 : 1]=back*along;
                    if(part.RidgeFrontInset<.0001f)verges[along>0 ? 1 : 0]=front*along;
                }
                var paths=face.Region.CopyPaths();
                var edges=profiled ? ExposedEdges(source,frame,material,"fascia:"+part.Id) : null;
                if(joins!=null)AddSharedCaps(face,paths,joins,part,scale,frame,edges,result);
                float low=float.PositiveInfinity,high=float.NegativeInfinity,left=float.PositiveInfinity,right=float.NegativeInfinity;
                foreach(var path in paths)for(int i=0;i<path.Count;i++)
                {
                    var p=frame.Project(face.Plane.Unproject(GeometryMath.Vector(path[i])));
                    path[i]=GeometryMath.Point(p);
                    low=Mathf.Min(low,p.y);high=Mathf.Max(high,p.y);left=Mathf.Min(left,p.x);right=Mathf.Max(right,p.x);
                }
                if(metal || clay)
                {
                    AddProfile(paths,frame,left,right,low,high,0,scale,metal ? .59f : .43f,metal ? ZincProfile : SpanishProfile,face,result,group,edges);
                    continue;
                }
                for(int row=Mathf.FloorToInt((low+.0001f)/pitch);row<Mathf.CeilToInt((high-.0001f)/pitch);row++)
                {
                    float start=row*pitch;
                    if(flat) AddProfile(paths,frame,left,right,start,start+pitch,row,scale,.53f,FlatProfile,face,result,group,edges);
                    else AddShingles(paths,frame,start,row,left,right,scale,pitch,face,result,group,shingledRidge,verges,slateEdges);
                }
            }
            if(slateEdges!=null)
                foreach(var edge in slateEdges)edge.Emit(material,group,result);
            if(part.Kind==BuildingPartKind.ConeRoof)CloseCrown(source,part,core,result);
            source.Roof?.TrimFinish(result,source.Surfaces.Count);
            return new BuildingPartResult(source.PartId,result,source.FloorIndex,new List<GeneratedSegment>(source.Segments),new List<GeneratedObject>(source.Objects),roof:source.Roof);
        }

        // Only the exposed top edges of the structural fascia need a skirt.
        readonly struct ProfileEdge
        {
            readonly Vector2 start, direction;
            readonly float length;
            public readonly Vector3 Outward;

            public ProfileEdge(Vector2 a,Vector2 b,Vector3 outward)
            {
                start=a;
                length=(b-a).magnitude;
                direction=(b-a)/length;
                Outward=outward;
            }

            public bool Contains(Vector2 point)
            {
                const float tolerance=.0004f;
                var delta=point-start;
                float t=Vector2.Dot(delta,direction);
                return t>=-tolerance && t<=length+tolerance &&
                    Mathf.Abs(delta.x*direction.y-delta.y*direction.x)<=tolerance;
            }
        }

        static List<ProfileEdge> ExposedEdges(BuildingPartResult source,PlaneData frame,string material,string fascia)
        {
            var edges=new List<ProfileEdge>();
            foreach(var side in source.Surfaces)
            {
                if((side.MaterialId!=fascia && side.MaterialId!=material) || Mathf.Abs(side.Plane.Normal.y)>.0001f)continue;
                foreach(var path in side.Region.CopyPaths())
                for(int i=0;i<path.Count;i++)
                {
                    var a=side.Plane.Unproject(GeometryMath.Vector(path[i]));
                    var b=side.Plane.Unproject(GeometryMath.Vector(path[(i+1)%path.Count]));
                    if(Mathf.Abs(Vector3.Dot(a-frame.Origin,frame.Normal))>.0003f ||
                       Mathf.Abs(Vector3.Dot(b-frame.Origin,frame.Normal))>.0003f || (b-a).sqrMagnitude<1e-8f)continue;
                    edges.Add(new ProfileEdge(frame.Project(a),frame.Project(b),side.Plane.Normal));
                }
            }
            return edges;
        }

        void AddProfile(Paths64 outline,PlaneData frame,float left,float right,float start,float end,
            int row,float scale,float module,Vector2[] profile,PlanarSurface face,List<PlanarSurface> output,string group,List<ProfileEdge> edges)
        {
            float width=module*scale, length=end-start;
            if(length<.0001f)return;
            bool flat=finish==Finish.FlatClay, clay=finish==Finish.Clay;
            float lap=flat ? .031f*scale : 0;
            float bond=flat ? (row&1)*.5f : 0f;
            var horizontalRun=Vector3.ProjectOnPlane(frame.AxisV,Vector3.up);
            var station=horizontalRun/Mathf.Max(.000001f,horizontalRun.sqrMagnitude);
            for(int col=Mathf.FloorToInt(left/width-bond);col<Mathf.CeilToInt(right/width-bond);col++)
            {
                float seed=Grain(col,row,211);
                for(int j=1;j<profile.Length;j++)
                {
                    var p=profile[j-1];var q=profile[j];
                    float sheetStart=(col+bond)*width;
                    float x=sheetStart+p.x*width, next=sheetStart+q.x*width;
                    var lo=GeometryMath.Point(new Vector2(x,start));
                    var hi=GeometryMath.Point(new Vector2(next,end));
                    var cut=Clipper.RectClip(new Rect64(lo.X,lo.Y,hi.X,hi.Y),outline);
                    if(cut.Count==0)continue;
                    var across=frame.AxisU+Vector3.up*((q.y-p.y)*scale/(next-x));
                    var uphill=frame.AxisV-Vector3.up*(lap/length);
                    var normal=Vector3.Cross(across,uphill).normalized;
                    var origin=frame.Unproject(new Vector2(x,start))+Vector3.up*(.014f*scale+p.y*scale+lap);
                    var plane=new PlaneData(origin,across,Vector3.Cross(normal,across),normal);
                    Vector3 World(Vector2 uv)=>origin+across*(uv.x-x)+uphill*(uv.y-start);
                    var projected=new Paths64();
                    foreach(var contour in cut)
                    {
                        var loop=new Path64(contour.Count);
                        for(int k=0;k<contour.Count;k++)
                        {
                            var a=GeometryMath.Vector(contour[k]);var b=GeometryMath.Vector(contour[(k+1)%contour.Count]);
                            var va=World(a);loop.Add(GeometryMath.Point(plane.Project(va)));
                            if((b-a).sqrMagnitude<1e-10f)continue;
                            var outward=Vector3.zero;
                            foreach(var edge in edges)
                                if(edge.Contains(a) && edge.Contains(b)){outward=edge.Outward;break;}
                            bool toDeck=outward!=Vector3.zero;
                            if(!toDeck)
                            {
                                if(!flat || Mathf.Abs(a.y-start)>.00015f || Mathf.Abs(b.y-start)>.00015f)continue;
                                outward=-station.normalized;
                            }
                            var vb=World(b);
                            var baseA=toDeck ? frame.Unproject(a) : va-Vector3.up*lap;
                            var baseB=toDeck ? frame.Unproject(b) : vb-Vector3.up*lap;
                            var lip=GeometryMath.Patch(new[]{va,vb,baseB,baseA},outward,
                                face.MaterialId,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                            output.Add(new PlanarSurface(lip.Plane,lip.Region,face.MaterialId,group,face.FloorIndex,lip.Kind,_=>new Color(seed,0,.25f,1)));
                        }
                        projected.Add(loop);
                    }
                    output.Add(new PlanarSurface(plane,new PolygonSet2D(projected),face.MaterialId,group,face.FloorIndex,
                        SurfaceKind.RoofDecoration,w=>{
                            float run=Vector3.Dot(w-origin,station);
                            return new Color(seed,clay ? (start+run)/(.52f*scale) : run/length,flat ? .68f : .84f,
                                (Vector3.Dot(w-frame.Origin,frame.AxisU)-sheetStart)/width);
                        }));
                }
            }
        }

        static float Grain(int col,int row,int salt)
        {
            unchecked
            {
                uint h=(uint)(col*73856093 ^ row*19349663 ^ salt);
                h^=h>>16;h*=0x7feb352du;h^=h>>15;
                return (h&65535)/65535f;
            }
        }

        void AddShingles(Paths64 outline,PlaneData frame,float start,int row,float left,float right,float scale,float pitch,
            PlanarSurface face,List<PlanarSurface> output,string group,bool shingledRidge,Vector2 verges,List<SlateEdgeSection> slateEdges)
        {
            bool wood=finish==Finish.SplitWood;
            float width=(wood ? .57f : 1.14f)*scale;
            float offset=(row&1)*.5f;
            float Joint(int index)=>(index+offset+(wood ? .53f : .08f)*(Grain(index,row,73)-.5f))*width;
            for(int col=Mathf.FloorToInt(left/width-offset)-1;col<=Mathf.CeilToInt(right/width-offset);col++)
            {
                float x=Joint(col)+.009f, end=Joint(col+1)-.009f;
                float shade=Grain(col,row,113);
                float foot=start+(Grain(col,row,47)-.5f)*(wood ? .28f : .04f)*scale;
                float height=(wood ? .115f+.045f*shade : .044f+.015f*shade)*scale;
                float length=pitch+(wood ? .36f : .30f)*scale;
                var shape=new Path64();
                void Corner(float u,float v)=>shape.Add(GeometryMath.Point(new Vector2(u,foot+v)));
                float span=end-x;
                if(wood)
                {
                    // A sawn-square butt with the occasional split following the fibres uphill.
                    Corner(x,0);
                    if(Grain(col,row,389)>.57f)
                    {
                        float split=x+span*(.28f+.43f*shade);
                        Corner(split,0);Corner(split+.025f*span,.19f*scale);Corner(split+.085f*span,0);
                    }
                    Corner(end,(Grain(col,row,861)-.5f)*.095f*scale);
                }
                else
                {
                    // Broad shoulder cuts give each thin stone a short, shield-shaped toe.
                    Corner(x,.24f*scale);Corner(x+span*.24f,.04f*scale);
                    Corner(x+span*.42f,0);Corner(x+span*.73f,.018f*scale);Corner(end,.24f*scale);
                }
                Corner(end,length);Corner(x,length);
                var cut=Clipper.Intersect(outline,new Paths64{shape},FillRule.NonZero);
                if(cut.Count==0)continue;
                var run=frame.AxisV*length-Vector3.up*height;
                // Lift vertically so neighbouring slopes still meet at the same ridge in plan.
                float clearance=wood ? (shingledRidge ? .025f : .009f) : .035f*scale/Mathf.Max(.35f,frame.Normal.y);
                var top=new PlaneData(frame.Origin+frame.AxisV*foot+Vector3.up*(height+clearance),
                    frame.AxisU,run,Vector3.Cross(frame.AxisU,run).normalized);
                var lifted=new Paths64();
                foreach(var path in cut)
                {
                    var loop=new Path64();
                    foreach(var point in path)
                    {
                        var uv=GeometryMath.Vector(point);
                        if(shingledRidge)
                        {
                            // Stagger the exposed ends of overlapping courses so their vertical
                            // faces don't occupy the same plane when viewed along the gable.
                            float projection=(.055f+.016f*(row&1)+.006f*shade)*scale;
                            if(Mathf.Abs(uv.x-verges.x)<.0005f)uv.x-=projection;
                            else if(Mathf.Abs(uv.x-verges.y)<.0005f)uv.x+=projection;
                            if(Mathf.Abs(uv.y)<.0005f)uv.y-=projection;
                        }
                        loop.Add(GeometryMath.Point(new Vector2(uv.x,(uv.y-foot)*run.magnitude/length)));
                    }
                    lifted.Add(loop);
                    for(int i=0;i<loop.Count;i++)
                    {
                        var a=GeometryMath.Vector(loop[i]);var b=GeometryMath.Vector(loop[(i+1)%loop.Count]);
                        if(wood && a.y>.32f*scale && b.y>.32f*scale)continue;
                        var u=top.Unproject(a);var v=top.Unproject(b);
                        var normal=Vector3.Cross(v-u,Vector3.up);
                        if(normal.sqrMagnitude<.000001f)continue;
                        // The course plane uses U x V as its outward normal. Positive
                        // contours keep the material on their left in that plane.
                        if(Vector3.Dot(Vector3.Cross(v-u,top.Normal),normal)<0)normal=-normal;
                        var baseU=u-Vector3.up*height;
                        var baseV=v-Vector3.up*height;
                        if(!wood)
                        {
                            var pa=GeometryMath.Vector(path[i]);
                            var pb=GeometryMath.Vector(path[(i+1)%path.Count]);
                            baseU=frame.Unproject(pa);
                            baseV=frame.Unproject(pb);
                            if(OnRoofBoundary(pa,pb,outline))
                            {
                                SlateEdgeSection.Include(slateEdges,u,v,baseV,baseU,normal.normalized,face.FloorIndex);
                                continue;
                            }
                        }
                        var edge=GeometryMath.Patch(new[]{u,v,baseV,baseU},
                            normal.normalized,face.MaterialId,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                        output.Add(new PlanarSurface(edge.Plane,edge.Region,face.MaterialId,group,face.FloorIndex,
                            SurfaceKind.RoofDecoration,_=>new Color(shade,0,.25f,1)));
                    }
                }
                output.Add(new PlanarSurface(top,new PolygonSet2D(lifted),face.MaterialId,group,face.FloorIndex,
                    SurfaceKind.RoofDecoration,w=>new Color(shade,Mathf.Clamp01(top.Project(w).y/run.magnitude),.62f,1)));
            }
        }

        static bool OnRoofBoundary(Vector2 a,Vector2 b,Paths64 outline)
        {
            foreach(var contour in outline)
            for(int i=0;i<contour.Count;i++)
            {
                var p=GeometryMath.Vector(contour[i]);
                var edge=GeometryMath.Vector(contour[(i+1)%contour.Count])-p;
                if(edge.sqrMagnitude<1e-10f)continue;
                var normal=Vector2.Perpendicular(edge).normalized;
                if(Mathf.Abs(Vector2.Dot(a-p,normal))<.0003f && Mathf.Abs(Vector2.Dot(b-p,normal))<.0003f)return true;
            }
            return false;
        }

        // Take the outline of all slate ends in this vertical plane. Courses overlap
        // on one side of a verge; two roof slopes can meet on opposite sides of a hip.
        sealed class SlateEdgeSection
        {
            readonly PlaneData plane;
            readonly int floor;
            readonly Paths64 front=new(),back=new();

            SlateEdgeSection(Vector3 origin,Vector3 normal,int floor)
            {
                // Sweep along the edge so each band follows a single piece of the stepped profile.
                plane=new PlaneData(origin,Vector3.up,Vector3.Cross(normal,Vector3.up),normal);
                this.floor=floor;
            }

            public static void Include(List<SlateEdgeSection> sections,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int floor)
            {
                SlateEdgeSection section=null;
                foreach(var other in sections)
                {
                    if(other.floor==floor && Mathf.Abs(Vector3.Dot(other.plane.Normal,normal))>.999999f &&
                        Mathf.Abs(Vector3.Dot(a-other.plane.Origin,other.plane.Normal))<.0003f &&
                        Mathf.Abs(Vector3.Dot(b-other.plane.Origin,other.plane.Normal))<.0003f)
                    { section=other;break; }
                }
                if(section==null){section=new SlateEdgeSection(a,normal,floor);sections.Add(section);}
                var plane=section.plane;
                var quad=new Path64{GeometryMath.Point(plane.Project(a)),GeometryMath.Point(plane.Project(b)),
                    GeometryMath.Point(plane.Project(c)),GeometryMath.Point(plane.Project(d))};
                if(Clipper.Area(quad)<0)quad.Reverse();
                (Vector3.Dot(normal,plane.Normal)>0 ? section.front : section.back).Add(quad);
            }

            public void Emit(string material,string group,List<PlanarSurface> output)
            {
                Add(front,back,plane.Normal);
                Add(back,front,-plane.Normal);
                void Add(Paths64 faces,Paths64 opposite,Vector3 normal)
                {
                    if(faces.Count==0)return;
                    var visible=Clipper.Difference(faces,opposite,FillRule.NonZero);
                    // Course intersections can leave almost coincident vertices along the deck.
                    visible=Clipper.SimplifyPaths(visible,GeometryMath.Scale*.0001);
                    var side=new PlaneData(plane.Origin,plane.AxisU,plane.AxisV,normal);
                    foreach(var triangle in GeometryMath.TriangulateBands(visible))
                        output.Add(new PlanarSurface(side,GeometryMath.Region(triangle),material,group,floor,
                            SurfaceKind.RoofDecoration,_=>new Color(.5f,0,.25f,1)));
                }
            }
        }

        // Cover the clipped ends of the last course at the common peak.
        static void CloseCrown(BuildingPartResult source,BuildingPart part,CoreOccupancyData core,List<PlanarSurface> result)
        {
            var peak=part.Center+part.AxisY*part.RidgeHeight;
            foreach(var face in source.Surfaces)
            {
                if(face.Kind!=SurfaceKind.Roof || face.Plane.Normal.y<=.01f || face.Region.IsEmpty)continue;
                var normal=face.Plane.Normal;
                float slope=Mathf.Sqrt(Mathf.Max(0,1-normal.y*normal.y))/normal.y;
                float radius=Mathf.Min(.39f,part.Width*.09f);
                var center=peak+part.AxisY*(.155f-radius*slope);
                Vector3 Rim(int j)=>center+radius*(part.AxisX*Mathf.Cos(j*Mathf.PI/6)+part.AxisZ*Mathf.Sin(j*Mathf.PI/6));
                var tip=peak+part.AxisY*.20f;
                for(int j=0;j<12;j++)
                {
                    var a=Rim(j);var b=Rim(j+1);
                    var n=Vector3.Cross(tip-a,b-a).normalized;
                    if(n.y<0)n=-n;
                    var triangle=GeometryMath.Patch(new[]{a,tip,b},n,"roof:"+part.Id,"Crown "+part.Id,
                        face.FloorIndex,SurfaceKind.RoofDecoration);
                    var region=triangle.Region;
                    if(core!=null)region=new PolygonSet2D(Clipper.Difference(region.CopyPaths(),
                        core.RoofSection(triangle.Plane,part),FillRule.NonZero));
                    result.Add(new PlanarSurface(triangle.Plane,region,triangle.MaterialId,triangle.GroupId,triangle.FloorIndex,
                        SurfaceKind.RoofDecoration,_=>new Color(.5f,1,.75f,1)));
                }
                return;
            }
        }

        void AddSharedCaps(PlanarSurface face,Paths64 paths,Dictionary<(Vector3Int,Vector3Int),Vector3> joins,
            BuildingPart part,float scale,PlaneData frame,List<ProfileEdge> edges,List<PlanarSurface> result)
        {
            foreach(var path in paths)for(int i=0;i<path.Count;i++)
            {
                var a=face.Plane.Unproject(GeometryMath.Vector(path[i]));
                var b=face.Plane.Unproject(GeometryMath.Vector(path[(i+1)%path.Count]));
                var ka=Vector3Int.RoundToInt(a*1000);var kb=Vector3Int.RoundToInt(b*1000);
                if(ka==kb)continue;
                bool swap=ka.x!=kb.x ? ka.x>kb.x : ka.y!=kb.y ? ka.y>kb.y : ka.z>kb.z;
                var key=swap ? (kb,ka) : (ka,kb);
                if(!joins.TryGetValue(key,out var adjacent)){joins[key]=face.Plane.Normal;continue;}
                if(Vector3.Dot(adjacent,face.Plane.Normal)>.999999f)continue;
                if(a.y>b.y)(a,b)=(b,a);
                var axis=(b-a).normalized;
                // Recess the end face just inside a free verge so it cannot flicker
                // against the coplanar end of a tile or a metal rib.
                float recess=Mathf.Min(.005f*scale,Vector3.Distance(a,b)*.05f);
                var endA=frame.Project(a);
                var endB=frame.Project(b);
                if(edges.Exists(edge=>edge.Contains(endA) && Vector3.Dot(edge.Outward,axis)<-.01f))a+=axis*recess;
                if(edges.Exists(edge=>edge.Contains(endB) && Vector3.Dot(edge.Outward,axis)>.01f))b-=axis*recess;
                var normal=(adjacent+face.Plane.Normal).normalized;
                var side=Vector3.Cross(axis,normal).normalized;
                bool cone=part.Kind==BuildingPartKind.ConeRoof;
                // The small facets around a cone approximate a curved surface, not a series of hips.
                if(cone && Vector3.Dot(adjacent,face.Plane.Normal)>.95f)continue;
                bool metal=finish==Finish.StandingSeam;
                float radius=(cone ? .095f : finish==Finish.FlatClay ? .125f : .15f)*scale;
                float rise=(metal ? .075f : finish==Finish.FlatClay ? .10f : .145f)*scale;
                int facets=metal ? 2 : 6;
                int count=metal ? 1 : Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a,b)/(.61f*scale)),1,96);
                float taper=metal ? 1f : .85f;
                string group="Ridge caps "+part.Id;

                // In a section perpendicular to the ridge, the two roof planes form
                // the seat. Each toe touches its own slope, even on an asymmetric hip.
                float slopeA=-Vector3.Dot(side,adjacent)/Vector3.Dot(normal,adjacent);
                float slopeB=-Vector3.Dot(side,face.Plane.Normal)/Vector3.Dot(normal,face.Plane.Normal);
                var arch=new Vector3[facets+1];
                for(int j=0;j<=facets;j++)
                {
                    float angle=Mathf.PI*j/facets;
                    float x=radius*Mathf.Cos(angle);
                    float seat=Mathf.Min(x*slopeA,x*slopeB);
                    arch[j]=side*x+normal*(seat+rise*Mathf.Sin(angle));
                }
                for(int k=0;k<count;k++)
                {
                    var lo=Vector3.Lerp(a,b,k/(float)count);
                    var hi=Vector3.Lerp(a,b,(k+1f)/count);
                    var color=metal ? new Color(.5f,.5f,.84f,1) : new Color(Mathf.Repeat(k*.618f,1f),1,.75f,1);
                    void Panel(Vector3[] corners,Vector3 outward)
                    {
                        var patch=GeometryMath.Patch(corners,outward,face.MaterialId,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                        result.Add(new PlanarSurface(patch.Plane,patch.Region,face.MaterialId,group,face.FloorIndex,patch.Kind,_=>color));
                    }
                    for(int j=0;j<facets;j++)
                    {
                        var u=arch[j];var v=arch[j+1];
                        var p=lo+u;var q=lo+v;
                        var r=hi+v*taper;var t=hi+u*taper;
                        var outward=Vector3.Cross(q-p,t-p).normalized;
                        if(Vector3.Dot(outward,normal)<0)outward=-outward;
                        Panel(new[]{p,q,r,t},outward);
                        if(k==0)Panel(new[]{lo,p,q},-axis);
                        else Panel(new[]{lo+u*taper,lo+v*taper,q,p},-axis);
                        if(k==count-1)Panel(new[]{hi,r,t},axis);
                    }
                }
            }
        }
    }
}
