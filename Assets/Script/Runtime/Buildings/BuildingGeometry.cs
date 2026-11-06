using UnityEngine;
namespace Seaside {
public static class BuildingGeometry {
 public static int PlaneIndex(int axis,int sign,float plane)=>1000+(axis*2+(sign>0?1:0))*200001+Mathf.RoundToInt(plane*1000)+100000;
 public static int WallPlaneIndex(Vector3 normal,Vector3 point){
  if(Mathf.Abs(normal.z)<.00001f)return PlaneIndex(0,normal.x>0?1:-1,point.x);
  if(Mathf.Abs(normal.x)<.00001f)return PlaneIndex(2,normal.z>0?1:-1,point.z);
  int angle=Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(normal.x,normal.z)*Mathf.Rad2Deg,360)*10);
  unchecked{return 0x40000000+angle*1000003+Mathf.RoundToInt(Vector3.Dot(normal,point)*1000);}
 }
 public static bool SurfaceOverlapsBlock(Mesh mesh,Matrix4x4 toBuilding,RoomBlock block){
  if(!mesh||block==null)return false;var vertices=mesh.vertices;var triangles=mesh.triangles;var inverse=Quaternion.Inverse(block.Orientation);var half=new Vector2(block.size.x/2,block.size.z/2);
  for(int i=0;i+2<triangles.Length;i+=3){var a=inverse*(toBuilding.MultiplyPoint3x4(vertices[triangles[i]])-block.origin);var b=inverse*(toBuilding.MultiplyPoint3x4(vertices[triangles[i+1]])-block.origin);var c=inverse*(toBuilding.MultiplyPoint3x4(vertices[triangles[i+2]])-block.origin);var p=new Vector2(a.x,a.z);var q=new Vector2(b.x,b.z);var r=new Vector2(c.x,c.z);if(Mathf.Abs((q.x-p.x)*(r.y-p.y)-(q.y-p.y)*(r.x-p.x))<.000001f)continue;if(TriangleIntersectsRectangle(p,q,r,half))return true;}
  return false;
 }
 static bool TriangleIntersectsRectangle(Vector2 a,Vector2 b,Vector2 c,Vector2 half){
  if(!Overlap(Vector2.right,a,b,c,half)||!Overlap(Vector2.up,a,b,c,half))return false;
  var ab=b-a;var bc=c-b;var ca=a-c;return Overlap(new Vector2(-ab.y,ab.x),a,b,c,half)&&Overlap(new Vector2(-bc.y,bc.x),a,b,c,half)&&Overlap(new Vector2(-ca.y,ca.x),a,b,c,half);
 }
 static bool Overlap(Vector2 axis,Vector2 a,Vector2 b,Vector2 c,Vector2 half){
  if(axis.sqrMagnitude<.0000001f)return true;float x=Vector2.Dot(axis,a),y=Vector2.Dot(axis,b),z=Vector2.Dot(axis,c);float min=Mathf.Min(x,Mathf.Min(y,z)),max=Mathf.Max(x,Mathf.Max(y,z));float extent=Mathf.Abs(axis.x)*half.x+Mathf.Abs(axis.y)*half.y;return max>-extent+.000001f&&min<extent-.000001f;
 }
}
}
