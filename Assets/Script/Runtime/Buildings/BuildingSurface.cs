using UnityEngine;
using System;
using System.Collections.Generic;
namespace Seaside {
public class BuildingSurface:MonoBehaviour {
 public bool polygon;
 [System.NonSerialized] public bool retired,removed;
 public Mesh ownedMesh;
 void OnDestroy(){if(ownedMesh)Destroy(ownedMesh);}
 public int axis,sign;public float bottom,top;public Vector3 normal;public ResortWall wall;
 public string GeometryKey(Transform house){
  var solid=GetComponent<CuttableSolid>();var mesh=solid?solid.SourceMesh:GetComponent<MeshFilter>()?.sharedMesh;
  if(!mesh)throw new InvalidOperationException("房屋表面缺少网格");
  var matrix=Matrix4x4.identity;var current=transform;while(current&&current!=house){matrix=Matrix4x4.TRS(current.localPosition,current.localRotation,current.localScale)*matrix;current=current.parent;}if(current!=house)throw new InvalidOperationException("房屋表面不属于指定房屋");var points=new List<string>();
  foreach(var vertex in mesh.vertices){var p=matrix.MultiplyPoint3x4(vertex);points.Add(FormattableString.Invariant($"{Mathf.RoundToInt(p.x*1000)},{Mathf.RoundToInt(p.y*1000)},{Mathf.RoundToInt(p.z*1000)}"));}
  points.Sort(StringComparer.Ordinal);unchecked{ulong hash=14695981039346656037UL;foreach(var point in points){foreach(char c in point){hash^=c;hash*=1099511628211UL;}hash^=255;hash*=1099511628211UL;}return FormattableString.Invariant($"surface:{axis}:{sign}:{hash:x16}");}
 }
}
}
