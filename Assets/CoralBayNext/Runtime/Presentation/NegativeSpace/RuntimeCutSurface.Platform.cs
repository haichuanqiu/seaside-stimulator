using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class RuntimeCutSurface
    {
        // Footprints and heights in the uncut parent deck mesh's own coordinates.
        readonly List<(Path64 path, float height)> platformInsets = new();

        Path64 outline;
        internal void SetOutline(CoralBayNext.Model.Buildings.PlatformOutline shape)
        {
            GetComponentInParent<GroundedPosts>()?.SetFootprint(transform,shape);
            var contour = shape == null ? null : Path(shape.Sample());
            if (outline == null ? contour == null : contour != null && outline.SequenceEqual(contour)) return;
            outline = contour;
            Rebuild();
        }

        internal void SetRoomOutline(List<Vector2> points)
        {
            roomOutline=points!=null;
            outline=points==null ? null : Clipper.TrimCollinear(Path(points));
            if(outline!=null && !Clipper.IsPositive(outline))outline.Reverse();
            Rebuild();
        }
        bool roomOutline;

        // Test the timber footprint so a curved edge covering only a corner also caps the post.
        internal bool OverlapsPost(Matrix4x4 post, Bounds bounds)
        {
            Capture();
            var matrix=transform.worldToLocalMatrix*post;
            var footprint=new List<Vector2>(4);
            void Corner(float x,float z) => footprint.Add(Project(matrix.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z)),CutAxis.Y));
            Corner(bounds.min.x,bounds.min.z); Corner(bounds.max.x,bounds.min.z);
            Corner(bounds.max.x,bounds.max.z); Corner(bounds.min.x,bounds.max.z);
            return Clipper.Intersect(Subject(),new Paths64 { Path(footprint) },FillRule.NonZero).Count!=0;
        }

        internal float PlatformUnderside
        {
            get { Capture(); return transform.TransformPoint(original.bounds.min).y; }
        }

        internal void SetChildPlatforms(IEnumerable<RuntimeCutSurface> children)
        {
            bool changed = false;
            int count = 0;
            foreach (var child in children)
            {
                child.Capture();
                var bounds = child.original.bounds;
                var matrix = transform.worldToLocalMatrix * child.transform.localToWorldMatrix;
                Vector3 Corner(float x,float z) => matrix.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z));
                var corner = Corner(bounds.min.x,bounds.min.z);
                var vertices = child.Subject()[0].Select(pt => {
                    var v=Point(pt);
                    return Project(Corner(v.x,v.y),CutAxis.Y);
                }).ToList();
                var path=Path(vertices);
                Capture();
                if (Clipper.Intersect(Subject(),new Paths64 { path },FillRule.NonZero).Count==0) continue;
                if (count == platformInsets.Count) { platformInsets.Add((path,corner.y)); changed = true; }
                else if (!platformInsets[count].path.SequenceEqual(path) || Mathf.Abs(platformInsets[count].height-corner.y) > .0001f)
                {
                    platformInsets[count] = (path,corner.y);
                    changed = true;
                }
                count++;
            }
            if (count < platformInsets.Count)
            {
                platformInsets.RemoveRange(count,platformInsets.Count-count);
                changed = true;
            }
            if (changed) Rebuild();
        }

        internal struct PlatformRiser
        {
            public Vector2 a,b;
            public float height;
            public bool adjoinsDeck;
        }

        // Clipper may split a footprint edge at an ordinary floor opening or another platform.
        static bool OnBoundary(Point64 a, Point64 b, Paths64 contours)
        {
            static bool OnSegment(double x,double y,Point64 p,Point64 q)
            {
                double dx=q.X-p.X, dy=q.Y-p.Y, len=Math.Sqrt(dx*dx+dy*dy);
                if (len==0) return false;
                double along=(x-p.X)*dx+(y-p.Y)*dy;
                return along>=-len && along<=len*len+len && Math.Abs((x-p.X)*dy-(y-p.Y)*dx)<=1.5*len;
            }
            double x=(a.X+b.X)*.5,y=(a.Y+b.Y)*.5;
            foreach (var contour in contours)
                for (int i=0;i<contour.Count;i++)
                    if (OnSegment(x,y,contour[i],contour[(i+1)%contour.Count])) return true;
            return false;
        }

        Paths64 CutChildPlatforms(Paths64 deck,out List<PlatformRiser> walls)
        {
            walls = null;
            if (platformInsets.Count==0) return deck;
            var footprints=new Paths64(platformInsets.Select(p=>p.path));
            var result=Clipper.Difference(deck,footprints,FillRule.NonZero);
            walls=new List<PlatformRiser>();
            for (int i=0;i<footprints.Count;i++)
            {
                var inset=platformInsets[i];
                if (Mathf.Abs(inset.height-original.bounds.max.y)<.0001f) continue;
                var footprint=new Paths64 { inset.path };
                var overlap=Clipper.Intersect(deck,footprint,FillRule.NonZero);
                if (footprints.Count>1)
                    overlap=Clipper.Difference(overlap,new Paths64(footprints.Where((p,j)=>i!=j)),FillRule.NonZero);
                foreach (var contour in overlap)
                    for (int j=0;j<contour.Count;j++)
                    {
                        var a=contour[j]; var b=contour[(j+1)%contour.Count];
                        if (OnBoundary(a,b,footprint))
                            walls.Add(new PlatformRiser { a=Point(a), b=Point(b), height=inset.height, adjoinsDeck=OnBoundary(a,b,result) });
                    }
            }
            return result;
        }
    }
}
