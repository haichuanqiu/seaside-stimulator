using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // Authoring inputs contain parameters only. No generated polygons or Unity meshes.
    internal sealed class BuildingInstance
    {
        public string Id;
        public Matrix4x4 LocalToWorld;
        public CoreVolumeParameters[] CoreVolumes = Array.Empty<CoreVolumeParameters>();
        public BuildingPartParameters[] Parts = Array.Empty<BuildingPartParameters>();
    }
    internal sealed class CoreVolumeParameters
    {
        public int FloorIndex;
        public Vector2[] Footprint;
        public Vector3 Center, Size;
    }
    public enum BuildingPartKind { ConeRoof, Balcony, AdjustableRidgeRoof, FlatRoof, TaperedRoom, GableCover }
    internal enum CeilingSurface { Default, Vault, FlatFrame }
    internal sealed class BuildingPartParameters
    {
        public string Id;
        public int FloorIndex;
        public BuildingPartKind Kind;
        public CeilingSurface Ceiling;
        public Vector2[] Footprint;
        public Vector3 Center;
        public float SupportHeight, Length, Width, RidgeHeight, WallLength, WallWidth;
        public float LeftExtension,RightExtension,FrontExtension,BackExtension;
        public float RidgeFrontInset, RidgeBackInset;
        public float ConeRadiusScale=1f;
    }
    internal sealed class Opening
    {
        public FloorCutProfile Profile;
        public Vector2[] WindowBand;
        public bool HasSill=true,HasLintel=true;
        public Vector3[] Corners(Vector3 size)
        {
            var corners=GeometryMath.BoxCorners(LocalToWorld,Center,size);
            if(WindowBand==null)return corners;
            for(int i=0;i<8;i++)
            {
                var p=WindowBand[i%4];
                corners[i]=LocalToWorld.MultiplyPoint3x4(new Vector3(p.x,p.y,Center.z+(i<4 ? -.5f : .5f)*size.z));
            }
            return corners;
        }
        public bool DrawJamb(int[] indices)=>(indices[0]!=2 || HasLintel) && (indices[0]!=0 || indices[1]!=1 || HasSill);
        public int? StairFloor;
        public string Id;
        public Matrix4x4 LocalToWorld;
        public Vector3 Center, Size;
    }
    internal sealed class CoreVolume
    {
        public readonly int FloorIndex;
        public readonly float BottomY, TopY;
        public readonly PolygonSet2D Footprint;
        public readonly string OwnerId;
        public readonly Vector3[] Corners;
        public CoreVolume(int floor, float bottom, float top, PolygonSet2D footprint, string ownerId=null, Vector3[] corners=null)
        { FloorIndex = floor; BottomY = bottom; TopY = top; Footprint = footprint; OwnerId=ownerId; Corners=corners; }
    }
    internal sealed class BuildingPart
    {
        public readonly string Id, OwnerId;
        public readonly int FloorIndex;
        public readonly BuildingPartKind Kind;
        public readonly CeilingSurface Ceiling;
        public readonly Vector3 Center, AxisX, AxisY, AxisZ;
        public readonly Vector2[] WallOutline;
        public bool IsRoomRoof=>SupportHeight==0 && Kind is (BuildingPartKind.GableCover or BuildingPartKind.AdjustableRidgeRoof or BuildingPartKind.ConeRoof);
        public readonly float SupportHeight, Length, Width, RidgeHeight, WallLength, WallWidth;
        public readonly float LeftExtension,RightExtension,FrontExtension,BackExtension;
        public readonly float RidgeFrontInset, RidgeBackInset, ConeRadiusScale;
        public BuildingPart(BuildingPartParameters p, Matrix4x4 matrix, string id)
        {
            Id=id;
            int separator=id.LastIndexOf('/');
            OwnerId=separator<0 ? id : id.Substring(0,separator);
            FloorIndex=p.FloorIndex; Kind=p.Kind; Ceiling=p.Ceiling; ConeRadiusScale=p.ConeRadiusScale; Center=matrix.MultiplyPoint3x4(p.Center);
            var x=matrix.MultiplyVector(Vector3.right);var y=matrix.MultiplyVector(Vector3.up);var z=matrix.MultiplyVector(Vector3.forward);
            if(p.Footprint is { Length: >=3 })
            {
                WallOutline=new Vector2[p.Footprint.Length];
                for(int i=0;i<WallOutline.Length;i++)
                {
                    var point=p.Footprint[i];
                    var world=matrix.MultiplyPoint3x4(new Vector3(point.x*p.WallWidth,p.Center.y,point.y*p.WallLength));
                    WallOutline[i]=new Vector2(world.x,world.z);
                }
            }
            AxisX=x.normalized;AxisY=y.normalized;AxisZ=z.normalized;
            SupportHeight=p.SupportHeight*y.magnitude;
            Length=p.Length*z.magnitude;Width=p.Width*x.magnitude;RidgeHeight=p.RidgeHeight*y.magnitude;
            WallLength=p.WallLength*z.magnitude;WallWidth=p.WallWidth*x.magnitude;
            FrontExtension=p.FrontExtension*z.magnitude;BackExtension=p.BackExtension*z.magnitude;
            LeftExtension=p.LeftExtension*x.magnitude;RightExtension=p.RightExtension*x.magnitude;
            RidgeFrontInset=p.RidgeFrontInset*z.magnitude;RidgeBackInset=p.RidgeBackInset*z.magnitude;
        }
        public bool SameParameters(BuildingPart p) => SameExceptConeDimensions(p) && RidgeHeight==p.RidgeHeight && ConeRadiusScale==p.ConeRadiusScale;
        public bool SameExceptConeDimensions(BuildingPart p) => p != null && (WallOutline==p.WallOutline || WallOutline!=null && p.WallOutline!=null && WallOutline.SequenceEqual(p.WallOutline)) && Id==p.Id && FloorIndex==p.FloorIndex && Kind==p.Kind && Ceiling==p.Ceiling && AxisX.Equals(p.AxisX) && AxisY.Equals(p.AxisY) && AxisZ.Equals(p.AxisZ) && Center.Equals(p.Center) && SupportHeight==p.SupportHeight && Length==p.Length && Width==p.Width && WallLength==p.WallLength && WallWidth==p.WallWidth && FrontExtension==p.FrontExtension && BackExtension==p.BackExtension && LeftExtension==p.LeftExtension && RightExtension==p.RightExtension && RidgeFrontInset==p.RidgeFrontInset && RidgeBackInset==p.RidgeBackInset;
    }
    internal sealed class ResolvedBuildingData
    {
        public readonly IReadOnlyList<CoreVolume> CoreVolumes;
        public readonly IReadOnlyList<BuildingPart> Parts;
        public ResolvedBuildingData(List<CoreVolume> volumes,List<BuildingPart> parts)
        { CoreVolumes=volumes.AsReadOnly(); Parts=parts.AsReadOnly(); }
    }
    // Clipper's mutable collections never escape the shared cache.
    internal sealed class PolygonSet2D
    {
        readonly Paths64 paths;
        public PolygonSet2D(Paths64 value) { paths=Copy(value); }
        public Paths64 CopyPaths() => Copy(paths);
        public bool IsEmpty => paths.Count==0;
        static Paths64 Copy(Paths64 source)
        { var result=new Paths64(); foreach(var path in source) result.Add(new Path64(path)); return result; }
        public bool SameAs(PolygonSet2D other)
        {
            if(other==null||paths.Count!=other.paths.Count)return false;
            for(int i=0;i<paths.Count;i++) { if(paths[i].Count!=other.paths[i].Count)return false; for(int j=0;j<paths[i].Count;j++)if(paths[i][j].X!=other.paths[i][j].X||paths[i][j].Y!=other.paths[i][j].Y)return false; }
            return true;
        }
    }
    internal readonly struct PlaneData : IEquatable<PlaneData>
    {
        public readonly Vector3 Origin, AxisU, AxisV, Normal;
        public PlaneData(Vector3 origin,Vector3 u,Vector3 v,Vector3 normal)
        { Origin=origin; AxisU=u.normalized; AxisV=v.normalized; Normal=normal.normalized; }
        public Vector2 Project(Vector3 point) { var d=point-Origin; return new Vector2(Vector3.Dot(d,AxisU),Vector3.Dot(d,AxisV)); }
        public Vector3 Unproject(Vector2 point) => Origin+AxisU*point.x+AxisV*point.y;
        public bool Equals(PlaneData p)=>Origin.Equals(p.Origin)&&AxisU.Equals(p.AxisU)&&AxisV.Equals(p.AxisV)&&Normal.Equals(p.Normal);
        public override bool Equals(object obj)=>obj is PlaneData p&&Equals(p);
        public override int GetHashCode() { unchecked { return ((Origin.GetHashCode()*397^AxisU.GetHashCode())*397^AxisV.GetHashCode())*397^Normal.GetHashCode(); } }
    }
    internal sealed class BoundaryLoop
    {
        public readonly bool IsHole;
        public readonly IReadOnlyList<Vector2> Vertices;
        public BoundaryLoop(Path64 path)
        { IsHole=Clipper.Area(path)<0; var vertices=new List<Vector2>(); foreach(var p in path)vertices.Add(GeometryMath.Vector(p)); Vertices=vertices.AsReadOnly(); }
    }
    internal sealed class FloorOccupancyData
    {
        public readonly int FloorIndex;
        public readonly float BottomY,TopY;
        public readonly PolygonSet2D InnerRegion,OuterRegion;
        public readonly IReadOnlyList<BoundaryLoop> InnerBoundaries,OuterBoundaries;
        public FloorOccupancyData(int floor,float bottom,float top,Paths64 inner,Paths64 outer)
        { FloorIndex=floor; BottomY=bottom; TopY=top; InnerRegion=new PolygonSet2D(inner); OuterRegion=new PolygonSet2D(outer); InnerBoundaries=Loops(inner); OuterBoundaries=Loops(outer); }
        static ReadOnlyCollection<BoundaryLoop> Loops(Paths64 paths)
        { var result=new List<BoundaryLoop>(); foreach(var path in paths)result.Add(new BoundaryLoop(path)); return result.AsReadOnly(); }
    }
    internal sealed class CoreOccupancyData
    {
        public readonly IReadOnlyList<CoreVolume> SourceVolumes;
        public readonly IReadOnlyList<FloorOccupancyData> Floors;
        public readonly float WallThickness;
        public readonly CoreOccupancyQuery Query;
        public readonly IReadOnlyList<BuildingPart> Frames,Roofs;
        public readonly RoomInteriorSections Interiors;
        public Paths64 RoofSection(PlaneData plane,BuildingPart part)
        {
            var paths=Query.GetOuterPlaneSection(plane,part?.FloorIndex ?? int.MinValue).CopyPaths();
            if(part!=null)paths.AddRange(Interiors.LowerRoomSection(plane,part.FloorIndex));
            if(part!=null && (Roofs.Count>1 || Roofs.Count==1 && Roofs[0].Id!=part.Id))
                paths.AddRange(Interiors.RoofSection(plane,part.Id,floor:part.FloorIndex));
            return paths;
        }
        public CoreOccupancyData(IReadOnlyList<CoreVolume> sources,List<FloorOccupancyData> floors,float thickness,IReadOnlyList<BuildingPart> frames=null,IReadOnlyList<BuildingPart> roofs=null)
        { SourceVolumes=sources; Floors=floors.AsReadOnly(); WallThickness=thickness; Frames=frames??Array.Empty<BuildingPart>(); Query=new CoreOccupancyQuery(Floors,Frames,thickness);
            Roofs=roofs??Array.Empty<BuildingPart>(); Interiors=new RoomInteriorSections(sources,Frames,Roofs,thickness); }
    }
    internal enum SurfaceKind { ExteriorWall, InteriorWall, OpeningReveal, Floor, Ceiling, Roof, Detail, RoofDecoration, PavilionPost }
    internal sealed class PlanarSurface
    {
        public readonly PlaneData Plane;
        public readonly PolygonSet2D Region;
        public readonly string MaterialId, GroupId;
        public readonly int FloorIndex;
        public readonly SurfaceKind Kind;
        public bool IsRoofAssembly => Kind is SurfaceKind.Roof or SurfaceKind.PavilionPost;
        public readonly System.Func<Vector3,Color> VertexColor;
        // In the wall plane before material ownership splits. Empty means no jambs.
        public readonly PolygonSet2D OpeningCuts;
        public PlanarSurface(PlaneData plane,PolygonSet2D region,string material,string group,int floor,SurfaceKind kind=SurfaceKind.Detail,System.Func<Vector3,Color> vertexColor=null,PolygonSet2D openingCuts=null)
        { Plane=plane; Region=region; MaterialId=material; GroupId=group; FloorIndex=floor; Kind=kind; VertexColor=vertexColor; OpeningCuts=openingCuts; }
    }
    internal readonly struct ClippedSegment
    {
        public readonly Vector3 Start,End;
        public readonly bool StartTouchesCore,EndTouchesCore;
        public ClippedSegment(Vector3 start,Vector3 end,bool startTouchesCore=false,bool endTouchesCore=false){Start=start;End=end;StartTouchesCore=startTouchesCore;EndTouchesCore=endTouchesCore;}
    }
    internal sealed class GeneratedSegment
    {
        public readonly Vector3 Start,End;
        public readonly float Radius;
        public readonly string MaterialId;
        public GeneratedSegment(Vector3 start,Vector3 end,float radius,string material)
        {Start=start;End=end;Radius=radius;MaterialId=material;}
    }
    internal sealed class GeneratedObject
    {
        public readonly string Id,DefinitionId;
        public readonly Matrix4x4 LocalToWorld;
        public GeneratedObject(string id,string definition,Matrix4x4 matrix)
        {Id=id;DefinitionId=definition;LocalToWorld=matrix;}
    }
    internal sealed class WallGeometryResult
    {
        public readonly IReadOnlyList<PlanarSurface> ExteriorWalls,InteriorWalls,OpeningReveals;
        public WallGeometryResult(List<PlanarSurface> exterior,List<PlanarSurface> interior,List<PlanarSurface> reveals)
        { ExteriorWalls=exterior.AsReadOnly(); InteriorWalls=interior.AsReadOnly(); OpeningReveals=reveals.AsReadOnly(); }
    }
    internal sealed class FloorCeilingResult
    {
        public readonly IReadOnlyList<PlanarSurface> Floors,Ceilings;
        public FloorCeilingResult(List<PlanarSurface> floors,List<PlanarSurface> ceilings){Floors=floors.AsReadOnly();Ceilings=ceilings.AsReadOnly();}
    }
    internal sealed class BuildingPartResult
    {
        public readonly string PartId;
        public readonly Vector3[] RadialEaves;
        public readonly RoofFootprint Roof;
        public readonly int FloorIndex;
        public readonly IReadOnlyList<PlanarSurface> Surfaces;
        public readonly IReadOnlyList<GeneratedSegment> Segments;
        public readonly IReadOnlyList<GeneratedObject> Objects;
        public BuildingPartResult(string id,List<PlanarSurface> surfaces,int floor=0,List<GeneratedSegment> segments=null,List<GeneratedObject> objects=null,Vector3[] radialEaves=null,RoofFootprint roof=null)
        { Roof=roof;RadialEaves=radialEaves;PartId=id;FloorIndex=floor;Surfaces=surfaces.AsReadOnly(); Segments=(segments??new List<GeneratedSegment>()).AsReadOnly(); Objects=(objects??new List<GeneratedObject>()).AsReadOnly(); }
    }
    internal sealed class BuildingGeometryResult
    {
        public readonly WallGeometryResult Walls;
        public readonly FloorCeilingResult FloorCeiling;
        public readonly IReadOnlyList<BuildingPartResult> Parts;
        public BuildingGeometryResult(WallGeometryResult walls,FloorCeilingResult floors,List<BuildingPartResult> parts)
        {Walls=walls;FloorCeiling=floors;Parts=parts.AsReadOnly();}
    }
}
