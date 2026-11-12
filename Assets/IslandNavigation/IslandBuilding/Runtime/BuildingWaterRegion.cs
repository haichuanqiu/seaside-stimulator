using System.Text;
using UnityEngine;

namespace CoralBay.Building {
 // A rectangular water surface. It does not depend on Walk In or a specific pool implementation.
 public sealed class BuildingWaterRegion : MonoBehaviour {
  // Retains the original house-relative water key after its pool becomes editable.
  public string legacyHousePath;
  public string SurfaceId {
   get {
    var owner=GetComponentInParent<BuildingItem>();if(!owner || string.IsNullOrEmpty(owner.id))return null;
    if(!string.IsNullOrEmpty(legacyHousePath) && !string.IsNullOrEmpty(owner.ownerId))return "pool:"+owner.ownerId+legacyHousePath;
    var path=new StringBuilder();var t=transform;
    while(t && t!=owner.transform){path.Insert(0,"/"+t.GetSiblingIndex());t=t.parent;}
    return t ? "pool:"+owner.id+path : null;
   }
  }
  public bool IsAvailable { get {var r=GetComponent<Renderer>();return isActiveAndEnabled && gameObject.activeInHierarchy && (!r || r.enabled); } }
  public bool Contains(Vector3 world) { var p=transform.InverseTransformPoint(world);return Mathf.Abs(p.x)<=.5f && Mathf.Abs(p.z)<=.5f; }
  public bool Raycast(Ray ray,out float distance,out Vector3 point) {
   point=Vector3.zero;distance=0;if(!IsAvailable)return false;
   var plane=new Plane(transform.up,transform.position);if(!plane.Raycast(ray,out distance))return false;
   point=ray.GetPoint(distance);return Contains(point);
  }
  public BuildingItem Owner => GetComponentInParent<BuildingItem>();
 }
}
