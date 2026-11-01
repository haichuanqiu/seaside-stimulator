using UnityEngine;
namespace Seaside {
public static class YachtGeometry {
 public static GameObject Create()=>YachtConfiguration.Current.CreateVessel();
}
}
