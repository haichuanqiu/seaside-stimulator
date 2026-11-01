using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool restoringLayout;
 const string PoolVillaPreset="water-villa-pool",SlideVillaPreset="water-villa-slide";
 // The ladder starts on the rear deck; the flume descends away from the house.
 static Vector3 DefaultEntrancePosition(Item house)=>(house.preset==LagoonPalace.Key?new Vector3(0,.235f,9.2f):WaterVillaLayout.EntryPosition)+house.baseFloorOffset;
 void RegisterHouseEntrance(Placed house){
  foreach(var item in objects)if(item.data.kind==31&&item.data.owner==house.data.uid){house.data.entranceInitialized=true;return;}
  if(house.data.entranceInitialized)return;
  var definition=new Item{kind=31,owner=house.data.uid,storey=house.data.baseStorey};
  Add(31,house.go.transform.TransformPoint(DefaultEntrancePosition(house.data)),house.data.rotation+DefaultEntranceRotation(house.data),house.data.scale,null,null,definition);
  var child=FindItem(definition.uid);objects.Remove(child);objects.Insert(objects.IndexOf(house),child);house.data.entranceInitialized=true;
 }
 void EnsureAllHouseEntrances(){foreach(var house in new List<Placed>(objects))if(house.go&&house.data.kind==0){RegisterHouseEntrance(house);UpgradeDefaultEntrance(house);UpgradeVillaSlide(house);}ConfigureDefaultConnections();UpgradeDemoSpacing();foreach(var house in new List<Placed>(objects))if(house.go&&house.data.kind==0)AlignDefaultHouseDoor(house);}
 void AddWaterVillaPreset(int kind,Vector3 position,float angle,float scale){
  var definition=new Item{kind=0,preset=kind==33?SlideVillaPreset:PoolVillaPreset};Add(0,position,angle,scale,null,null,definition);var house=FindItem(definition.uid);house.go.name=ResortGeometry.Names[kind];
  AddOwnedPresetPart(house,1,WaterVillaLayout.PoolPosition,0,.8f);
  AddOwnedPresetPart(house,3,WaterVillaLayout.NetPosition,0,1);
  if(kind==33)AddOwnedPresetPart(house,2,WaterVillaLayout.SlidePosition,WaterVillaLayout.SlideAngle,1);
 }
 void UpgradeVillaSlide(Placed house){
  if(house.data.preset!=SlideVillaPreset)return;
  foreach(var slide in objects)if(slide.data.kind==2&&slide.data.owner==house.data.uid){
   var local=house.go.transform.InverseTransformPoint(slide.data.position);
   var oldPosition=new Vector3(5,0,0)+house.data.baseFloorOffset;
   if((local-oldPosition).sqrMagnitude>.0001f||Mathf.Abs(Mathf.DeltaAngle(slide.data.rotation-house.data.rotation,-90))>.01f||Mathf.Abs(slide.data.scale-house.data.scale)>.001f)continue;
   slide.data.position=house.go.transform.TransformPoint(WaterVillaLayout.SlidePosition+house.data.baseFloorOffset);
   slide.data.rotation=house.data.rotation+WaterVillaLayout.SlideAngle;
   slide.go.transform.SetPositionAndRotation(slide.data.position,Quaternion.Euler(0,slide.data.rotation,0));InitializeFloors(slide);
  }
 }
 void AddOwnedPresetPart(Placed house,int kind,Vector3 local,float angle,float size){
  var data=new Item{kind=kind,owner=house.data.uid,storey=house.data.baseStorey};Add(kind,house.go.transform.TransformPoint(local),house.data.rotation+angle,house.data.scale*size,null,null,data);var child=FindItem(data.uid);objects.Remove(child);objects.Insert(objects.IndexOf(house),child);
 }
 bool CanPlaceHouseAtEndpoint=>!walkMode&&!preview&&selected!=null&&selected.data.kind==4&&selected.data.bezierKeys!=null&&selected.data.bezierKeys.Count>=2&&bezierHandle==0&&(bezierKey==0||bezierKey==selected.data.bezierKeys.Count-1);
 static bool IsHousePreset(int id)=>ResortItemCatalog.Has(id,ItemFeatures.HousePreset);
 void PlaceHouseAtEndpoint(int kind){
  if(!CanPlaceHouseAtEndpoint||!IsHousePreset(kind))return;
  var path=selected;var key=path.data.bezierKeys[bezierKey];bool first=bezierKey==0;
  Vector3 direction=path.go.transform.TransformDirection(first?-key.outTangent:-key.inTangent);direction.y=0;
  if(direction.sqrMagnitude<.00001f){int neighbor=first?1:path.data.bezierKeys.Count-2;direction=path.go.transform.TransformVector(key.position-path.data.bezierKeys[neighbor].position);direction.y=0;}
  if(direction.sqrMagnitude<.00001f)direction=Vector3.forward;
  var endpoint=path.go.transform.TransformPoint(key.position+Vector3.up*.27f);float rotation=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
  Remember();Add(kind,endpoint,rotation,1);var house=objects[objects.Count-1];Placed entrance=null;
  foreach(var p in objects)if(p.data.kind==31&&p.data.owner==house.data.uid){entrance=p;break;}
  if(entrance!=null){
   // The accessory's forward axis points inward from its outer anchor into the house.
   // Align that axis with the curve's outward endpoint tangent, including side/rear entrances.
   Vector3 entryDirection=entrance.go.transform.forward;entryDirection.y=0;
   float turn=Vector3.SignedAngle(entryDirection,direction,Vector3.up);
   house.data.rotation=Mathf.Repeat(house.data.rotation+turn,360);
   house.go.transform.rotation=Quaternion.Euler(0,house.data.rotation,0);SyncOwnedTransforms();
   house.data.position+=endpoint-EntranceAnchor(entrance);
   house.go.transform.position=house.data.position;SyncOwnedTransforms();
  }
  SelectHouseNode(house);browseCatalog=true;category=(int)CatalogSection.Presets;message="已按端点切线方向新建房屋，入口方向和锚点均已对齐";
 }
}
}
