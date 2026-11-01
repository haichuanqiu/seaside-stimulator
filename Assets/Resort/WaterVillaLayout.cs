using UnityEngine;
namespace Seaside {
// Shared by the catalog preview, actual instantiation, and legacy preset migration.
public static class WaterVillaLayout {
 public static readonly Vector3 EntryPosition=new Vector3(5.7f,.235f,0);
 public const float EntryAngle=-90;
 public static readonly Vector3 PoolPosition=new Vector3(-6,.25f,0);
 public static readonly Vector3 NetPosition=new Vector3(-1.5f,.4f,-5.5f);
 // The ladder starts on the rear deck; the flume descends away from the house.
 public static readonly Vector3 SlidePosition=new Vector3(0,0,8);
 public const float SlideAngle=0;
}
}
