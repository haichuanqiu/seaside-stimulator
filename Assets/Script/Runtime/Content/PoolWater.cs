using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public sealed class PoolWater:MonoBehaviour {
 [SerializeField,Min(.1f)] float waterDepth=2.4f;
 static readonly HashSet<PoolWater> pools=new HashSet<PoolWater>();
 void OnEnable()=>pools.Add(this);
 void OnDisable()=>pools.Remove(this);
 public static bool ClampToPool(Vector3 anchor,Vector3 desired,float radius,out Vector3 clamped,out float level){
  foreach(var pool in pools){if(!pool)continue;var localAnchor=pool.transform.InverseTransformPoint(anchor);if(Mathf.Abs(localAnchor.x)>.51f||Mathf.Abs(localAnchor.z)>.51f)continue;
   var p=pool.transform.InverseTransformPoint(desired);var scale=pool.transform.lossyScale;
   float mx=Mathf.Min(.49f,radius/Mathf.Max(.01f,Mathf.Abs(scale.x))),mz=Mathf.Min(.49f,radius/Mathf.Max(.01f,Mathf.Abs(scale.z)));
   p.x=Mathf.Clamp(p.x,-.5f+mx,.5f-mx);p.z=Mathf.Clamp(p.z,-.5f+mz,.5f-mz);p.y=0;
   clamped=pool.transform.TransformPoint(p);level=pool.transform.position.y;return true;
  }clamped=desired;level=0;return false;
 }
 public static bool At(Vector3 point,out float height){foreach(var pool in pools){if(!pool)continue;var p=pool.transform.InverseTransformPoint(point);if(Mathf.Abs(p.x)<.5f&&Mathf.Abs(p.z)<.5f){height=pool.transform.position.y;return true;}}height=0;return false;}
 public static bool Raycast(Ray ray,float reach,out Vector3 point,out float distance){point=Vector3.zero;distance=reach;bool found=false;foreach(var pool in pools){if(!pool)continue;var plane=new Plane(pool.transform.up,pool.transform.position);if(!plane.Raycast(ray,out float d)||d<0||d>=distance)continue;var p=pool.transform.InverseTransformPoint(ray.GetPoint(d));if(Mathf.Abs(p.x)>=.5f||Mathf.Abs(p.z)>=.5f)continue;point=ray.GetPoint(d);distance=d;found=true;}return found;}
 public static bool Surface(Vector3 point,out float height){foreach(var pool in pools){if(!pool)continue;var p=pool.transform.InverseTransformPoint(point);float depth=pool.transform.position.y-point.y;if(Mathf.Abs(p.x)<.5f&&Mathf.Abs(p.z)<.5f&&depth>0&&depth<pool.waterDepth){height=pool.transform.position.y;return true;}}height=0;return false;}
}
}
