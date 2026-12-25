using System;
using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    internal static class GeometryMath
    {
        public const double Scale=100000;
        public const float Epsilon=.00001f;
        public static Point64 Point(Vector2 p)=>new Point64((long)Math.Round(p.x*Scale),(long)Math.Round(p.y*Scale));
        public static Vector2 Vector(Point64 p)=>new Vector2((float)(p.X/Scale),(float)(p.Y/Scale));
        public static Path64 Rectangle(float x0,float x1,float y0,float y1)=>new Path64 {Point(new Vector2(x0,y0)),Point(new Vector2(x1,y0)),Point(new Vector2(x1,y1)),Point(new Vector2(x0,y1))};
        public static PolygonSet2D Region(Path64 path)=>new PolygonSet2D(new Paths64 {path});
        public static Paths64 Triangulate(PolygonSet2D region)
        {
            var paths = region.CopyPaths();
            if (paths.Count == 0) return new Paths64();
            if (Clipper.Triangulate(paths, out var triangles, false) == TriangulateResult.success)
                return triangles;

            // Boolean cuts can leave touching contours or collinear fragments.
            var clipper = new Clipper64 { PreserveCollinear = false };
            clipper.AddSubject(region.CopyPaths());
            var normalized = new Paths64();
            if (!clipper.Execute(ClipType.Union, FillRule.NonZero, normalized))
                throw new InvalidOperationException("Could not normalize building polygon contours.");
            if (normalized.Count == 0) return normalized;
            if (Clipper.Triangulate(normalized, out triangles, false) == TriangulateResult.success)
                return triangles;

            return TriangulateBands(normalized);
        }

        readonly struct BandEdge
        {
            public readonly Point64 Bottom, Top;
            public readonly int Winding;

            public BandEdge(Point64 start, Point64 end)
            {
                Winding = start.Y < end.Y ? 1 : -1;
                Bottom = Winding == 1 ? start : end;
                Top = Winding == 1 ? end : start;
            }

            public double X(double y) => Bottom.X +
                (Top.X - Bottom.X) * ((y - Bottom.Y) / (Top.Y - Bottom.Y));

            public Point64 At(long y) => new Point64((long)Math.Round(X(y)), y);
        }

        // Between vertex heights, the normalized boundaries form disjoint trapezoids.
        // Non-zero winding preserves holes even when their boundaries touch at a vertex.
        internal static Paths64 TriangulateBands(Paths64 paths)
        {
            var levels = new SortedSet<long>();
            var edges = new List<BandEdge>();
            foreach (var path in paths)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    var start = path[i];
                    var end = path[(i + 1) % path.Count];
                    levels.Add(start.Y);
                    if (start.Y != end.Y) edges.Add(new BandEdge(start, end));
                }
            }

            var heights = new List<long>(levels);
            var crossings = new List<BandEdge>();
            var triangles = new Paths64();
            void AddTriangle(Point64 a, Point64 b, Point64 c)
            {
                var triangle = new Path64 { a, b, c };
                if (Clipper.Area(triangle) != 0) triangles.Add(triangle);
            }

            for (int i = 1; i < heights.Count; i++)
            {
                long bottom = heights[i - 1], top = heights[i];
                double middle = (bottom + (double)top) * .5;
                crossings.Clear();
                foreach (var edge in edges)
                    if (edge.Bottom.Y <= bottom && edge.Top.Y >= top) crossings.Add(edge);
                crossings.Sort((a, b) => a.X(middle).CompareTo(b.X(middle)));

                int winding = 0;
                BandEdge left = default;
                foreach (var right in crossings)
                {
                    if (winding == 0) left = right;
                    winding += right.Winding;
                    if (winding != 0) continue;

                    var a = left.At(bottom);
                    var b = right.At(bottom);
                    var c = right.At(top);
                    var d = left.At(top);
                    AddTriangle(a, b, c);
                    AddTriangle(a, c, d);
                }
            }
            return triangles;
        }

        public static PlanarSurface Patch(IReadOnlyList<Vector3> corners,Vector3 normal,string material,string group,int floor,SurfaceKind kind=SurfaceKind.Detail)
        {
            var u=(corners[1]-corners[0]).normalized;
            var v=Vector3.Cross(normal,u).normalized;
            var plane=new PlaneData(corners[0],u,v,normal);
            var path=new Path64(); foreach(var point in corners)path.Add(Point(plane.Project(point)));
            if(Clipper.Area(path)<0)path.Reverse();
            return new PlanarSurface(plane,Region(path),material,group,floor,kind);
        }
        public static Vector3[] BoxCorners(Matrix4x4 matrix,Vector3 center,Vector3 size)
        {
            var points=new Vector3[8];
            for(int i=0;i<8;i++)points[i]=matrix.MultiplyPoint3x4(center+Vector3.Scale(size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
            return points;
        }
        public static readonly int[,] BoxEdges={{0,1},{2,3},{4,5},{6,7},{0,2},{1,3},{4,6},{5,7},{0,4},{1,5},{2,6},{3,7}};
        static readonly int[,] PrismEdges={{0,1},{1,2},{2,0},{3,4},{4,5},{5,3},{0,3},{1,4},{2,5}};
        public static Path64 Section(PlaneData plane,Vector3[] corners,bool box=false)
        {
            var points=new List<Vector2>();var edges=box?BoxEdges:PrismEdges;
            for(int i=0;i<edges.GetLength(0);i++)
            {
                var a=corners[edges[i,0]];var b=corners[edges[i,1]];
                float da=Vector3.Dot(a-plane.Origin,plane.Normal),db=Vector3.Dot(b-plane.Origin,plane.Normal);
                if(Mathf.Abs(da)<Epsilon)points.Add(plane.Project(a));
                if(Mathf.Abs(db)<Epsilon)points.Add(plane.Project(b));
                if(da*db<0)points.Add(plane.Project(Vector3.LerpUnclamped(a,b,da/(da-db))));
            }
            return Hull(points);
        }
        static Path64 Hull(List<Vector2> points)
        {
            points.Sort((a,b)=>{int x=a.x.CompareTo(b.x);return x!=0?x:a.y.CompareTo(b.y);});
            var unique=new List<Vector2>();foreach(var p in points)if(unique.Count==0||(p-unique[unique.Count-1]).sqrMagnitude>Epsilon*Epsilon)unique.Add(p);
            var hull=new List<Vector2>();
            float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
            foreach(var p in unique){while(hull.Count>=2&&Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            int lower=hull.Count;
            for(int i=unique.Count-2;i>=0;i--){var p=unique[i];while(hull.Count>lower&&Cross(hull[hull.Count-2],hull[hull.Count-1],p)<=0)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            if(hull.Count>1)hull.RemoveAt(hull.Count-1);
            var result=new Path64();foreach(var p in hull)result.Add(Point(p));return result;
        }
        public static Vector3[] Prism(Path64 triangle,float bottom,float top)
        {
            var corners=new Vector3[6];
            for(int i=0;i<3;i++){var p=Vector(triangle[i]);corners[i]=new Vector3(p.x,bottom,p.y);corners[i+3]=new Vector3(p.x,top,p.y);}
            return corners;
        }
    }

    // Interior finishes meet on the boundary of the joined room air. The exterior
    // shell is thicker and is queried separately for roofing and cladding.
    internal sealed class RoomInteriorSections
    {
        sealed class Cell
        {
            public string Owner,PartId;
            public int Floor;
            public Vector3[] Corners;
            public Bounds Bounds;
            public bool Frame;
        }
        readonly List<Cell> cells=new();
        readonly List<Cell> roofSolids=new();
        readonly List<Cell> vaultedAir=new();
        readonly Dictionary<CoreVolume,List<Cell>> displacedVaults=new();
        public readonly List<GableWallShell> Gables=new();

        public RoomInteriorSections(IReadOnlyList<CoreVolume> volumes,IReadOnlyList<BuildingPart> frames,
            IReadOnlyList<BuildingPart> roofs,float thickness)
        {
            var slopes=new Dictionary<BuildingPart,IReadOnlyList<PlanarSurface>>();
            foreach(var roof in roofs)
            {
                var faces=BuildingPartSolver.UncutSlopes(roof,thickness);
                slopes.Add(roof,faces);
                var enclosed=new Paths64();
                foreach(var room in volumes)
                    if(room.OwnerId==roof.OwnerId && room.FloorIndex==roof.FloorIndex)enclosed.AddRange(room.Footprint.CopyPaths());
                if(enclosed.Count>0 && roof.Kind is BuildingPartKind.AdjustableRidgeRoof or BuildingPartKind.ConeRoof)
                    Gables.Add(new GableWallShell(roof,thickness,faces));
                if(enclosed.Count>0)
                    enclosed=Clipper.InflatePaths(Clipper.Union(enclosed,FillRule.NonZero),thickness*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                foreach(var face in faces)
                {
                    var plan=VaultedCeiling.Plan(face.Plane,face.Region.CopyPaths());
                    // Under an overhang only the roof slab is solid. Within gable walls
                    // the enclosed attic extends down to the base of the roof.
                    void AddRoof(Paths64 region,bool attic)
                    {
                        foreach(var triangle in GeometryMath.Triangulate(new PolygonSet2D(region)))
                        {
                            var prism=new Vector3[6];
                            for(int i=0;i<3;i++)
                            {
                                var p=VaultedCeiling.Lift(face.Plane,GeometryMath.Vector(triangle[i]));
                                prism[i+3]=p;
                                prism[i]=new Vector3(p.x,attic ? roof.Center.y : p.y-BuildingPartSolver.RoofDepth,p.z);
                            }
                            Add(roof.OwnerId,roof.FloorIndex,prism,roofId:roof.Id);
                        }
                    }
                    AddRoof(plan,false);
                    if(enclosed.Count>0)AddRoof(Clipper.Intersect(plan,enclosed,FillRule.NonZero),true);
                }
            }
            foreach(var volume in volumes)
            {
                float ceiling=volume.TopY-FloorCeilingSolver.CeilingInset;
                foreach(var triangle in GeometryMath.Triangulate(volume.Footprint))
                    Add(volume.OwnerId,volume.FloorIndex,GeometryMath.Prism(triangle,volume.BottomY,ceiling));
                foreach(var vault in roofs)
                {
                    if(vault.Ceiling!=CeilingSurface.Vault || vault.OwnerId!=volume.OwnerId || vault.FloorIndex!=volume.FloorIndex)continue;
                    // A taller flat room owns the ceiling across its overlap with this lower vault.
                    var vaultPlan=volume.Footprint.CopyPaths();
                    var flatRooms=new List<CoreVolume>();
                    foreach(var covering in volumes)
                    {
                        if(covering.FloorIndex!=volume.FloorIndex || covering.TopY<=volume.TopY+.001f)continue;
                        bool vaulted=false;
                        foreach(var roof in roofs)
                            if(roof.OwnerId==covering.OwnerId && roof.FloorIndex==covering.FloorIndex && roof.Ceiling==CeilingSurface.Vault){vaulted=true;break;}
                        if(!vaulted){flatRooms.Add(covering);vaultPlan=Clipper.Difference(vaultPlan,covering.Footprint.CopyPaths(),FillRule.NonZero);}
                    }
                    foreach(var slope in slopes[vault])
                    {
                        var lining=FloorCeilingSolver.LiningPlane(slope.Plane);
                        var plan=VaultedCeiling.Plan(slope.Plane,slope.Region.CopyPaths());
                        var full=Clipper.Intersect(plan,volume.Footprint.CopyPaths(),FillRule.NonZero);
                        foreach(var covering in flatRooms)
                        {
                            if(Clipper.Intersect(full,covering.Footprint.CopyPaths(),FillRule.NonZero).Count==0)continue;
                            if(!displacedVaults.TryGetValue(covering,out var air))displacedVaults.Add(covering,air=new List<Cell>());
                            foreach(var triangle in GeometryMath.Triangulate(new PolygonSet2D(full)))
                            {
                                var cell=VaultCell(volume,ceiling,lining,triangle);
                                air.Add(cell);
                            }
                        }
                        var inside=Clipper.Intersect(plan,vaultPlan,FillRule.NonZero);
                        foreach(var triangle in GeometryMath.Triangulate(new PolygonSet2D(inside)))
                        {
                            var cell=VaultCell(volume,ceiling,lining,triangle);
                            cells.Add(cell);vaultedAir.Add(cell);
                        }
                    }
                }
            }
            foreach(var frame in frames)
            {
                var corners=BuildingPartSolver.FrameCorners(frame);
                if(frame.Ceiling==CeilingSurface.FlatFrame)
                    foreach(int i in new[]{0,1,4,5})
                        corners[i+2]=Vector3.Lerp(corners[i],corners[i+2],BuildingPartSolver.FrameCeilingFraction);
                Add(frame.OwnerId,frame.FloorIndex,corners,true);
            }
        }

        static Cell VaultCell(CoreVolume room,float bottom,PlaneData lining,Path64 triangle)
        {
            var corners=GeometryMath.Prism(triangle,bottom,bottom);
            for(int i=0;i<3;i++)corners[i+3]=VaultedCeiling.Lift(lining,GeometryMath.Vector(triangle[i]));
            var bounds=new Bounds(corners[0],Vector3.zero);
            foreach(var p in corners)bounds.Encapsulate(p);
            return new Cell{Owner=room.OwnerId,Floor=room.FloorIndex,Corners=corners,Bounds=bounds};
        }

        // A flat ceiling that interrupts a vault adds a vertical boundary to the
        // room air. Keep only the part with air on the vault side and none behind it.
        public void AddCeilingReturns(List<PlanarSurface> faces,List<Vector3[]> openings)
        {
            foreach(var pair in displacedVaults)
            {
                var room=pair.Key;
                foreach(var loop in room.Footprint.CopyPaths())
                for(int i=0;i<loop.Count;i++)
                {
                    var a=GeometryMath.Vector(loop[i]);var edge=GeometryMath.Vector(loop[(i+1)%loop.Count])-a;
                    if(edge.sqrMagnitude<1e-10f)continue;
                    var axis=new Vector3(edge.x,0,edge.y);
                    var n=Vector3.Cross(Vector3.up,axis).normalized;
                    var plane=new PlaneData(new Vector3(a.x,room.TopY-FloorCeilingSolver.CeilingInset,a.y),axis,Vector3.up,n);
                    var level=room.FloorIndex;
                    var extent=Slice(pair.Value,plane,null,level,false,null,null,level,1);
                    if(extent.Count==0)continue;
                    var air=Slice(vaultedAir,plane,null,level,false,null,null,level,1);
                    var region=Clipper.Intersect(extent,air,FillRule.NonZero);
                    if(region.Count==0)continue;
                    var bounds=Clipper.GetBounds(region);
                    if(bounds.bottom<=0)continue;
                    region=Clipper.Intersect(region,new Paths64{GeometryMath.Rectangle(0,edge.magnitude,0,(float)(bounds.bottom/GeometryMath.Scale))},FillRule.NonZero);
                    region=Clipper.Difference(region,Slice(cells,plane,null,level,false,null,null,side:-1),FillRule.NonZero);
                    region=Clipper.Difference(region,WallSolver.Cuts(plane,openings),FillRule.NonZero);
                    if(region.Count>0)faces.Add(new PlanarSurface(plane,new PolygonSet2D(region),"interiorWall:"+level,"Ceiling return "+level,level,SurfaceKind.InteriorWall));
                }
            }
        }
        void Add(string owner,int floor,Vector3[] corners,bool frame=false,string roofId=null)
        {
            var bounds=new Bounds(corners[0],Vector3.zero);
            foreach(var p in corners)bounds.Encapsulate(p);
            (roofId==null ? cells : roofSolids).Add(new Cell{Owner=owner,PartId=roofId,Floor=floor,Corners=corners,Bounds=bounds,Frame=frame});
        }

        // Clip the two faces and existing rim in their own planes. A cut shared with
        // another ceiling does not need a vertical rim across the room.
        public void TrimSlab(List<PlanarSurface> faces,int first,string owner,int floor,bool framesOnly=false,bool includeVaults=false)
        {
            for(int i=faces.Count-1;i>=first;i--)
            {
                var face=faces[i];
                var plane=face.Plane;
                int side=Mathf.Abs(plane.Normal.y)>.999f ? (plane.Normal.y>0?1:-1) : 0;
                var cut=Section(plane,owner,floor,framesOnly,side);
                if(includeVaults)cut.AddRange(VaultSection(plane,floor,side));
                if(cut.Count==0)continue;
                var paths=Clipper.Difference(face.Region.CopyPaths(),cut,FillRule.NonZero);
                if(paths.Count==0)faces.RemoveAt(i);
                else faces[i]=new PlanarSurface(plane,new PolygonSet2D(paths),face.MaterialId,face.GroupId,face.FloorIndex,face.Kind);
            }
        }

        public Paths64 Section(PlaneData plane,string owner,int floor,bool framesOnly=false,int side=0)
        {
            return Slice(cells,plane,owner,floor,framesOnly,null,null,side:side);
        }

        public Paths64 StoreySection(PlaneData plane,int floor,int side=0) =>
            Slice(cells,plane,null,floor,false,null,null,floor,side);

        // A roof can dip into a room assigned to any lower storey. Contact with
        // the room's ceiling alone must leave its covering face intact.
        public Paths64 LowerRoomSection(PlaneData plane,int roofFloor) =>
            Slice(cells,plane,null,int.MinValue,false,null,null,roofFloor-1,requireCrossing:true);

        public Paths64 VaultSection(PlaneData plane,int floor,int side=0) => Slice(vaultedAir,plane,null,floor,false,null,null,side:side);

        public Paths64 RoofSection(PlaneData plane,string exceptId,string exceptOwner=null,int floor=int.MinValue) =>
            Slice(roofSolids,plane,null,floor,false,exceptId,exceptOwner);

        static Paths64 Slice(List<Cell> source,PlaneData plane,string owner,int floor,bool framesOnly,string exceptId,string exceptOwner,int maxFloor=int.MaxValue,int side=0,bool requireCrossing=false)
        {
            var paths=new Paths64();
            var n=plane.Normal;
            var absolute=new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));
            foreach(var cell in source)
            {
                if(cell.Floor<floor || cell.Floor>maxFloor)continue;
                if(exceptId!=null && cell.PartId==exceptId || exceptOwner!=null && cell.Owner==exceptOwner)continue;
                if((framesOnly && !cell.Frame) || (owner!=null && cell.Owner==owner && cell.Floor==floor))continue;
                float distance=Vector3.Dot(n,cell.Bounds.center-plane.Origin);
                if(Mathf.Abs(distance)>Vector3.Dot(absolute,cell.Bounds.extents)+GeometryMath.Epsilon)continue;
                if(requireCrossing && (!Array.Exists(cell.Corners,p=>Vector3.Dot(n,p-plane.Origin)>GeometryMath.Epsilon) ||
                    !Array.Exists(cell.Corners,p=>Vector3.Dot(n,p-plane.Origin)<-GeometryMath.Epsilon)))continue;
                // At a shared coplanar roof face retain one stable owner.
                int occupiedSide=exceptId!=null && string.CompareOrdinal(exceptId,cell.PartId)<0 ? 1 : side;
                // Test which side contains solid, but intersect both finishes on their actual plane.
                if(occupiedSide!=0 && !Array.Exists(cell.Corners,p=>
                    occupiedSide*Vector3.Dot(n,p-plane.Origin)>GeometryMath.Epsilon))continue;
                var section=GeometryMath.Section(plane,cell.Corners,cell.Frame);
                if(section.Count>=3)paths.Add(section);
            }
            return paths;
        }
    }

    internal sealed class CoreOccupancyQuery
    {
        readonly IReadOnlyList<FloorOccupancyData> floors;
        readonly Dictionary<FloorOccupancyData,Paths64> outerTriangles=new Dictionary<FloorOccupancyData,Paths64>();
        readonly Dictionary<FloorOccupancyData,Paths64> innerTriangles=new Dictionary<FloorOccupancyData,Paths64>();
        readonly Dictionary<(PlaneData,int),PolygonSet2D> outerSections=new();
        readonly Dictionary<BuildingPart,Vector3[]> frames=new();
        readonly Dictionary<BuildingPart,List<Vector3[]>> frameWalls=new();
        public CoreOccupancyQuery(IReadOnlyList<FloorOccupancyData> floors,IReadOnlyList<BuildingPart> frameParts=null,float thickness=0)
        {
            this.floors=floors;
            if(frameParts==null)return;
            foreach(var frame in frameParts)
            {
                var corners=BuildingPartSolver.FrameCorners(frame);
                frames.Add(frame,corners);
                var walls=new List<Vector3[]>();
                frameWalls.Add(frame,walls);
                if(thickness<=0)continue;
                // Use the same normal extrusion as the four rendered wall panels.
                void Wall(int a,int b,int c,int d,Vector3 outward)
                {
                    var n=Vector3.Cross(corners[b]-corners[a],corners[c]-corners[a]).normalized;
                    if(Vector3.Dot(n,outward)<0)n=-n;
                    var prism=new Vector3[]{corners[a],corners[b],corners[c],corners[d],default,default,default,default};
                    for(int i=0;i<4;i++)prism[i+4]=prism[i]+n*thickness;
                    walls.Add(prism);
                }
                Wall(0,1,2,3,-frame.AxisZ);Wall(4,5,6,7,frame.AxisZ);
                Wall(0,4,2,6,-frame.AxisX);Wall(1,5,3,7,frame.AxisX);
            }
        }
        internal Paths64 FrameSection(PlaneData plane,string except=null,int minFloor=int.MinValue)
        {
            var paths=new Paths64();
            foreach(var pair in frames)
            {
                if(pair.Key.FloorIndex<minFloor || pair.Key.Id==except)continue;
                var path=GeometryMath.Section(plane,pair.Value,true);
                if(path.Count>=3)paths.Add(path);
                foreach(var wall in frameWalls[pair.Key])
                {
                    path=GeometryMath.Section(plane,wall,true);
                    if(path.Count>=3)paths.Add(path);
                }
            }
            return paths;
        }
        internal Paths64 ForeignSection(PlaneData plane,string except,int minFloor=int.MinValue)
        {
            var paths=Section(plane,false,null,minFloor).CopyPaths();
            paths.AddRange(FrameSection(plane,except,minFloor));
            return Clipper.Union(paths,FillRule.NonZero);
        }
        Paths64 Triangles(FloorOccupancyData floor,bool inner)
        {
            var cache=inner?innerTriangles:outerTriangles;
            if(!cache.TryGetValue(floor,out var value)){value=GeometryMath.Triangulate(inner?floor.InnerRegion:floor.OuterRegion);cache.Add(floor,value);}return value;
        }
        public PolygonSet2D GetOuterRegionAtHeight(float y)
        {
            var paths=FrameSection(new PlaneData(Vector3.up*y,Vector3.right,Vector3.forward,Vector3.up));foreach(var floor in floors)if(y>=floor.BottomY&&y<=floor.TopY)paths.AddRange(floor.OuterRegion.CopyPaths());
            return new PolygonSet2D(Clipper.Union(paths,FillRule.NonZero));
        }
        public PolygonSet2D GetOuterPlaneSection(PlaneData plane,int minFloor=int.MinValue)
        {
            if(outerSections.TryGetValue((plane,minFloor),out var result))return result;
            result=frames.Count==0 ? Section(plane,false,null,minFloor) : new PolygonSet2D(ForeignSection(plane,null,minFloor));
            // Bound lifetime cache size while a roof is continuously dragged.
            if(outerSections.Count>=128)outerSections.Clear();
            outerSections.Add((plane,minFloor),result);return result;
        }
        public PolygonSet2D GetWallPlaneSection(PlaneData plane,int floorIndex)
        {
            var outer=Section(plane,false,floorIndex);var inner=Section(plane,true,floorIndex);
            return new PolygonSet2D(Clipper.Difference(outer.CopyPaths(),inner.CopyPaths(),FillRule.NonZero));
        }
        PolygonSet2D Section(PlaneData plane,bool inner,int? floorIndex,int minFloor=int.MinValue)
        {
            var paths=new Paths64();
            foreach(var floor in floors)
            {
                if(floor.FloorIndex<minFloor || floorIndex.HasValue&&floor.FloorIndex!=floorIndex.Value)continue;
                foreach(var triangle in Triangles(floor,inner))
                {
                    var path=GeometryMath.Section(plane,GeometryMath.Prism(triangle,floor.BottomY,floor.TopY));
                    if(path.Count>=3&&Math.Abs(Clipper.Area(path))>1)paths.Add(path);
                }
            }
            return new PolygonSet2D(Clipper.Union(paths,FillRule.NonZero));
        }
        public IReadOnlyList<ClippedSegment> ClipSegment(Vector3 start,Vector3 end)
        {
            var intervals=new List<Vector2>();var delta=end-start;
            foreach(var floor in floors)foreach(var triangle in Triangles(floor,false))
            {
                var corners=GeometryMath.Prism(triangle,floor.BottomY,floor.TopY);
                float low=0,high=1;
                bool Clip(Vector3 normal,Vector3 point)
                {
                    float a=Vector3.Dot(start-point,normal),b=Vector3.Dot(delta,normal);
                    if(Mathf.Abs(b)<GeometryMath.Epsilon)return a<=GeometryMath.Epsilon;
                    float t=-a/b;if(b>0)high=Mathf.Min(high,t);else low=Mathf.Max(low,t);return low<=high;
                }
                if(!Clip(Vector3.down,corners[0])||!Clip(Vector3.up,corners[3]))continue;
                var center=(corners[0]+corners[1]+corners[2])/3;
                bool inside=true;
                for(int i=0;i<3;i++)
                {
                    var a=corners[i];var b=corners[(i+1)%3];var normal=Vector3.Cross(Vector3.up,b-a).normalized;
                    if(Vector3.Dot(center-a,normal)>0)normal=-normal;
                    if(!Clip(normal,a)){inside=false;break;}
                }
                if(inside&&high>low)intervals.Add(new Vector2(Mathf.Clamp01(low),Mathf.Clamp01(high)));
            }
            foreach(var frame in frames.Keys)
            {
                // Clip against the six half-spaces of the tapered prism in local coordinates.
                var offset=start-frame.Center;
                float x=Vector3.Dot(offset,frame.AxisX),z=Vector3.Dot(offset,frame.AxisZ),y=offset.y;
                float dx=Vector3.Dot(delta,frame.AxisX),dz=Vector3.Dot(delta,frame.AxisZ);
                float taper=(frame.WallWidth-frame.Width)*.5f/frame.RidgeHeight;
                float left=0,right=1;
                bool Keep(float distance,float change)
                {
                    if(Mathf.Abs(change)<GeometryMath.Epsilon)return distance<=GeometryMath.Epsilon;
                    float t=-distance/change;
                    if(change>0)right=Mathf.Min(right,t);else left=Mathf.Max(left,t);
                    return left<=right;
                }
                if(Keep(-y,-delta.y) && Keep(y-frame.RidgeHeight,delta.y) &&
                    Keep(z-frame.Length*.5f,dz) && Keep(-z-frame.Length*.5f,-dz) &&
                    Keep(x-frame.Width*.5f-y*taper,dx-delta.y*taper) && Keep(-x-frame.Width*.5f-y*taper,-dx-delta.y*taper) &&
                    right>left)intervals.Add(new Vector2(left,right));
            }
            intervals.Sort((a,b)=>a.x.CompareTo(b.x));
            float cursor=0;var result=new List<ClippedSegment>();
            foreach(var interval in intervals){if(interval.x>cursor+GeometryMath.Epsilon)result.Add(new ClippedSegment(start+delta*cursor,start+delta*interval.x,cursor>GeometryMath.Epsilon,true));cursor=Mathf.Max(cursor,interval.y);}
            if(cursor<1-GeometryMath.Epsilon)result.Add(new ClippedSegment(start+delta*cursor,end,cursor>GeometryMath.Epsilon,false));
            return result.AsReadOnly();
        }
    }
}
