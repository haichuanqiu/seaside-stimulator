using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void InitializeItemStorey(Placed p){
  var house=FloorOwner(p);if(house==null)return;EnsureHouse(house);p.data.owner=house.data.uid;
  float local=house.go.transform.InverseTransformPoint(p.go.transform.position).y;
  if(p.data.storey==0)p.data.storey=IsRoof(p.data.kind)?RoofStoreyId:ClosestStorey(house,local);
  if(p.data.area==0)p.data.area=OutdoorItem(p,house)?2:1;
  var tag=p.go.GetComponent<FloorMembership>();if(!tag)tag=p.go.AddComponent<FloorMembership>();
  tag.owner=house.data.uid;tag.item=p.data.uid;tag.storey=p.data.storey;tag.itemMember=true;tag.key="item";tag.localHeight=local;
 }
 void RefreshRoomClipping(){
  var regions=new List<RoomClipRegion>();foreach(var h in objects)if(h.data.kind==0)regions.Add(new RoomClipRegion{house=h.go.transform,rooms=h.data.blocks.Count>0?h.data.blocks:new List<RoomBlock>{DefaultRoomBlock(h.data)}});
  foreach(var p in objects)if(p.data.kind==14||IsExteriorClipped(p.data.kind)){var house=FindItem(p.data.owner);if(house==null||house.data.kind!=0){house=null;float nearest=float.MaxValue;foreach(var candidate in objects)if(candidate.data.kind==0){var delta=candidate.go.transform.position-p.go.transform.position;delta.y=0;if(delta.sqrMagnitude<nearest){nearest=delta.sqrMagnitude;house=candidate;}}}if(house==null)continue;
   var raw=house.data.blocks.Count>0?house.data.blocks:new List<RoomBlock>{DefaultRoomBlock(house.data)};var rooms=new List<RoomBlock>();foreach(var b in raw)rooms.Add(new RoomBlock{rotation=b.rotation,origin=b.origin-Vector3.up*(p.data.kind==14?.15f:0),size=b.size+Vector3.up*(p.data.kind==14?.15f:0)});
   var cutter=p.go.GetComponent<RoomClippedItem>();if(!cutter)cutter=p.go.AddComponent<RoomClippedItem>();cutter.Refresh(house.go.transform,rooms,p.data.kind==14,p.data.kind==14?null:regions);
  }
 }
 bool SnapSelectedDown(){
  if(selected==null||selected.data.kind==0||selectedBlock!=null)return false;
  var p=selected;float bottom=p.go.transform.position.y;bool foundBounds=false;var bounds=new Bounds();
  foreach(var f in p.go.GetComponentsInChildren<MeshFilter>()){if(!f.sharedMesh||f.sharedMesh.vertexCount==0)continue;foreach(var v in f.sharedMesh.vertices){var point=f.transform.TransformPoint(v);if(!foundBounds){bounds=new Bounds(point,Vector3.zero);foundBounds=true;}else bounds.Encapsulate(point);}}
  if(foundBounds)bottom=bounds.min.y;
  // The anchor is the item's center in X/Z, and its actual lowest mesh point in Y.
  var origin=new Vector3(p.go.transform.position.x,bottom+.002f,p.go.transform.position.z);var hits=Physics.RaycastAll(origin,Vector3.down,1000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){if(hit.transform.IsChildOf(p.go.transform)||hit.normal.y<.5f||hit.transform.GetComponentInParent<PlacementPreview>())continue;var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;
   Remember();p.data.position+=Vector3.up*(hit.point.y-bottom);p.go.transform.position=p.data.position;var house=FloorOwner(p);if(house!=null){p.data.owner=house.data.uid;p.data.storey=IsRoof(p.data.kind)?RoofStoreyId:ClosestStorey(house,house.go.transform.InverseTransformPoint(hit.point).y);}InitializeFloors(p);NavigateToPlacedItem(p);message="已吸附到下方最近平面，并更新所属楼层";return true;
  }
  message="物品正下方没有可吸附的平面";return false;
 }
}
}
