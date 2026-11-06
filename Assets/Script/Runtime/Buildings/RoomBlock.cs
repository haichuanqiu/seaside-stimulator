using System;
using UnityEngine;
namespace Seaside {
[Serializable] public class RoomBlock {
 public string uid,name;
 public int storey;public Vector3 origin; public Vector3 size=new Vector3(6,3.3f,6);
 public float rotation;
 public Quaternion Orientation => Quaternion.Euler(0, rotation, 0);
 Vector3 HalfBounds {
  get {
   var x = Orientation * Vector3.right * (size.x / 2);
   var z = Orientation * Vector3.forward * (size.z / 2);
   return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(z.x), 0, Mathf.Abs(x.z) + Mathf.Abs(z.z));
  }
 }
 public Vector3 Min => origin - HalfBounds;
 public Vector3 Max => origin + HalfBounds + Vector3.up * size.y;
 public bool ContainsFootprint(Vector3 point){var p=Quaternion.Inverse(Orientation)*(point-origin);return Mathf.Abs(p.x)<=size.x/2+.0001f&&Mathf.Abs(p.z)<=size.z/2+.0001f;}
 public bool Contains(Vector3 point){
  var p = Quaternion.Inverse(Orientation) * (point - origin);
  return Mathf.Abs(p.x) <= size.x / 2 + .0001f && Mathf.Abs(p.z) <= size.z / 2 + .0001f &&
   p.y >= -.0001f && p.y <= size.y + .0001f;
 }
 public bool TryOpeningFace(WindowOpening opening,bool requireAlongBounds,out int axis,out int sign){
  axis = -1;
  sign = 1;
  if (opening.anchor.y < origin.y || opening.anchor.y >= origin.y + size.y) return false;
  var local = Quaternion.Inverse(Orientation) * (opening.anchor - origin);
  foreach (int candidateAxis in new[]{0, 2}) foreach (int candidateSign in new[]{-1, 1}){
   var normal = Orientation * (candidateAxis == 0 ? Vector3.right : Vector3.forward) * candidateSign;
   var face = origin + normal * (size[candidateAxis] / 2);
   if (opening.wall != BuildingGeometry.WallPlaneIndex(normal, face)) continue;
   int along = candidateAxis == 0 ? 2 : 0;
   if (requireAlongBounds && Mathf.Abs(local[along]) > size[along] / 2 + .001f) continue;
   axis = candidateAxis;
   sign = candidateSign;
   return true;
  }
  return false;
 }
 public static RoomBlock Base()=>new RoomBlock{origin=new Vector3(0,.26f,0),size=new Vector3(6,3.3f,5.2f)};
}
}
