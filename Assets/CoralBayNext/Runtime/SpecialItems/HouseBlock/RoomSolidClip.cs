using System;
using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation {
internal sealed class RoomClipBox { public Vector3 origin,size; public Vector3 Min=>origin; public Vector3 Max=>origin+size; }
// Convex pieces are split against room boxes; every cut receives a closed cap.
// Interior unions are made disjoint before combining, avoiding duplicate surfaces.
internal static class RoomSolidClip {
 const float Epsilon=.00005f;
 public static List<List<Vector3>> Read(Mesh mesh,Matrix4x4 matrix){var result=new List<List<Vector3>>();var v=mesh.vertices;var t=mesh.triangles;for(int i=0;i<t.Length;i+=3)result.Add(new List<Vector3>{matrix.MultiplyPoint3x4(v[t[i]]),matrix.MultiplyPoint3x4(v[t[i+1]]),matrix.MultiplyPoint3x4(v[t[i+2]])});return result;}
 static List<List<Vector3>> Half(List<List<Vector3>> input,int axis,float coordinate,bool less){
  var output=new List<List<Vector3>>();var edge=new List<Vector3>();bool removed=false,kept=false;
  foreach(var face in input){var polygon=new List<Vector3>();for(int i=0;i<face.Count;i++){var a=face[i];var b=face[(i+1)%face.Count];float da=(a[axis]-coordinate)*(less?1:-1),db=(b[axis]-coordinate)*(less?1:-1);bool ia=da<=Epsilon,ib=db<=Epsilon;removed|=!ia;kept|=ia;if(ia)polygon.Add(a);if(ia!=ib){var p=Vector3.LerpUnclamped(a,b,da/(da-db));p[axis]=coordinate;polygon.Add(p);if(!edge.Exists(q=>(q-p).sqrMagnitude<Epsilon*Epsilon))edge.Add(p);}}if(polygon.Count>=3)output.Add(polygon);}
  if(removed&&kept&&edge.Count>=3){var center=Vector3.zero;foreach(var p in edge)center+=p;center/=edge.Count;int u=(axis+1)%3,v=(axis+2)%3;edge.Sort((a,b)=>Mathf.Atan2(a[v]-center[v],a[u]-center[u]).CompareTo(Mathf.Atan2(b[v]-center[v],b[u]-center[u])));if(!less)edge.Reverse();output.Add(edge);}
  return output;
 }
 static bool HasVolume(List<List<Vector3>> shape){bool first=true;var bounds=new Bounds();foreach(var face in shape)foreach(var point in face){if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);}return !first&&bounds.size.x>Epsilon&&bounds.size.y>Epsilon&&bounds.size.z>Epsilon;}
 static List<List<Vector3>> Inside(List<List<Vector3>> shape,RoomClipBox box){for(int a=0;a<3;a++){shape=Half(shape,a,box.Max[a],true);shape=Half(shape,a,box.Min[a],false);}return HasVolume(shape)?shape:new List<List<Vector3>>();}
 static List<List<List<Vector3>>> Outside(List<List<Vector3>> shape,RoomClipBox box){var pieces=new List<List<List<Vector3>>>();for(int a=0;a<3&&shape.Count>0;a++){var high=Half(shape,a,box.Max[a],false);if(HasVolume(high))pieces.Add(high);shape=Half(shape,a,box.Max[a],true);var low=Half(shape,a,box.Min[a],true);if(HasVolume(low))pieces.Add(low);shape=Half(shape,a,box.Min[a],false);}return pieces;}
 public static Mesh Cut(Mesh original,Matrix4x4 toRoom,List<RoomClipBox> rooms,bool interior){
  var source=Read(original,toRoom);var pieces=new List<List<List<Vector3>>>();
  if(interior){for(int i=0;i<rooms.Count;i++){var chunk=Inside(source,rooms[i]);var candidates=new List<List<List<Vector3>>>{chunk};for(int j=0;j<i;j++){var next=new List<List<List<Vector3>>>();foreach(var p in candidates)next.AddRange(Outside(p,rooms[j]));candidates=next;}pieces.AddRange(candidates);}}
  else{pieces.Add(source);foreach(var room in rooms){var next=new List<List<List<Vector3>>>();foreach(var p in pieces)next.AddRange(Outside(p,room));pieces=next;}}
  var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();var inverse=toRoom.inverse;
  foreach(var piece in pieces)foreach(var face in piece)for(int i=1;i+1<face.Count;i++){int start=vertices.Count;foreach(var p in new[]{face[0],face[i],face[i+1]}){var local=inverse.MultiplyPoint3x4(p);vertices.Add(local);uv.Add(new Vector2(local.x,local.z));}triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);}
  var mesh=new Mesh{name="Room clipped solid",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
 }
}
}
