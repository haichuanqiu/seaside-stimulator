using System.Collections.Generic;
using UnityEngine;

namespace CoralBay.Building {
 public sealed class BuildingWaterWorld : MonoBehaviour {
  public const string SeaId="sea";
  [Tooltip("Mean sea level for placement; waves affect the visual only.")]
  public float seaLevel=-.05f;
  Transform layout;
  readonly Dictionary<string,BuildingWaterRegion> regions=new Dictionary<string,BuildingWaterRegion>();
  int cacheFrame=-1;
  public void Bind(Transform value) { layout=value;regions.Clear();cacheFrame=-1; }
  public bool TryGetRegion(string id,out BuildingWaterRegion area) { RefreshRegions();return regions.TryGetValue(id ?? "",out area) && area; }
  void RefreshRegions() {
   if(cacheFrame==Time.frameCount)return;cacheFrame=Time.frameCount;regions.Clear();
   if(layout)foreach(var area in layout.GetComponentsInChildren<BuildingWaterRegion>(true))if(area && !string.IsNullOrEmpty(area.SurfaceId))regions[area.SurfaceId]=area;
  }
  public bool Raycast(Ray ray,float limit,out Vector3 point,out float distance,out string id,out BuildingItem owner) {
   point=Vector3.zero;distance=limit;id=null;owner=null;
   var sea=new Plane(Vector3.up,new Vector3(0,seaLevel,0));
   if(sea.Raycast(ray,out float d) && d<=distance){distance=d;point=ray.GetPoint(d);id=SeaId;}
   RefreshRegions();foreach(var entry in regions) {
    var area=entry.Value;if(!area || !area.Raycast(ray,out d,out var p) || d>distance)continue;
    distance=d;point=p;id=entry.Key;owner=area.Owner;
   }
   return !string.IsNullOrEmpty(id);
  }
  public bool TryHeight(string id,Vector3 point,out float height) {
   height=seaLevel;if(id==SeaId)return true;
   if(!regions.TryGetValue(id,out var area) || !area) {cacheFrame=-1;RefreshRegions();regions.TryGetValue(id,out area);}
   if(area && area.isActiveAndEnabled && area.gameObject.activeInHierarchy && area.Contains(point)){height=area.transform.position.y;return true;}
   return false;
  }
 }
}
