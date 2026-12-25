using System.Collections.Generic;
using System.Linq;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // Assign the already cut shell to its source blocks. Openings and the floor union stay intact.
    internal static class CoreFinishRegions
    {
        internal static List<PlanarSurface> AssignInteriorReturns(IReadOnlyList<PlanarSurface> returns,CoreOccupancyData core) =>
            Split(returns,core,"interiorWall");

        public static FloorCeilingResult Assign(FloorCeilingResult slabs, CoreOccupancyData core) =>
            new FloorCeilingResult(Split(slabs.Floors,core,"floor"), Split(slabs.Ceilings,core,"ceiling"));

        public static WallGeometryResult Assign(WallGeometryResult walls, CoreOccupancyData core) =>
            new WallGeometryResult(Split(walls.ExteriorWalls,core,"wall"),
                Split(walls.InteriorWalls,core,"interiorWall"), Split(walls.OpeningReveals,core,"wall"));

        static List<PlanarSurface> Split(IReadOnlyList<PlanarSurface> input, CoreOccupancyData core, string slot)
        {
            var output = new List<PlanarSurface>();
            // Stable priority where two footprints overlap, regardless of hierarchy enumeration order.
            var owners = core.SourceVolumes.Where(v=>v.OwnerId!=null)
                .OrderBy(v=>v.OwnerId,System.StringComparer.Ordinal).ToLookup(v=>v.FloorIndex);
            bool wall = slot=="wall" || slot=="interiorWall";
            var boxes = new Dictionary<CoreVolume,Vector3[]>();
            var polygonPrisms = new Dictionary<CoreVolume,List<Vector3[]>>();
            foreach(var surface in input)
            {
                int level = surface.FloorIndex - (surface.Kind==SurfaceKind.Ceiling ? 1 : 0);
                var remaining = surface.Region;
                var candidates = owners[level] as IList<CoreVolume> ?? owners[level].ToArray();
                for(int i=0; i<candidates.Count && !remaining.IsEmpty; i++)
                {
                    var owner = candidates[i];
                    var region = remaining;
                    if(i+1<candidates.Count)
                    {
                        float padding=wall ? core.WallThickness+.001f : 0f;
                        Paths64 clip;
                        if(owner.Corners!=null)
                        {
                            if(!boxes.TryGetValue(owner,out var box))
                                boxes[owner]=box=Expanded(owner.Corners,padding,wall?.0005f:.2f);
                            var section=GeometryMath.Section(surface.Plane,box,true);
                            if(section.Count<3)continue;
                            clip=new Paths64 { section };
                        }
                        else
                        {
                            if(!polygonPrisms.TryGetValue(owner,out var prisms))
                            {
                                var paths2D=owner.Footprint.CopyPaths();
                                if(wall)paths2D=Clipper.InflatePaths(paths2D,padding*GeometryMath.Scale,JoinType.Miter,EndType.Polygon);
                                polygonPrisms[owner]=prisms=GeometryMath.Triangulate(new PolygonSet2D(paths2D))
                                    .Select(t=>GeometryMath.Prism(t,owner.BottomY-(wall?.0005f:.2f),owner.TopY+(wall?.0005f:.2f))).ToList();
                            }
                            clip=new Paths64(prisms.Select(prism=>GeometryMath.Section(surface.Plane,prism)).Where(s=>s.Count>=3));
                            if(clip.Count==0)continue;
                        }
                        var paths = remaining.CopyPaths();
                        region = new PolygonSet2D(Clipper.Intersect(paths,clip,FillRule.NonZero));
                        if(region.IsEmpty)continue;
                        remaining = new PolygonSet2D(Clipper.Difference(paths,clip,FillRule.NonZero));
                    }
                    bool outerFace = surface.Kind == SurfaceKind.Ceiling && surface.Plane.Normal.y > .5f;
                    string finishSlot = outerFace ? "ceilingExterior" : slot;
                    string group = outerFace ? surface.GroupId+" exterior" : surface.GroupId;
                    output.Add(new PlanarSurface(surface.Plane,region,finishSlot+":"+owner.OwnerId,
                        group+"/"+owner.OwnerId,surface.FloorIndex,surface.Kind,surface.VertexColor,surface.OpeningCuts));
                }
                if(candidates.Count==0)output.Add(surface);
            }
            return output;
        }

        static Vector3[] Expanded(Vector3[] corners,float padding,float vertical)
        {
            var x=(corners[1]-corners[0]).normalized*padding;
            var z=(corners[4]-corners[0]).normalized*padding;
            var result=new Vector3[8];
            for(int i=0;i<8;i++)
                result[i]=corners[i]+((i&1)==0?-x:x)+((i&4)==0?-z:z)+Vector3.up*((i&2)==0?-vertical:vertical);
            return result;
        }
    }
}
