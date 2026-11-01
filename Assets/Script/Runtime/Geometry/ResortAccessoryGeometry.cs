using UnityEngine;
namespace Seaside {
public static partial class ResortGeometry {
 public static GameObject CreateEntrance()=>ResortContentLibrary.Current.CreateVisual(31);
 public static GameObject CreateWaterVillaPreview(int kind)=>ResortContentLibrary.Current.CreateVisual(kind);
}
}
