using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation
{
    // The footprint is extruded from local y=0 to y=1. The owning transform supplies its height.
    public sealed class DryFootprint
    {
        const double Precision = 100000;
        readonly Path64 perimeter;
        public Bounds LocalBounds { get; }
        public IReadOnlyList<ConvexPart> Parts { get; }

        // Plane data for the water shader. These parts have no scene objects or physics shapes.
        public readonly struct ConvexPart
        {
            public readonly Bounds bounds;
            public readonly IReadOnlyList<Vector4> sidePlanes;

            internal ConvexPart(Path64 polygon)
            {
                bounds = BoundsOf(polygon);
                var planes = new List<Vector4>(polygon.Count);
                for (int i = 0; i < polygon.Count; i++)
                {
                    var a = polygon[i];
                    var b = polygon[(i + 1) % polygon.Count];
                    var normal = new Vector2(b.Y - a.Y, a.X - b.X).normalized;
                    planes.Add(new Vector4(normal.x, 0, normal.y,
                        (float)(-(normal.x * (double)a.X + normal.y * (double)a.Y) / Precision)));
                }
                sidePlanes = planes;
            }
        }

        internal DryFootprint(IReadOnlyList<Vector2> points)
        {
            var path = new Path64(points.Count);
            foreach (var p in points) path.Add(new Point64(p.x * Precision, p.y * Precision));
            perimeter = Clipper.TrimCollinear(path);
            if (!Clipper.IsPositive(perimeter)) perimeter.Reverse();
            var parts = new List<ConvexPart>();
            Parts = parts;
            if (perimeter.Count < 3) return;
            LocalBounds = BoundsOf(perimeter);
            for (int i = 0; i < perimeter.Count; i++)
            {
                if (InternalClipper.CrossProductSign(perimeter[i], perimeter[(i+1)%perimeter.Count],
                    perimeter[(i+2)%perimeter.Count]) >= 0) continue;
                if (Clipper.Triangulate(new Paths64 { perimeter }, out var triangles, false) == TriangulateResult.success)
                    foreach (var triangle in triangles)
                    {
                        if (!Clipper.IsPositive(triangle)) triangle.Reverse();
                        parts.Add(new ConvexPart(triangle));
                    }
                return;
            }
            parts.Add(new ConvexPart(perimeter));
        }

        internal bool Contains(Vector3 local) => LocalBounds.Contains(local) &&
            Clipper.PointInPolygon(new Point64(local.x * Precision, local.z * Precision), perimeter)
                != PointInPolygonResult.IsOutside;

        static Bounds BoundsOf(Path64 path)
        {
            var rect = Clipper.GetBounds(path);
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3((float)(rect.left/Precision), 0, (float)(rect.top/Precision)),
                new Vector3((float)(rect.right/Precision), 1, (float)(rect.bottom/Precision)));
            return bounds;
        }
    }
}
