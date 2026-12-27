using System.Linq;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class BuildingPartSolver
    {
        public static BuildingPartResult Solve(BuildingPart part,CoreOccupancyData core)
        {
            switch(part.Kind)
            {
                case BuildingPartKind.TaperedRoom:return FrameRoom(part,core,core.WallThickness,null,null);
                case BuildingPartKind.ConeRoof:return Cone(part,core,true);
                case BuildingPartKind.Balcony:return Balcony(part,core,true,core.WallThickness);
                case BuildingPartKind.GableCover:
                case BuildingPartKind.AdjustableRidgeRoof:return AdjustableRidge(part,core,true);
                default:throw new System.NotSupportedException("No solver for building part: "+part.Kind);
            }
        }
        public static List<BuildingPartResult> SolveAll(IReadOnlyList<BuildingPart> parts,CoreOccupancyData core)
        {var result=new List<BuildingPartResult>();foreach(var part in parts)result.Add(Solve(part,core));return result;}
        public static BuildingPartResult Preview(BuildingPart part,float wallThickness)
        {
            return part.Kind switch
            {
                BuildingPartKind.ConeRoof=>Cone(part,null,false,wallThickness),
                BuildingPartKind.Balcony=>Balcony(part,null,false,wallThickness),
                BuildingPartKind.TaperedRoom=>FrameRoom(part,null,wallThickness,null,null),
                BuildingPartKind.AdjustableRidgeRoof or BuildingPartKind.GableCover=>AdjustableRidge(part,null,false,wallThickness),
                _=>throw new System.NotSupportedException("No solver for building part: "+part.Kind)
            };
        }
        internal const float RoofDepth=.022f;
        internal const float PostWidth=.21f;
        const float BeamDepth=.24f;
        internal const float PavilionBeamBottom=RoofDepth+.11f+BeamDepth;
        internal static bool NeedsPost(Vector2 incoming,Vector2 outgoing)=>Vector2.Dot(incoming,outgoing)<.9999f;
        internal static float WingReach(float span)=>span<1.15f?0:span-.36f;

        internal static IReadOnlyList<PlanarSurface> UncutSlopes(BuildingPart part,float thickness) =>
            (part.Kind==BuildingPartKind.ConeRoof ? Cone(part,null,false,thickness,true) :
                AdjustableRidge(part,null,false,thickness,true)).Surfaces;

        // Defer thickness until all adjoining roof patches have been collected.
        static void AddRoofSurface(List<PlanarSurface> output,PlanarSurface top,CoreOccupancyData core,bool clip)
        {
            output.Add(top);
        }
        static RoofFootprint SealRoof(List<PlanarSurface> output,CoreOccupancyData core,bool clip,string group,BuildingPart part=null)
        {
            var authored=new Paths64();
            var visible=new Paths64();
            var tops=new List<PlanarSurface>();
            var originals=new List<PlanarSurface>();
            for(int i=0;i<output.Count;i++)
            {
                var face=output[i];
                if(face.GroupId!=group)continue;
                originals.Add(face);
                if(part!=null)
                {
                    var full=face.Region.CopyPaths();
                    authored.AddRange(VaultedCeiling.Plan(face.Plane,full));
                    if(clip)
                    {
                        var paths=Clipper.Difference(full,core.RoofSection(face.Plane,part),FillRule.NonZero);
                        face=new PlanarSurface(face.Plane,new PolygonSet2D(paths),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind);
                        output[i]=face;
                        visible.AddRange(VaultedCeiling.Plan(face.Plane,paths));
                    }
                }
                tops.Add(face);
            }
            var roof=part==null ? null : new RoofFootprint(authored,clip ? visible : authored);
            var vault=part?.Ceiling==CeilingSurface.Vault ? new VaultedCeiling(part,core) : null;
            var offset=Vector3.down*(part==null ? .12f : RoofDepth);
            for(int index=0;index<tops.Count;index++)
            {
                var top=tops[index];
                var bottomPlane=new PlaneData(top.Plane.Origin+offset,top.Plane.AxisU,top.Plane.AxisV,-top.Plane.Normal);
                var bottom=clip?Clipper.Difference(originals[index].Region.CopyPaths(),core.RoofSection(bottomPlane,part),FillRule.NonZero):top.Region.CopyPaths();
                if(vault!=null)bottom=vault.Line(originals[index],bottomPlane,bottom,output);
                output.Add(new PlanarSurface(bottomPlane,new PolygonSet2D(bottom),top.MaterialId,top.GroupId,top.FloorIndex,top.Kind));
                foreach(var path in top.Region.CopyPaths())for(int i=0;i<path.Count;i++)
                {
                    var p=top.Plane.Unproject(GeometryMath.Vector(path[i]));var q=top.Plane.Unproject(GeometryMath.Vector(path[(i+1)%path.Count]));
                    var delta=q-p;float length=delta.magnitude;if(length<.0001f)continue;var axis=delta/length;
                    var covered=new List<Vector2>();
                    foreach(var other in tops)
                    {
                        if(ReferenceEquals(other,top))continue;
                        foreach(var loop in other.Region.CopyPaths())for(int j=0;j<loop.Count;j++)
                        {
                            var a=other.Plane.Unproject(GeometryMath.Vector(loop[j]));var b=other.Plane.Unproject(GeometryMath.Vector(loop[(j+1)%loop.Count]));
                            if(Vector3.Cross(a-p,axis).sqrMagnitude>1e-8f||Vector3.Cross(b-p,axis).sqrMagnitude>1e-8f)continue;
                            float start=Mathf.Max(0,Mathf.Min(Vector3.Dot(a-p,axis),Vector3.Dot(b-p,axis)));
                            float end=Mathf.Min(length,Mathf.Max(Vector3.Dot(a-p,axis),Vector3.Dot(b-p,axis)));
                            if(end-start>.0001f)covered.Add(new Vector2(start,end));
                        }
                    }
                    covered.Sort((a,b)=>a.x.CompareTo(b.x));float cursor=0;
                    void Edge(float start,float end)
                    {
                        if(end-start<.0001f)return;var a=p+axis*start;var b=p+axis*end;
                        // A Boolean intersection is not an eave. Adding a rim here leaves an isolated strip below the cut.
                        if(roof!=null && roof.Removed.Count>0 && !roof.OnEave((a+b)*.5f))return;
                        // Clipper contours wind around the top face.  The offset points
                        // down into the slab, so its cross product faces inward; flip
                        // it to make the connecting face visible from outside (holes
                        // use the opposite winding and therefore face their opening).
                        var normal=Vector3.Cross(offset,b-a).normalized;
                        var edge=GeometryMath.Patch(new[]{a,b,b+offset,a+offset},normal,top.MaterialId,top.GroupId,top.FloorIndex,top.Kind);
                        var region=clip?Clipper.Difference(edge.Region.CopyPaths(),core.RoofSection(edge.Plane,part),FillRule.NonZero):edge.Region.CopyPaths();
                        output.Add(new PlanarSurface(edge.Plane,new PolygonSet2D(region),edge.MaterialId,edge.GroupId,edge.FloorIndex,edge.Kind));
                    }
                    foreach(var interval in covered){if(interval.x>cursor)Edge(cursor,interval.x);cursor=Mathf.Max(cursor,interval.y);}
                    Edge(cursor,length);
                }
            }
            vault?.Finish(output,!clip,roof.Authored);
            if(part!=null && part.SupportHeight>0)PavilionFrame(output,part,clip ? core : null);
            return roof;
        }

        // Work in house metres after resolving the block stretch. Posts reach the
        // storey datum, while the plates keep their section as the canopy moves.
        static void PavilionFrame(List<PlanarSurface> output,BuildingPart part,CoreOccupancyData core)
        {
            const float post=PostWidth, beam=.19f, depth=BeamDepth;
            const float top=BeamDepth-PavilionBeamBottom;
            var corners=HousePlanGeometry.Walls(part);
            Vector3 At(Vector2 point,float h)=>HousePlanGeometry.World(part,point,h);
            var up=part.AxisY;
            for(int i=0;i<corners.Length;i++)
            {
                var a=corners[i];
                var b=corners[(i+1)%corners.Length];
                var dir=(b-a).normalized;
                var previous=(a-corners[(i+corners.Length-1)%corners.Length]).normalized;
                if(NeedsPost(previous,dir))
                    Post(a);

                // Cantilever the tie beams to the dragged eaves, leaving posts fixed.
                if(part.WallOutline==null)
                {
                    float x=(part.Width-part.WallWidth)*.5f,z=(part.Length-part.WallLength)*.5f;
                    float Extension(Vector2 d)=>d.x<-.5f ? x+part.LeftExtension : d.x>.5f ? x+part.RightExtension :
                        d.y<0 ? z+part.BackExtension : z+part.FrontExtension;
                    a-=dir*Extension(-dir);
                    b+=dir*Extension(dir);
                }
                float y=top-depth*.5f;
                // Offset the longitudinal pair vertically at the lap.
                if(Mathf.Abs(dir.y)>.5f)y+=.012f;
                Member(At(a,y),At(b,y),up,depth,beam);
            }

            if(part.WallOutline==null && part.RidgeHeight>0)
            {
                float z=part.WallLength*.5f;
                void OuterBay(float sign,float span)
                {
                    float reach=WingReach(span);
                    if(reach<=0)return;
                    float x=sign*(part.WallWidth*.5f+reach);
                    Member(At(new Vector2(x,-z),top-depth*.5f+.012f),At(new Vector2(x,z),top-depth*.5f+.012f),up,depth,beam);
                    foreach(float end in new[]{-z,z})
                    {
                        var point=new Vector2(x,end);
                        Post(point);
                    }
                }
                float overhang=(part.Width-part.WallWidth)*.5f;
                OuterBay(-1,overhang+part.LeftExtension);
                OuterBay(1,overhang+part.RightExtension);
            }

            // Posts belong to the occupied storey, beams to the overhead cutaway.
            void Post(Vector2 point) => Member(At(point,-part.SupportHeight),At(point,top-depth),
                part.AxisX,post,post,SurfaceKind.PavilionPost);

            void Member(Vector3 a,Vector3 b,Vector3 across,float width,float height,SurfaceKind kind=SurfaceKind.Roof)
            {
                if((b-a).sqrMagnitude<1e-6f)return;
                var axis=(b-a).normalized;
                var u=across*(width*.5f);
                var v=Vector3.Cross(axis,across)*(height*.5f);
                var center=(a+b)*.5f;
                var half=(b-a)*.5f;
                void Face(Vector3 offset,Vector3 s,Vector3 t)
                {
                    var p=center+offset;
                    var face=GeometryMath.Patch(new[]{p-s-t,p+s-t,p+s+t,p-s+t},offset.normalized,
                        (kind==SurfaceKind.PavilionPost?"post:":"timber:")+part.Id,(kind==SurfaceKind.PavilionPost ? "Pavilion posts " : "Pavilion frame ")+part.Id,
                        kind==SurfaceKind.PavilionPost ? part.FloorIndex : part.FloorIndex+1,kind);
                    var region=face.Region;
                    if(core!=null)
                        region=new PolygonSet2D(Clipper.Difference(region.CopyPaths(),core.RoofSection(face.Plane,part),FillRule.NonZero));
                    if(region.IsEmpty)return;
                    var lateral=Vector3.Cross(face.Plane.Normal,axis);
                    Color Grain(Vector3 point)=>new Color(Vector3.Dot(point-a,axis),Vector3.Dot(point-a,lateral),3,-1);
                    output.Add(new PlanarSurface(face.Plane,region,face.MaterialId,face.GroupId,face.FloorIndex,face.Kind,Grain));
                }
                Face(u,v,half);Face(-u,half,v);
                Face(v,half,u);Face(-v,u,half);
                Face(half,u,v);Face(-half,v,u);
            }
        }
        internal const float DefaultWallThickness=.1f;

        static BuildingPartResult Balcony(BuildingPart part,CoreOccupancyData core,bool clip,float wallThickness)
        {
            var surfaces=new List<PlanarSurface>();
            var deck=HousePlanGeometry.BalconyOutline(HousePlanGeometry.Walls(part),wallThickness,part.Length,part.RidgeBackInset,part.LeftExtension,part.RightExtension);
            var corners=deck.Select(p=>HousePlanGeometry.World(part,p,.1f)).ToArray();
            var patch=GeometryMath.Patch(corners,Vector3.up,"roof:"+part.Id,"Balcony "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
            var region=clip?Clipper.Difference(patch.Region.CopyPaths(),core.Query.GetOuterPlaneSection(patch.Plane,part.FloorIndex).CopyPaths(),FillRule.NonZero):patch.Region.CopyPaths();
            AddRoofSurface(surfaces,new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,patch.FloorIndex,patch.Kind),core,clip);
            SealRoof(surfaces,core,clip,"Balcony "+part.Id);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
        }
        static BuildingPartResult AdjustableRidge(BuildingPart part,CoreOccupancyData core,bool clip,float previewWallThickness=0f,bool slopesOnly=false)
        {
            if(part.Kind!=BuildingPartKind.GableCover &&
                (part.SupportHeight>0 || part.FrontExtension!=0 || part.BackExtension!=0 || part.RidgeFrontInset<0 || part.RidgeBackInset<0 ||
                part.WallOutline!=null || part.LeftExtension!=0 || part.RightExtension!=0))
                return PolygonRidge(part,core,clip,clip?core.WallThickness:previewWallThickness,slopesOnly);
            var surfaces=new List<PlanarSurface>();float x=part.Width*.5f,z=part.Length*.5f;
            float nearZ=-z+Mathf.Min(part.RidgeBackInset,part.Length);
            float farZ=z-Mathf.Min(part.RidgeFrontInset,part.Length);
            if(nearZ>farZ)nearZ=farZ=(nearZ+farZ)*.5f;
            Vector3 World(float px,float py,float pz)=>part.Center+part.AxisX*px+part.AxisY*py+part.AxisZ*pz;
            var a=World(-x,0,-z);var b=World(x,0,-z);var c=World(x,0,z);var d=World(-x,0,z);
            var near=World(0,part.RidgeHeight,nearZ);var far=World(0,part.RidgeHeight,farZ);
            void Face(Vector3 p,Vector3 q,Vector3 r)
            {
                var normal=Vector3.Cross(q-p,r-p);if(normal.sqrMagnitude<1e-10f)return;
                normal.Normalize();if(normal.y<0)normal=-normal;
                var patch=GeometryMath.Patch(new[]{p,q,r},normal,"roof:"+part.Id,"Adjustable roof "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
                surfaces.Add(patch);
            }
            Face(a,near,far);Face(a,far,d);Face(b,c,far);Face(b,far,near);
            // An inset ridge has an end roof slope. Once it reaches the eave,
            // the gable wall below closes that end instead of a roof triangle.
            if(nearZ>-z+.00001f)Face(a,b,near);
            if(farZ<z-.00001f)Face(d,far,c);
            if(slopesOnly)return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
            var roof=SealRoof(surfaces,core,clip,"Adjustable roof "+part.Id,part);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1,roof:roof);
        }
        static BuildingPartResult Cone(BuildingPart part,CoreOccupancyData core,bool clip,float previewWallThickness=0f,bool slopesOnly=false)
        {
            var surfaces=new List<PlanarSurface>();
            var peak=part.Center+part.AxisY*part.RidgeHeight;
            float thickness=clip?core.WallThickness:previewWallThickness;
            var eaves=BaseConeEaves(part,thickness);
            if(part.ConeRadiusScale!=1f)
                for(int i=0;i<eaves.Length;i++)eaves[i]=part.Center+(eaves[i]-part.Center)*part.ConeRadiusScale;
            var apexXZ=new Vector2(peak.x,peak.z);
            bool radial=true;
            for(int i=0;i<eaves.Length;i++)
            {
                var a=eaves[i];var b=eaves[(i+1)%eaves.Length];
                if((b.x-a.x)*(peak.z-a.z)-(b.z-a.z)*(peak.x-a.x)<=0){radial=false;break;}
            }
            if(radial)
            {
                for(int i=0;i<eaves.Length;i++)Face(eaves[i],peak,eaves[(i+1)%eaves.Length]);
            }
            else
            {
                // A single triangle fan would bridge re-entrant walls (e.g. a U-shaped room).
                // Constrain the roof to the eaves and join the slopes along shared interior edges.
                var outline=new Path64(eaves.Select(v=>GeometryMath.Point(new Vector2(v.x,v.z))));
                var center=GeometryMath.Point(apexXZ);
                foreach(var triangle in GeometryMath.Triangulate(GeometryMath.Region(outline)))
                {
                    var a=GeometryMath.Vector(triangle[0]);var b=GeometryMath.Vector(triangle[1]);var c=GeometryMath.Vector(triangle[2]);
                    if(Clipper.PointInPolygon(center,triangle)==PointInPolygonResult.IsOutside)Slope(a,b,c);
                    else {Slope(a,b,apexXZ);Slope(b,c,apexXZ);Slope(c,a,apexXZ);}
                }
            }
            if(slopesOnly)return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1);
            var roof=SealRoof(surfaces,core,clip,"Cone roof "+part.Id,part:part);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex+1,radialEaves:radial ? eaves : null,roof:roof);

            Vector3 Lift(Vector2 p)
            {
                var point=new Vector3(p.x,part.Center.y,p.y);
                if((p-apexXZ).sqrMagnitude<1e-10f)return peak;
                float nearest=float.PositiveInfinity;
                for(int i=0;i<eaves.Length;i++)
                {
                    var a=eaves[i];var edge=eaves[(i+1)%eaves.Length]-a;
                    float t=Mathf.Clamp01(Vector3.Dot(point-a,edge)/edge.sqrMagnitude);
                    nearest=Mathf.Min(nearest,(point-a-edge*t).sqrMagnitude);
                }
                if(nearest<1e-9f)return point;
                float d=Mathf.Sqrt(nearest);
                return point+Vector3.up*(part.RidgeHeight*d/(d+Vector2.Distance(p,apexXZ)));
            }

            void Slope(Vector2 a,Vector2 b,Vector2 c)
            {
                if(Mathf.Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))<1e-7f)return;
                var inner=Lift((a+b+c)/3f);
                void Side(Vector2 u,Vector2 v)
                {
                    var mid=Lift((u+v)*.5f);
                    Face(Lift(u),inner,mid);
                    Face(mid,inner,Lift(v));
                }
                Side(a,b);Side(b,c);Side(c,a);
            }

            void Face(Vector3 p,Vector3 summit,Vector3 q)
            {
                var normal=Vector3.Cross(summit-p,q-p).normalized;
                if(normal.y<0)normal=-normal;
                var patch=GeometryMath.Patch(new[]{p,summit,q},normal,"roof:"+part.Id,"Cone roof "+part.Id,part.FloorIndex+1,SurfaceKind.Roof);
                surfaces.Add(patch);
            }
        }

        internal static Vector3[] BaseConeEaves(BuildingPart part,float wallThickness)
        {
            const float overhang=.35f;
            if(part.WallOutline!=null)
            {
                var plan=HousePlanGeometry.Expand(HousePlanGeometry.Walls(part),wallThickness+overhang);
                return plan.Select(p=>HousePlanGeometry.World(part,p)).ToArray();
            }
            // The polygon's inscribed circle must cover the outer-wall corners,
            // including a small overhang; a 12-gon is narrower between vertices.

            float halfWidth=part.WallWidth*.5f+wallThickness+overhang;
            float halfLength=part.WallLength*.5f+wallThickness+overhang;
            float coverRadius=Mathf.Sqrt(halfWidth*halfWidth+halfLength*halfLength)/Mathf.Cos(Mathf.PI/12f);
            float radius=Mathf.Max(Mathf.Max(part.Width,part.Length)*.6f,coverRadius);
            var ring=new Vector3[12];
            for(int i=0;i<ring.Length;i++)
            {
                float angle=2*Mathf.PI*i/ring.Length;
                ring[i]=part.Center+radius*(part.AxisX*Mathf.Cos(angle)+part.AxisZ*Mathf.Sin(angle));
            }
            return ring;
        }
        internal const float FrameCeilingFraction=.6f;

        // Same box indexing as GeometryMath.Section. At a triangular crown the top
        // pairs coincide; the section hull naturally reduces them to a ridge.
        internal static Vector3[] FrameCorners(BuildingPart part,float margin=0)
        {
            var corners=new Vector3[8];
            for(int i=0;i<8;i++)
            {
                bool top=(i&2)!=0;
                float halfWidth=(top?part.WallWidth:part.Width)*.5f+margin;
                corners[i]=part.Center+part.AxisX*((i&1)==0?-halfWidth:halfWidth)
                    +part.AxisZ*((i&4)==0?-.5f*part.Length-margin:.5f*part.Length+margin)
                    +part.AxisY*(top?part.RidgeHeight:0);
            }
            return corners;
        }

        internal static BuildingPartResult FrameRoom(BuildingPart part,CoreOccupancyData core,float thickness,
            IReadOnlyList<Opening> openings,IReadOnlyList<Opening> floorCuts)
        {
            var surfaces=new List<PlanarSurface>();
            var corners=FrameCorners(part);
            var basePath=new Path64();
            foreach(int i in new[]{0,1,5,4})basePath.Add(GeometryMath.Point(new Vector2(corners[i].x,corners[i].z)));
            float top=part.Center.y+FloorCeilingSolver.FloorTopOffset;
            var floorRegion=GeometryMath.Region(basePath);
            if(core!=null)
            {
                var shared=new Paths64();
                foreach(var band in core.Floors)
                    if(band.FloorIndex==part.FloorIndex && Mathf.Abs(band.BottomY-part.Center.y)<.001f)
                        shared.AddRange(band.InnerRegion.CopyPaths());
                foreach(var frame in core.Frames)
                {
                    if(frame.FloorIndex!=part.FloorIndex || string.CompareOrdinal(frame.Id,part.Id)>=0)continue;
                    // These coordinates are in world XZ, like the core floor contours.
                    var plane=new PlaneData(Vector3.up*part.Center.y,Vector3.right,Vector3.forward,Vector3.up);
                    var footprint=GeometryMath.Section(plane,FrameCorners(frame),true);
                    if(footprint.Count>=3)shared.Add(footprint);
                }
                if(shared.Count>0)floorRegion=new PolygonSet2D(Clipper.Difference(floorRegion.CopyPaths(),shared,FillRule.NonZero));
            }
            var stairCuts=floorCuts??System.Array.Empty<Opening>();
            float soffit=top-.12f;
            string floorGroup="Frame floor "+part.Id, floorMaterial="floor:"+part.Id;
            var soffitPlane=new PlaneData(Vector3.up*soffit,Vector3.right,Vector3.forward,Vector3.up);
            var lowerAir=core?.Interiors.StoreySection(soffitPlane,part.FloorIndex-1,side:-1);
            if(lowerAir!=null && lowerAir.Count>0)
            {
                // The walking face stops at the inner wall. Its underside must reach the
                // surrounding shell, where the wall planes meet it at a different height.
                var floorPlan=floorRegion.CopyPaths();
                var reach=Clipper.InflatePaths(floorPlan,(thickness+.005f)*GeometryMath.Scale,
                    JoinType.Miter,EndType.Polygon);
                var contact=Clipper.InflatePaths(Clipper.Union(lowerAir,FillRule.NonZero),
                    .002f*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                var shoulder=Clipper.Intersect(reach,contact,FillRule.NonZero);
                shoulder.AddRange(floorPlan);
                var underside=new PolygonSet2D(Clipper.Union(shoulder,FillRule.NonZero));
                FloorCeilingSolver.Slab(floorRegion,part.Center.y,top,floorMaterial,floorGroup,part.FloorIndex,
                    SurfaceKind.Floor,surfaces,stairCuts,emitBottom:false);
                FloorCeilingSolver.Slab(underside,soffit,part.Center.y,floorMaterial,floorGroup,part.FloorIndex,
                    SurfaceKind.Floor,surfaces,stairCuts,emitTop:false,ceilingUnderside:"ceilingBelow:"+part.Id);
                var lip=Clipper.Difference(underside.CopyPaths(),floorPlan,FillRule.NonZero);
                if(lip.Count>0)
                {
                    var cap=new List<PlanarSurface>();
                    FloorCeilingSolver.Slab(new PolygonSet2D(lip),soffit,part.Center.y,floorMaterial,floorGroup,
                        part.FloorIndex,SurfaceKind.Floor,cap,stairCuts,emitBottom:false);
                    surfaces.AddRange(cap.Where(face=>face.Plane.Normal.y>.99f));
                }
            }
            else
                FloorCeilingSolver.Slab(floorRegion,soffit,top,floorMaterial,floorGroup,
                    part.FloorIndex,SurfaceKind.Floor,surfaces,stairCuts);

            if(part.Ceiling==CeilingSurface.FlatFrame)
            {
                var plan=new Path64();
                foreach(int i in new[]{0,1,5,4})
                {
                    var p=Vector3.Lerp(corners[i],corners[i+2],FrameCeilingFraction);
                    plan.Add(GeometryMath.Point(new Vector2(p.x,p.z)));
                }
                float y=part.Center.y+part.RidgeHeight*FrameCeilingFraction;
                var footprint=GeometryMath.Region(plan);
                int first=surfaces.Count;
                FloorCeilingSolver.Slab(footprint,y,y+.12f,"ceiling:"+part.Id,"Frame ceiling "+part.Id,
                    part.FloorIndex+1,SurfaceKind.Ceiling,surfaces,floorCuts??System.Array.Empty<Opening>());
                if(core!=null)core.Interiors.TrimSlab(surfaces,first,part.OwnerId,part.FloorIndex);
            }

            void Face(Vector3[] points,Vector3 normal,string group,SurfaceKind kind,string slot="wall")
            {
                var patch=GeometryMath.Patch(points,normal,slot+":"+part.Id,group+" "+part.Id,part.FloorIndex,kind);
                var region=patch.Region.CopyPaths();
                if(core!=null)
                {
                    bool lining=kind==SurfaceKind.InteriorWall;
                    var sample=new PlaneData(patch.Plane.Origin+normal*(lining ? -.0001f : .0001f),patch.Plane.AxisU,patch.Plane.AxisV,normal);
                    var cut=lining ? core.Interiors.Section(sample,part.OwnerId,part.FloorIndex) : core.Query.ForeignSection(sample,part.Id,part.FloorIndex);
                    if(!lining)cut.AddRange(core.Interiors.RoofSection(sample,null,part.OwnerId,part.FloorIndex));
                    region=Clipper.Difference(region,cut,FillRule.NonZero);
                }
                if(openings!=null)
                    foreach(var opening in openings)
                    {
                        var size=opening.Size;
                        size.z+=2*thickness/Mathf.Max(.001f,opening.LocalToWorld.MultiplyVector(Vector3.forward).magnitude);
                        var cut=GeometryMath.Section(patch.Plane,opening.Corners(size),true);
                        if(cut.Count>=3)region=Clipper.Difference(region,new Paths64{cut},FillRule.NonZero);
                    }
                if(core!=null && part.FloorIndex>0 && kind==SurfaceKind.ExteriorWall && region.Count>0)
                {
                    int level=part.FloorIndex-1;
                    var adjacentAir=core.Interiors.StoreySection(patch.Plane,level,side:1);
                    var inside=Clipper.Intersect(region,adjacentAir,FillRule.NonZero);
                    if(inside.Count>0)
                    {
                        region=Clipper.Difference(region,inside,FillRule.NonZero);
                        var lowerFrame=core.Frames.FirstOrDefault(frame=>frame.OwnerId==part.OwnerId && frame.FloorIndex==level);
                        string material="interiorWall:"+(lowerFrame?.Id ?? part.OwnerId);
                        var lining=new PlanarSurface(patch.Plane,new PolygonSet2D(inside),material,
                            "Frame storey return "+part.Id,level,SurfaceKind.InteriorWall);
                        surfaces.AddRange(CoreFinishRegions.AssignInteriorReturns(new[]{lining},core));
                    }
                }
                if(region.Count>0)surfaces.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(region),patch.MaterialId,patch.GroupId,part.FloorIndex,kind));
            }
            void Panel(int first,int second,int third,int fourth,Vector3 outward)
            {
                var points=part.WallWidth<.00001f && (corners[third]-corners[fourth]).sqrMagnitude<1e-10f ?
                    new[]{corners[first],corners[second],corners[third]} : new[]{corners[first],corners[second],corners[third],corners[fourth]};
                var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                if(Vector3.Dot(normal,outward)<0)normal=-normal;
                bool gable=Mathf.Abs(Vector3.Dot(normal,part.AxisZ))>.999f;
                Face(points,-normal,"Frame interior",SurfaceKind.InteriorWall,"interiorWall");
                var outer=new Vector3[points.Length];
                for(int i=0;i<points.Length;i++)outer[i]=points[i]+normal*thickness;
                Face(outer,normal,"Frame exterior",SurfaceKind.ExteriorWall);
                if(!gable)return;
                for(int i=0;i<points.Length;i++)
                {
                    int j=(i+1)%points.Length;
                    var edge=points[j]-points[i];
                    if(Mathf.Abs(edge.y)<.00001f)continue;
                    var outEdge=Vector3.Cross(edge,normal).normalized;
                    if(Vector3.Dot(outEdge,(points[i]+points[j])*.5f-(part.Center+part.AxisY*part.RidgeHeight*.4f))<0)outEdge=-outEdge;
                    Face(new[]{points[i],points[j],outer[j],outer[i]},outEdge,"Gable edge",SurfaceKind.ExteriorWall);
                }
                if(openings==null)return;
                // Cut a real jamb through the gable thickness, including triangular ends.
                var slab=new Vector3[8];
                for(int i=0;i<4;i++)
                {
                    int k=i<2 ? i : 5-i;
                    slab[k]=points[Mathf.Min(i,points.Length-1)];slab[k+4]=slab[k]+normal*thickness;
                }
                foreach(var opening in openings)
                {
                    var box=opening.Corners(opening.Size);
                    var middle=(box[0]+box[7])*.5f;
                    foreach(var indices in new[]{new[]{0,4,6,2},new[]{1,3,7,5},new[]{0,1,5,4},new[]{2,6,7,3}})
                    {
                        if(!opening.DrawJamb(indices))continue;
                        var a=box[indices[0]];var b=box[indices[1]];var c=box[indices[2]];
                        var n=Vector3.Cross(b-a,c-a).normalized;
                        if(n==Vector3.zero)continue;
                        if(Vector3.Dot(n,middle-a)<0)n=-n;
                        var patch=GeometryMath.Patch(new[]{a,b,c,box[indices[3]]},n,"wall:"+part.Id,"Frame jamb "+part.Id,part.FloorIndex,SurfaceKind.OpeningReveal);
                        var section=GeometryMath.Section(patch.Plane,slab,true);
                        var reveal=Clipper.Intersect(patch.Region.CopyPaths(),new Paths64{section},FillRule.NonZero);
                        if(core!=null)reveal=Clipper.Difference(reveal,core.Query.ForeignSection(patch.Plane,part.Id,part.FloorIndex),FillRule.NonZero);
                        if(reveal.Count>0)surfaces.Add(new PlanarSurface(patch.Plane,new PolygonSet2D(reveal),patch.MaterialId,patch.GroupId,part.FloorIndex,patch.Kind));
                    }
                }
            }
            Panel(0,1,3,2,-part.AxisZ);
            Panel(5,4,6,7,part.AxisZ);
            Panel(4,0,2,6,-part.AxisX);
            Panel(1,5,7,3,part.AxisX);
            return new BuildingPartResult(part.Id,surfaces,part.FloorIndex);
        }
        static BuildingPartResult PolygonRidge(BuildingPart part,CoreOccupancyData core,bool clip,float thickness,bool slopesOnly=false)
        {
            var walls=HousePlanGeometry.Walls(part);
            var rim=HousePlanGeometry.RidgeEaves(walls,(part.Width-part.WallWidth)*.5f,(part.Length-part.WallLength)*.5f,
                part.RidgeBackInset,part.RidgeFrontInset,part.LeftExtension,part.RightExtension,part.FrontExtension,part.BackExtension);
            var outline=new Paths64{new Path64(rim.Select(GeometryMath.Point))};
            var ends=HousePlanGeometry.RidgeEnds(rim,part.RidgeBackInset,part.RidgeFrontInset);
            HousePlanGeometry.BoundsOf(rim,out var min,out var max);
            var result=new List<PlanarSurface>();
            string group="Adjustable roof "+part.Id;
            // Each face is the region where its slope is the lowest. Their intersection
            // with the plan handles disconnected slopes and leaves courtyards open.
            // On a pavilion the pitch ends at the post line. Separate horizontal
            // wings share the same rim and seam vertices as the pitched roof.
            bool wings=part.SupportHeight>0 && part.RidgeHeight>0;
            float left=wings ? Mathf.Max(min.x,-part.WallWidth*.5f) : min.x;
            float right=wings ? Mathf.Min(max.x,part.WallWidth*.5f) : max.x;
            var slopes=new List<Vector3>{
                new(-1/left,0,1),new(-1/right,0,1)
            };
            if(ends.x-min.y>.0001f)slopes.Add(new Vector3(0,1/(ends.x-min.y),-min.y/(ends.x-min.y)));
            if(max.y-ends.y>.0001f)slopes.Add(new Vector3(0,-1/(max.y-ends.y),max.y/(max.y-ends.y)));
            float Value(Vector3 f,Vector2 p)=>f.x*p.x+f.y*p.y+f.z;
            Vector3 World(Vector2 p,float height)=>HousePlanGeometry.World(part,p,height);
            foreach(var slope in slopes)
            {
                var cell=new List<Vector2>{new(left,min.y),new(right,min.y),new(right,max.y),new(left,max.y)};
                foreach(var other in slopes)
                {
                    if(slope==other || cell.Count==0)continue;
                    var cut=new List<Vector2>();
                    var a=cell[cell.Count-1];float da=Value(slope-other,a);
                    foreach(var b in cell)
                    {
                        float db=Value(slope-other,b);
                        if((da<0)!=(db<0))cut.Add(Vector2.Lerp(a,b,da/(da-db)));
                        if(db<=0)cut.Add(b);
                        a=b;da=db;
                    }
                    cell=cut;
                }
                if(cell.Count<3)continue;
                var paths=Clipper.Intersect(outline,new Paths64{new Path64(cell.Select(GeometryMath.Point))},FillRule.NonZero);
                if(paths.Count==0)continue;
                var u=(part.AxisX+part.AxisY*(slope.x*part.RidgeHeight)).normalized;
                var v=part.AxisZ+part.AxisY*(slope.y*part.RidgeHeight);
                var normal=Vector3.Cross(v,u).normalized;
                var plane=new PlaneData(World(Vector2.zero,slope.z*part.RidgeHeight),u,Vector3.Cross(normal,u),normal);
                foreach(var path in paths)
                {
                    for(int i=0;i<path.Count;i++)
                    {
                        var p=GeometryMath.Vector(path[i]);
                        path[i]=GeometryMath.Point(plane.Project(World(p,Value(slope,p)*part.RidgeHeight)));
                    }
                    path.Reverse();
                }
                result.Add(new PlanarSurface(plane,new PolygonSet2D(paths),"roof:"+part.Id,group,part.FloorIndex+1,SurfaceKind.Roof));
            }

            void Wing(float x0,float x1)
            {
                if(x1-x0<.001f)return;
                var strip=new Path64{GeometryMath.Point(new Vector2(x0,min.y)),GeometryMath.Point(new Vector2(x1,min.y)),
                    GeometryMath.Point(new Vector2(x1,max.y)),GeometryMath.Point(new Vector2(x0,max.y))};
                var paths=Clipper.Intersect(outline,new Paths64{strip},FillRule.NonZero);
                if(paths.Count==0)return;
                // Lay reeds outwards from the fold on both sides.
                var outward=x1<=0 ? -part.AxisX : part.AxisX;
                var plane=new PlaneData(part.Center,Vector3.Cross(outward,part.AxisY),outward,part.AxisY);
                foreach(var path in paths)
                {
                    for(int i=0;i<path.Count;i++)
                        path[i]=GeometryMath.Point(plane.Project(World(GeometryMath.Vector(path[i]),0)));
                    path.Reverse();
                }
                result.Add(new PlanarSurface(plane,new PolygonSet2D(paths),"roof:"+part.Id,group,part.FloorIndex+1,SurfaceKind.Roof));
            }
            Wing(min.x,left);
            Wing(right,max.x);
            if(slopesOnly)return new BuildingPartResult(part.Id,result,part.FloorIndex+1);
            var roof=SealRoof(result,core,clip,group,part);
            return new BuildingPartResult(part.Id,result,part.FloorIndex+1,roof:roof);
        }
    }
}
