using System;
using UnityEngine;

namespace CoralConstruction.Core {
 // All coordinates are relative to the house root. Forward points out of the entrance.
 [Serializable]
 public struct HouseEntrancePose {
  public Vector3 position;
  public Quaternion rotation;
  public HouseEntrancePose(Vector3 position,Quaternion rotation){this.position=position;this.rotation=rotation;}
 }
 public readonly struct HousePlacementPose {
  public readonly Vector3 Position;
  public readonly Quaternion Rotation;
  public readonly float Scale;
  public HousePlacementPose(Vector3 position,Quaternion rotation,float scale){Position=position;Rotation=rotation;Scale=scale;}
 }
 public static class HouseEndpointPlacement {
  // outwardDirection points from the path interior to its endpoint. Entrance forward
  // faces the incoming path, so the two directions are opposite.
  public static bool TryCalculate(Vector3 endpoint,Vector3 outwardDirection,HouseEntrancePose entrance,float uniformScale,out HousePlacementPose result){
   result=default;
   if(!Finite(endpoint) || !Finite(outwardDirection) || !Finite(entrance.position) || !Finite(entrance.rotation) || !Finite(uniformScale) || uniformScale<=0 || Quaternion.Dot(entrance.rotation,entrance.rotation)<.000001f)return false;
   outwardDirection.y=0;if(outwardDirection.sqrMagnitude<.000001f)return false;
   var facing=Quaternion.LookRotation(-outwardDirection.normalized,Vector3.up);
   var rotation=facing*Quaternion.Inverse(Quaternion.Normalize(entrance.rotation));
   result=new HousePlacementPose(endpoint-rotation*(entrance.position*uniformScale),rotation,uniformScale);return true;
  }
  static bool Finite(float x)=>!float.IsNaN(x) && !float.IsInfinity(x);
  static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
  static bool Finite(Quaternion q)=>Finite(q.x)&&Finite(q.y)&&Finite(q.z)&&Finite(q.w);
 }
}
