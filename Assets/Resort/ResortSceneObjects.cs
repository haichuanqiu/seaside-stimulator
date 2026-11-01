using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void Add(int id,Vector3 position,float rotation,float scale,List<WindowOpening> openings=null,List<RoomBlock> blocks=null,Item saved=null){
  if(id==32||id==33){AddWaterVillaPreset(id,position,rotation,scale);return;}
  if(id==17){saved=saved??LagoonPalace.Definition();id=0;}
  if(id==4&&saved==null)saved=new Item{kind=4,bezierKeys=BezierBoardwalk.Default()};
  var data=saved??new Item{kind=id,windows=openings??new List<WindowOpening>(),blocks=blocks??new List<RoomBlock>()};
  data.kind=id;PrepareClosedHouse(data);if(id==2)EnsureSlideCurve(data);
  var root=CreatePlacedGeometry(id,data);
  root.transform.SetPositionAndRotation(position,Quaternion.Euler(0,rotation,0));
  data.scale=scale;root.transform.localScale=ItemScale(data);
  data.kind=id;data.position=position;data.rotation=rotation;data.scale=scale;
  if(string.IsNullOrEmpty(data.uid))data.uid=Guid.NewGuid().ToString("N");
  var placed=new Placed{go=root,data=data};objects.Add(placed);
  if(id==0){
   EnsureHouse(placed);
   // Extract the decorative roof before the room builder replaces structural surfaces.
   RegisterHouseFurniture(placed);RegisterHouseRoofs(placed);
   RebuildHouseEnvelope(placed);
  }
  InitializeFloors(placed);
  if(id==0){
   // Owned parts are inserted before their owner, keeping Add's final item as the requested root.
   if(!restoringLayout){RegisterHouseEntrance(placed);AlignDefaultHouseDoor(placed);}
  }
  ApplyRoof(root);
 }
 static GameObject CreatePlacedGeometry(int id,Item saved){
  if(id==2&&saved!=null&&saved.bezierKeys!=null&&saved.bezierKeys.Count>=2)return BezierWaterSlide.Create(saved.bezierKeys,saved.pathWidth);
  if(id==4&&saved!=null){
   if(saved.bezierKeys!=null&&saved.bezierKeys.Count>=2)return BezierBoardwalk.Create(saved.bezierKeys,saved.pathWidth);
   if(saved.boardwalkLength>0)return ResortFloorSpace.Boardwalk(saved.boardwalkLength);
  }
  if(saved!=null&&saved.preset==LagoonPalace.Key)return LagoonPalace.Create();
  if(id==18&&saved!=null&&saved.roofShape!=Vector3.zero)return LagoonPalace.CreateRoof(saved.roofShape,saved.roofCorners,saved.roofLayered);
  return ResortGeometry.Create(id);
 }
 void ApplyRoof(GameObject root){ApplyCutaway(root);}
}
}
