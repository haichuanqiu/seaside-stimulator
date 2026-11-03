using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

namespace Seaside {
public partial class ResortBuilding {
 const double FootprintPrecision = 100000;

 public static int WallPlaneIndex(Vector3 normal, Vector3 point){
  if (Mathf.Abs(normal.z) < .00001f) return PlaneIndex(0, normal.x > 0 ? 1 : -1, point.x);
  if (Mathf.Abs(normal.x) < .00001f) return PlaneIndex(2, normal.z > 0 ? 1 : -1, point.z);
  int angle = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg, 360) * 10);
  unchecked { return 0x40000000 + angle * 1000003 + Mathf.RoundToInt(Vector3.Dot(normal, point) * 1000); }
 }

 void BuildRotatedEnvelope(){
  var footprints = new Dictionary<RoomBlock, Path64>();
  var heights = new SortedSet<float>();
  foreach (var block in blocks){
   var path = new Path64();
   foreach (var corner in new[]{new Vector2(-1,-1), new Vector2(1,-1), new Vector2(1,1), new Vector2(-1,1)}){
    var p = block.origin + block.Orientation * new Vector3(corner.x * block.size.x / 2, 0, corner.y * block.size.z / 2);
    path.Add(new Point64(p.x * FootprintPrecision, p.z * FootprintPrecision));
   }
   footprints.Add(block, path);
   heights.Add(block.origin.y);
   heights.Add(block.origin.y + block.size.y);
  }
  var levels = new List<float>(heights);
  var below = new Paths64();
  for (int i = 0; i < levels.Count; i++){
   float bottom = levels[i];
   float top = i + 1 < levels.Count ? levels[i + 1] : bottom;
   var active = new Paths64();
   var floors = new Paths64();
   foreach (var block in blocks){
    if (block.origin.y <= bottom && block.origin.y + block.size.y >= top && top > bottom)
     active.Add(footprints[block]);
    if (block.origin.y == bottom) floors.Add(footprints[block]);
   }
   var above = Clipper.Union(active, FillRule.NonZero);
   floors.AddRange(Clipper.Difference(above, below, FillRule.NonZero));
   BuildPolygonPlate(Clipper.Union(floors, FillRule.NonZero), bottom, false);
   BuildPolygonPlate(Clipper.Difference(below, above, FillRule.NonZero), bottom, true);
   foreach (var contour in above) for (int edge = 0; edge < contour.Count; edge++){
    var a = contour[edge];
    var b = contour[(edge + 1) % contour.Count];
    var start = new Vector3((float)(a.X / FootprintPrecision), bottom, (float)(a.Y / FootprintPrecision));
    var end = new Vector3((float)(b.X / FootprintPrecision), bottom, (float)(b.Y / FootprintPrecision));
    var direction = end - start;
    if (direction.sqrMagnitude < .000001f) continue;
    var normal = Vector3.Cross(Vector3.up, direction).normalized;
    var center = (start + end) / 2 + Vector3.up * ((top - bottom) / 2);
    float yaw = Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg;
    // Use the source face's exact plane for persisted window anchors.
    int id = WallPlaneIndex(normal, center);
    foreach (var block in blocks) foreach (var localNormal in new[]{Vector3.left, Vector3.right, Vector3.back, Vector3.forward}){
     var faceNormal = block.Orientation * localNormal;
     var face = block.origin + faceNormal * ((localNormal.x != 0 ? block.size.x : block.size.z) / 2);
     if (Vector3.Dot(faceNormal, normal) > .99999f && Mathf.Abs(Vector3.Dot(faceNormal, center - face)) < .0001f)
      id = WallPlaneIndex(faceNormal, face);
    }
    var wall = ResortWall.Create(transform, id, center, yaw, direction.magnitude, wallMat, top - bottom, true);
    wall.openings = windows;
    wall.Rebuild();
    var surface = wall.gameObject.AddComponent<BuildingSurface>();
    surface.axis = Mathf.Abs(normal.x) > Mathf.Abs(normal.z) ? 0 : 2;
    surface.sign = normal[surface.axis] > 0 ? 1 : -1;
    surface.bottom = bottom;
    surface.top = top;
    surface.normal = normal;
    surface.wall = wall;
    surfaces.Add(surface);
   }
   below = above;
  }
 }

 void BuildPolygonPlate(Paths64 footprint, float height, bool roof){
  if (footprint.Count == 0) return;
  var name = roof ? "Module roof" : "Module floor";
  var mesh = CuttableSolid.Extrude(footprint, -ResortWall.FloorThickness, 0, CutAxis.Y, Vector3.up, name);
  var go = new GameObject(name);
  go.transform.SetParent(transform, false);
  go.transform.localPosition = Vector3.up * height;
  go.AddComponent<MeshFilter>().sharedMesh = mesh;
  go.AddComponent<MeshRenderer>().sharedMaterial = roof ? roofMat : floorMat;
  go.AddComponent<MeshCollider>().sharedMesh = mesh;
  var surface = go.AddComponent<BuildingSurface>();
  surface.axis = 1;
  surface.sign = roof ? 1 : -1;
  surface.bottom = surface.top = height;
  surface.normal = roof ? Vector3.up : Vector3.down;
  surface.polygon = true;
  surface.ownedMesh = mesh;
  go.AddComponent<CuttableSolid>();
  surfaces.Add(surface);
 }
}
}
