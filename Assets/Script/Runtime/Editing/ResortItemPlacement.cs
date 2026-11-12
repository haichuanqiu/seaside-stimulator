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
  foreach(var p in objects)if(p.data.generator!="seaPlatform"&&(p.data.kind==14||IsExteriorClipped(p.data.kind))){
   var house=FindItem(p.data.owner);
   if(house==null||!IsBuilding(house.data))continue;
   var rooms=new List<RoomBlock>();foreach(var b in house.data.blocks)rooms.Add(new RoomBlock{rotation=b.rotation,origin=b.origin-Vector3.up*(p.data.kind==14?.15f:0),size=b.size+Vector3.up*(p.data.kind==14?.15f:0)});
   var cutter=p.go.GetComponent<RoomClippedItem>();if(!cutter)cutter=p.go.AddComponent<RoomClippedItem>();cutter.Refresh(house.go.transform,rooms,p.data.kind==14);
  }
 }
 bool SnapSelectedDown(){
  if(selected==null||IsBuilding(selected.data)||selectedBlock!=null)return false;
  var p=selected;float bottom=p.go.transform.position.y;bool foundBounds=false;var bounds=new Bounds();
  foreach(var f in p.go.GetComponentsInChildren<MeshFilter>()){if(!f.sharedMesh||f.sharedMesh.vertexCount==0)continue;foreach(var v in f.sharedMesh.vertices){var point=f.transform.TransformPoint(v);if(!foundBounds){bounds=new Bounds(point,Vector3.zero);foundBounds=true;}else bounds.Encapsulate(point);}}
  if(foundBounds)bottom=bounds.min.y;
  // The anchor is the item's center in X/Z, and its actual lowest mesh point in Y.
  var origin=new Vector3(p.go.transform.position.x,bottom+.002f,p.go.transform.position.z);var hits=Physics.RaycastAll(origin,Vector3.down,1000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){if(hit.transform.IsChildOf(p.go.transform)||hit.normal.y<.5f||hit.transform.GetComponentInParent<PlacementPreview>())continue;var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;
   Remember();p.data.position+=Vector3.up*(hit.point.y-bottom);p.go.transform.position=p.data.position;var house=FloorOwner(p);if(house!=null){p.data.owner=house.data.uid;p.data.storey=IsRoof(p.data.kind)?RoofStoreyId:ClosestStorey(house,house.go.transform.InverseTransformPoint(hit.point).y);}InitializeFloors(p);NavigateToPlacedItem(p);message=global::Seaside.LocalizedText.Get("758609a4380b5671");return true;
  }
  message=global::Seaside.LocalizedText.Get("b20b45d07bed8f98");return false;
 }
}
}
