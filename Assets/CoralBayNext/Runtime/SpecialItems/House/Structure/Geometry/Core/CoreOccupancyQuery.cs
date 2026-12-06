using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation.BuildingGeometry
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

    internal sealed class CoreOccupancyQuery
    {
        readonly IReadOnlyList<FloorOccupancyData> floors;
        readonly Dictionary<FloorOccupancyData,Paths64> outerTriangles=new Dictionary<FloorOccupancyData,Paths64>();
        readonly Dictionary<FloorOccupancyData,Paths64> innerTriangles=new Dictionary<FloorOccupancyData,Paths64>();
        readonly Dictionary<PlaneData,PolygonSet2D> outerSections=new Dictionary<PlaneData,PolygonSet2D>();
        public CoreOccupancyQuery(IReadOnlyList<FloorOccupancyData> floors){this.floors=floors;}
        Paths64 Triangles(FloorOccupancyData floor,bool inner)
        {
            var cache=inner?innerTriangles:outerTriangles;
            if(!cache.TryGetValue(floor,out var value)){value=GeometryMath.Triangulate(inner?floor.InnerRegion:floor.OuterRegion);cache.Add(floor,value);}return value;
        }
        public PolygonSet2D GetOuterRegionAtHeight(float y)
        {
            var paths=new Paths64();foreach(var floor in floors)if(y>=floor.BottomY&&y<=floor.TopY)paths.AddRange(floor.OuterRegion.CopyPaths());
            return new PolygonSet2D(Clipper.Union(paths,FillRule.NonZero));
        }
        public PolygonSet2D GetOuterPlaneSection(PlaneData plane)
        {
            if(outerSections.TryGetValue(plane,out var result))return result;
            result=Section(plane,false,null);
            // Bound lifetime cache size while a roof is continuously dragged.
            if(outerSections.Count>=128)outerSections.Clear();
            outerSections.Add(plane,result);return result;
        }
        public PolygonSet2D GetWallPlaneSection(PlaneData plane,int floorIndex)
        {
            var outer=Section(plane,false,floorIndex);var inner=Section(plane,true,floorIndex);
            return new PolygonSet2D(Clipper.Difference(outer.CopyPaths(),inner.CopyPaths(),FillRule.NonZero));
        }
        PolygonSet2D Section(PlaneData plane,bool inner,int? floorIndex)
        {
            var paths=new Paths64();
            foreach(var floor in floors)
            {
                if(floorIndex.HasValue&&floor.FloorIndex!=floorIndex.Value)continue;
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
            intervals.Sort((a,b)=>a.x.CompareTo(b.x));
            float cursor=0;var result=new List<ClippedSegment>();
            foreach(var interval in intervals){if(interval.x>cursor+GeometryMath.Epsilon)result.Add(new ClippedSegment(start+delta*cursor,start+delta*interval.x,cursor>GeometryMath.Epsilon,true));cursor=Mathf.Max(cursor,interval.y);}
            if(cursor<1-GeometryMath.Epsilon)result.Add(new ClippedSegment(start+delta*cursor,end,cursor>GeometryMath.Epsilon,false));
            return result.AsReadOnly();
        }
    }
}
