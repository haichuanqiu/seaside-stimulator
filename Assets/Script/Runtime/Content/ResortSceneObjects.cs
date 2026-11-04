using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void Add(int id,Vector3 position,float rotation,float scale,List<WindowOpening> openings=null,List<RoomBlock> blocks=null,Item saved=null){
  var preset=ResortContentLibrary.Current.Get(id);if(saved==null&&preset.composition!=null&&preset.composition.items.Count>0){InstantiateCompositePreset(id,position,rotation,scale);return;}if(IsHousePreset(id))id=preset.template.kind;
  if(saved==null){saved=ResortContentLibrary.Current.DefaultItem(id);if(openings!=null)saved.windows=openings;if(blocks!=null)saved.blocks=blocks;}
  var data=saved??new Item{kind=id,windows=openings??new List<WindowOpening>(),blocks=blocks??new List<RoomBlock>()};
  if(id!=ResortContentLibrary.PlayerAssemblyId)data.assembly=null;else{if(data.assembly==null)throw new InvalidOperationException("自制预设缺少组合数据");var validated=AssemblyProtocol.Parse(AssemblyProtocol.Json(data.assembly));validated.id=data.assembly.id;data.assembly=validated;}
  data.kind=id;PrepareClosedHouse(data);if(id==2)EnsureSlideCurve(data);
  var root=CreatePlacedGeometry(id,data);
  root.transform.SetPositionAndRotation(position,Quaternion.Euler(0,rotation,0));
  data.scale=scale;root.transform.localScale=ItemScale(data);
  data.kind=id;data.position=position;data.rotation=rotation;data.scale=scale;
  if(string.IsNullOrEmpty(data.uid))data.uid=Guid.NewGuid().ToString("N");
  var placed=new Placed{go=root,data=data};objects.Add(placed);
  ApplyLampSettings(placed);
  if(id==YachtKind)BindYachtItem(placed);
  if(id==0){
   EnsureHouse(placed);
   // Extract the decorative roof before the room builder replaces structural surfaces.
   RegisterHouseFurniture(placed);
   RebuildHouseEnvelope(placed);
  }
  InitializeFloors(placed);
  if(id==0){
   // Owned parts are inserted before their owner, keeping Add's final item as the requested root.
   if(!restoringLayout){RegisterHouseEntrance(placed);AlignDefaultHouseDoor(placed);}
  }
  ApplyRoof(root);
  BindWaterProp(placed);BindPoolSpace(placed);BindNegativeTriggers(placed);
 }
 void ApplyLampSettings(Placed item){
  if(item.data.kind!=44)return;
  if(item.data.lightRange<=0)item.data.lightRange=3.5f;
  foreach(var light in item.go.GetComponentsInChildren<Light>(true))light.range=item.data.lightRange;
 }
 static GameObject CreatePlacedGeometry(int id,Item saved){
  if(saved!=null&&saved.seaPlatform)return CompositePresetVisual.CreateSeaPlatform();
  if(id==0&&saved!=null&&saved.generatedHouse)return new GameObject(saved.generatedHouseName??"AI 房屋");
  if(id==0&&saved!=null){var library=ResortContentLibrary.Current;int presetId=saved.sourcePresetId>=0?saved.sourcePresetId:library.PresetFor(saved);var visual=library.CreateVisual(library.Get(presetId).rootVisualId);if(saved.platformDetached)CompositePresetVisual.RemovePlatform(visual);return visual;}
  if(id==19&&saved!=null&&saved.generatedStair.x>0)return GeneratedHouseStairs.Create(saved.generatedStair);
  if(id==ResortContentLibrary.PlayerAssemblyId&&saved?.assembly!=null)return AssemblyVisual.Create(saved.assembly);
  if(id==2&&saved!=null&&saved.bezierKeys!=null&&saved.bezierKeys.Count>=2)return BezierWaterSlide.Create(saved.bezierKeys,saved.pathWidth);
  if(id==4&&saved!=null){
   if(saved.bezierKeys!=null&&saved.bezierKeys.Count>=2)return BezierBoardwalk.Create(saved.bezierKeys,saved.pathWidth);
   if(saved.boardwalkLength>0)return ResortFloorSpace.Boardwalk(saved.boardwalkLength);
  }
  if(saved!=null&&!string.IsNullOrEmpty(saved.preset)){var library=ResortContentLibrary.Current;return library.CreateVisual(library.PresetFor(saved));}
  if(id==18&&saved!=null&&saved.roofShape!=Vector3.zero)return LagoonPalace.CreateRoof(saved.roofShape,saved.roofCorners,saved.roofLayered);
  return ResortGeometry.Create(id);
 }
 void ApplyRoof(GameObject root){ApplyCutaway(root);}
}
}
