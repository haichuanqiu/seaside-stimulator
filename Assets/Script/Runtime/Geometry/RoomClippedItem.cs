using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public class RoomClipRegion {public Transform house;public List<RoomBlock> rooms;}
// Captures immutable originals so moving a room or item always restores clipped parts.
public class RoomClippedItem:MonoBehaviour {
 class Part {public MeshFilter filter;public Mesh original,generated;public Collider collider;public MeshCollider cut;public bool enabled;}
 readonly List<Part> parts=new List<Part>();int signature;bool initialized;
 public void Refresh(Transform house,List<RoomBlock> rooms,bool interior,List<RoomClipRegion> regions=null){
  if(!initialized){foreach(var f in GetComponentsInChildren<MeshFilter>(true))parts.Add(new Part{filter=f,original=f.sharedMesh,collider=f.GetComponent<Collider>(),enabled=f.GetComponent<Collider>()&&f.GetComponent<Collider>().enabled});initialized=true;}
  int hash=house.localToWorldMatrix.GetHashCode()^transform.localToWorldMatrix.GetHashCode();foreach(var b in rooms)hash=hash*31^b.origin.GetHashCode()^b.size.GetHashCode()^b.rotation.GetHashCode();if(regions!=null)foreach(var r in regions){hash=hash*31^r.house.localToWorldMatrix.GetHashCode();foreach(var b in r.rooms)hash=hash*31^b.origin.GetHashCode()^b.size.GetHashCode()^b.rotation.GetHashCode();}if(hash==signature)return;signature=hash;
  foreach(var p in parts){if(!p.filter)continue;var mesh=RoomVolumeClip.Cut(p.original,house.worldToLocalMatrix*p.filter.transform.localToWorldMatrix,rooms,interior);if(!interior&&regions!=null)foreach(var region in regions){if(region.house==house)continue;var next=RoomVolumeClip.Cut(mesh,region.house.worldToLocalMatrix*p.filter.transform.localToWorldMatrix,region.rooms,false);Destroy(mesh);mesh=next;}p.filter.sharedMesh=mesh;if(p.generated)Destroy(p.generated);p.generated=mesh;if(p.collider)p.collider.enabled=false;if(!p.cut)p.cut=p.filter.gameObject.AddComponent<MeshCollider>();p.cut.sharedMesh=null;p.cut.enabled=mesh.vertexCount>0;if(mesh.vertexCount>0)p.cut.sharedMesh=mesh;var solid=p.filter.GetComponent<CuttableSolid>();if(solid)solid.SetClippedBase(mesh,p.cut);}
 }
 void OnDestroy(){foreach(var p in parts)if(p.generated)Destroy(p.generated);}
}
}
