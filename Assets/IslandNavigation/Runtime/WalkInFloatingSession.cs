using System.Collections.Generic;
using CoralBay.Building;
using CoralBay.WalkIn;
using UnityEngine;

namespace CoralBay.IslandNavigation {
 // Composition boundary: translates saved placement state into Walk In inputs.
 internal sealed class WalkInFloatingSession {
  readonly List<WalkInFloatingProp> active=new List<WalkInFloatingProp>();
  public void Begin(Transform layout, Transform viewer, BuildingWaterWorld water) {
   End();if(!layout || !water)return;
   foreach(var prop in layout.GetComponentsInChildren<WalkInFloatingProp>(true)) {
    if(!prop.gameObject.activeInHierarchy)continue;var item=prop.GetComponent<BuildingItem>();
    if(!item || !item.canPlaceOnWater || string.IsNullOrEmpty(item.waterSurfaceId) || !water.TryHeight(item.waterSurfaceId,item.transform.position,out _))continue;
    water.TryGetRegion(item.waterSurfaceId,out var region);prop.Begin(viewer,region?region.transform:null);active.Add(prop);
   }
  }
  public void End(){foreach(var prop in active)if(prop)prop.End();active.Clear();}
 }
}
