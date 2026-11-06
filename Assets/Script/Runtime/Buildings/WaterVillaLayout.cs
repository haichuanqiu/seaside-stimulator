using UnityEngine;
namespace Seaside {
public static class WaterVillaLayout {
 public static Vector3 EntryPosition=>ResortContentLibrary.Current.Get(32).entrancePosition;
 public static float EntryAngle=>ResortContentLibrary.Current.Get(32).entranceRotation;
 static ResortEditor.Item Part(int preset,int kind)=>ResortEditor.DocumentItems(ResortContentLibrary.Current.Get(preset).group).Find(item=>item.kind==kind);
 public static Vector3 PoolPosition=>Part(32,1).position;
 public static Vector3 NetPosition=>Part(32,3).position;
 public static Vector3 SlidePosition=>Part(33,2).position;
 public static float SlideAngle=>Part(33,2).rotation;
}
}
