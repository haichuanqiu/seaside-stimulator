using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 const int BoardwalkGroupKind=28;
 public static bool IsBuilding(int kind)=>kind>=0&&ItemSystem.Preset(kind).presetKind==ResortPresetKind.Building;
 public static bool IsBuilding(Item item)=>item!=null&&item.buildingGroup;
 static bool IsContainer(int kind)=>IsBuilding(kind)||kind==BoardwalkGroupKind||kind==MarinaKind;
 static bool IsContainer(Item item)=>item!=null&&(item.buildingGroup||item.kind==BoardwalkGroupKind||item.kind==MarinaKind);
 string ContainerName=>CurrentHouse()!=null&&CurrentHouse().data.kind==MarinaKind?global::Seaside.LocalizedText.Get("938aa7a45f1359ce"):CurrentHouse()!=null&&CurrentHouse().data.kind==BoardwalkGroupKind?global::Seaside.LocalizedText.Get("c27ff21507683ab6"):global::Seaside.LocalizedText.Get("f0129ab31fcffec4");
 Placed BoardwalkGroup(float height){
  foreach(var p in objects)if(p.data.kind==BoardwalkGroupKind)return p;
  var data=new Item{uid="sea-boardwalks",kind=BoardwalkGroupKind,position=new Vector3(0,height,0),scale=1,baseStorey=1};data.storeys.Add(new Storey{id=1,height=.27f});var root=new GameObject(global::Seaside.LocalizedText.Get("c27ff21507683ab6"));root.transform.position=data.position;var group=new Placed{data=data,go=root};objects.Insert(0,group);return group;
 }
 void InitializeBoardwalk(Placed p){
  var group=BoardwalkGroup(p.data.position.y);p.data.owner=group.data.uid;p.data.storey=1;
  if(p.go.GetComponent<BezierBoardwalk>())foreach(var renderer in p.go.GetComponentsInChildren<MeshRenderer>()){if(renderer.name!="Bezier deck")continue;var membership=renderer.GetComponent<FloorMembership>()??renderer.gameObject.AddComponent<FloorMembership>();membership.owner=group.data.uid;membership.item=p.data.uid;membership.storey=1;membership.key="item";membership.localHeight=group.go.transform.InverseTransformPoint(renderer.bounds.center).y;}
  foreach(var solid in p.go.GetComponentsInChildren<CuttableSolid>(true))if(solid.axis==CutAxis.Y){var tag=solid.GetComponent<FloorMembership>();if(!tag)tag=solid.gameObject.AddComponent<FloorMembership>();tag.owner=group.data.uid;tag.item=p.data.uid;tag.storey=1;tag.key="item";tag.wall=false;tag.roof=false;tag.itemMember=false;tag.localHeight=group.go.transform.InverseTransformPoint(solid.transform.position).y;}
 }
 Bounds ContainerBounds(Placed group){var bounds=new Bounds(group.go.transform.position,Vector3.zero);bool any=false;foreach(var p in objects)if(p.data.owner==group.data.uid)foreach(var r in p.go.GetComponentsInChildren<Renderer>()){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}return bounds;}
}
}
