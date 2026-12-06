using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
{
    // Baked into one decoration mesh per roof. The structural shell still owns all collision.
    internal sealed class LaidRoofCourses : ISurfaceMaterialGenerator
    {
        internal enum Finish { Clay, SplitWood, Slate }
        readonly Finish finish;
        public LaidRoofCourses(Finish finish){this.finish=finish;}
        public string Id => finish switch { Finish.Clay=>"laid-clay", Finish.SplitWood=>"split-wood", _=>"cut-slate" };
        const float Lip=.073f;

        public BuildingPartResult Generate(BuildingPartResult source,BuildingPart part,CoreOccupancyData core)
        {
            var result=new List<PlanarSurface>(source.Surfaces);
            string material="roof:"+part.Id, group="Tile courses "+part.Id;
            // Bound the course count on exceptionally large authoring scales.
            float scale=Mathf.Max(1f,Mathf.Max(part.Width,Mathf.Max(part.Length,part.RidgeHeight))/42f);
            bool clay=finish==Finish.Clay;
            bool shingledRidge=finish==Finish.SplitWood && part.Kind==BuildingPartKind.AdjustableRidgeRoof;
            float back=-part.Length*.5f,front=part.Length*.5f;
            if(shingledRidge && part.WallOutline!=null)
            {
                var rim=HousePlanGeometry.RidgeEaves(HousePlanGeometry.Walls(part),(part.Width-part.WallWidth)*.5f,
                    (part.Length-part.WallLength)*.5f,part.RidgeBackInset,part.RidgeFrontInset);
                HousePlanGeometry.BoundsOf(rim,out var min,out var max);
                back=min.y;front=max.y;
            }
            float pitch=scale*(finish switch { Finish.SplitWood=>.95f, Finish.Slate=>.60f, _=>.74f });
            var joins=clay ? new Dictionary<(Vector3Int,Vector3Int),Vector3>() : null;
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
                if(clay)AddSharedCaps(face,paths,joins,part,result);
                float low=float.PositiveInfinity,high=float.NegativeInfinity,left=float.PositiveInfinity,right=float.NegativeInfinity;
                foreach(var path in paths)for(int i=0;i<path.Count;i++)
                {
                    var p=frame.Project(face.Plane.Unproject(GeometryMath.Vector(path[i])));
                    path[i]=GeometryMath.Point(p);
                    low=Mathf.Min(low,p.y);high=Mathf.Max(high,p.y);left=Mathf.Min(left,p.x);right=Mathf.Max(right,p.x);
                }
                // Use the eave datum on both triangles of a hip, including after a room cuts the roof.
                for(int row=Mathf.FloorToInt((low+.0001f)/pitch);row<Mathf.CeilToInt((high-.0001f)/pitch);row++)
                {
                    float start=row*pitch;
                    if(!clay)
                    {
                        AddShingles(paths,frame,start,row,left,right,scale,pitch,face,result,group,shingledRidge,verges,slateEdges);
                        continue;
                    }
                    var band=new Paths64{GeometryMath.Rectangle(left-1,right+1,start,start+pitch)};
                    var cut=Clipper.Intersect(paths,band,FillRule.NonZero);
                    if(cut.Count==0)continue;
                    var run=uphill*pitch-Vector3.up*Lip;
                    var foot=eave+uphill*start+Vector3.up*(Lip+.008f);
                    var top=new PlaneData(foot,across,run,Vector3.Cross(across,run).normalized);
                    var lifted=new Paths64();
                    float seed=Mathf.Repeat(row*.381966f,1);
                    foreach(var path in cut)
                    {
                        var loop=new Path64();
                        for(int i=0;i<path.Count;i++)
                        {
                            var a=GeometryMath.Vector(path[i]);
                            var b=GeometryMath.Vector(path[(i+1)%path.Count]);
                            loop.Add(GeometryMath.Point(new Vector2(a.x,(a.y-start)*run.magnitude/pitch)));
                            if(Mathf.Abs(a.y-start)>.0001f || Mathf.Abs(b.y-start)>.0001f || Mathf.Abs(b.x-a.x)<.001f)continue;
                            var u=foot+across*a.x;var v=foot+across*b.x;
                            var lip=GeometryMath.Patch(new[]{u,v,v-Vector3.up*Lip,u-Vector3.up*Lip},
                                Vector3.ProjectOnPlane(-uphill,Vector3.up).normalized,material,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                            result.Add(new PlanarSurface(lip.Plane,lip.Region,material,group,face.FloorIndex,
                                SurfaceKind.RoofDecoration,_=>new Color(seed,0,.25f,1)));
                        }
                        lifted.Add(loop);
                    }
                    result.Add(new PlanarSurface(top,new PolygonSet2D(lifted),material,group,face.FloorIndex,
                        SurfaceKind.RoofDecoration,w=>new Color(seed,Mathf.Clamp01(top.Project(w).y/run.magnitude),.5f,1)));
                }
            }
            if(slateEdges!=null)
                foreach(var edge in slateEdges)edge.Emit(material,group,result);
            if(part.Kind==BuildingPartKind.ConeRoof)CloseCrown(source,part,core,result);
            return new BuildingPartResult(source.PartId,result,source.FloorIndex,new List<GeneratedSegment>(source.Segments),new List<GeneratedObject>(source.Objects));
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
                        core.Query.GetOuterPlaneSection(triangle.Plane).CopyPaths(),FillRule.NonZero));
                    result.Add(new PlanarSurface(triangle.Plane,region,triangle.MaterialId,triangle.GroupId,triangle.FloorIndex,
                        SurfaceKind.RoofDecoration,_=>new Color(.5f,1,.75f,1)));
                }
                return;
            }
        }

        static void AddSharedCaps(PlanarSurface face,Paths64 paths,Dictionary<(Vector3Int,Vector3Int),Vector3> joins,
            BuildingPart part,List<PlanarSurface> result)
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
                if(Vector3.Dot(adjacent,face.Plane.Normal)>.998f)continue;
                if(a.y>b.y)(a,b)=(b,a);
                var axis=(b-a).normalized;
                var normal=(adjacent+face.Plane.Normal).normalized;
                var side=Vector3.Cross(axis,normal).normalized;
                bool cone=part.Kind==BuildingPartKind.ConeRoof;
                float radius=cone ? .105f : .225f;
                int count=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a,b)/.84f),1,64);
                string group="Ridge caps "+part.Id;
                for(int k=0;k<count;k++)
                {
                    Vector3 lo=Vector3.Lerp(a,b,k/(float)count)+Vector3.up*.045f;
                    Vector3 hi=Vector3.Lerp(a,b,(k+1f)/count)+Vector3.up*.045f;
                    float seed=Mathf.Repeat(k*.618f,1f);
                    Vector3 Arch(float t)=>side*Mathf.Cos(t*Mathf.PI)+normal*Mathf.Sin(t*Mathf.PI);
                    for(int j=0;j<6;j++)
                    {
                        var start=Arch(j/6f);var end=Arch((j+1f)/6);
                        var p=lo+radius*start;var q=lo+radius*end;
                        var patch=GeometryMath.Patch(new[]{p,q,hi+end*(radius*.85f),hi+start*(radius*.85f)},
                            (start+end).normalized,face.MaterialId,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                        result.Add(new PlanarSurface(patch.Plane,patch.Region,face.MaterialId,group,face.FloorIndex,
                            SurfaceKind.RoofDecoration,_=>new Color(seed,1,.75f,1)));
                        var rim=GeometryMath.Patch(new[]{lo+start*(radius*.80f),lo+end*(radius*.80f),q,p},-axis,
                            face.MaterialId,group,face.FloorIndex,SurfaceKind.RoofDecoration);
                        result.Add(new PlanarSurface(rim.Plane,rim.Region,face.MaterialId,group,face.FloorIndex,
                            SurfaceKind.RoofDecoration,_=>new Color(seed,.4f,.75f,1)));
                    }
                }
            }
        }
    }
}
