using System;
using UnityEngine;

namespace CoralConstruction.Core {
 public static class ConstructionTransform {
  // Reject shear instead of silently changing a child's shape.
  public static void Decompose(Matrix4x4 matrix,out Vector3 position,out Quaternion rotation,out Vector3 scale){
   position=matrix.GetColumn(3);var x=(Vector3)matrix.GetColumn(0);var y=(Vector3)matrix.GetColumn(1);var z=(Vector3)matrix.GetColumn(2);scale=new Vector3(x.magnitude,y.magnitude,z.magnitude);
   if(scale.x<.00001f || scale.y<.00001f || scale.z<.00001f || Vector3.Dot(Vector3.Cross(x,y),z)<=0)throw new InvalidOperationException("Transform must have positive scale.");
   x/=scale.x;y/=scale.y;z/=scale.z;if(Mathf.Abs(Vector3.Dot(x,y))>.0001f || Mathf.Abs(Vector3.Dot(x,z))>.0001f || Mathf.Abs(Vector3.Dot(y,z))>.0001f)throw new InvalidOperationException("This operation would shear a child; use uniform group scale.");
   rotation=Quaternion.LookRotation(z,y);
  }
 }
}
