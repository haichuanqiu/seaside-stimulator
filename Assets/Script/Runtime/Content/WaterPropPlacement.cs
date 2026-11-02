using UnityEngine;
namespace Seaside {
public static class WaterPropPlacement {
 public const float SurfaceY=-.05f;
 public static bool TryPoint(Ray ray,float reach,out Vector3 point,out float distance){
  if(PoolWater.Raycast(ray,reach,out point,out distance))return true;
  var plane=new Plane(Vector3.up,Vector3.up*SurfaceY);point=Vector3.zero;
  if(!plane.Raycast(ray,out distance)||distance>reach)return false;
  point=ray.GetPoint(distance);return true;
 }
}
}
