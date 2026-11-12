using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 GameObject CreatePlacementPreview(int id){
  var definition=ResortContentLibrary.Current.Get(id);
  if(definition.presetKind!=ResortPresetKind.Item)return CompositePresetVisual.Create(id);
  var data=ResortContentLibrary.Current.DefaultItem(id)??new Item{kind=id};
  data.kind=id;data.sourcePresetId=id;if(id==2)EnsureSlideCurve(data);
  var root=CreatePlacedGeometry(id,data);PrepareItemControllers(root,data);return root;
 }
 void Add(int id,Vector3 position,float rotation,float scale,List<WindowOpening> openings=null,List<RoomBlock> blocks=null,Item saved=null){
  if(id==ResortContentLibrary.PlayerAssemblyId&&saved?.assembly!=null){InstantiateCompositePreset(id,position,rotation,scale,AssemblyProtocol.ToSceneLayout(saved.assembly));return;}
  var preset=ResortContentLibrary.Current.Get(id);if(saved==null&&preset.presetKind!=ResortPresetKind.Item){if(!HasGroupContent(preset.group))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("2dc67e26e95aa82d")+preset.name);InstantiateCompositePreset(id,position,rotation,scale);return;}if(IsHousePreset(id))id=preset.item.kind;
  if(saved==null){saved=ResortContentLibrary.Current.DefaultItem(id);if(openings!=null)saved.windows=openings;if(blocks!=null)saved.blocks=blocks;}
  var data=saved??new Item{kind=id,windows=openings??new List<WindowOpening>(),blocks=blocks??new List<RoomBlock>()};
  if(id==ResortContentLibrary.PlayerAssemblyId&&data.generator!="primitive")throw new InvalidOperationException(global::Seaside.LocalizedText.Get("4242a7b5ef2f9713"));
  data.kind=id;ItemCurveController.RestoreBeforeCreate(data);if(id==2)EnsureSlideCurve(data);
  var root=CreatePlacedGeometry(id,data);PrepareItemControllers(root,data);
  root.transform.SetPositionAndRotation(position,Quaternion.Euler(0,rotation,0));
  data.scale=scale;root.transform.localScale=ItemScale(data);
  data.kind=id;data.position=position;data.rotation=rotation;data.scale=scale;
  if(string.IsNullOrEmpty(data.uid))data.uid=Guid.NewGuid().ToString("N");
  var placed=new Placed{go=root,data=data};objects.Add(placed);
  if(id==YachtKind)BindYachtItem(placed,true);
  if(IsBuilding(data)){
   EnsureHouse(placed);
   houseMatrices[placed.data.uid]=placed.go.transform.localToWorldMatrix;houseRotations[placed.data.uid]=placed.go.transform.rotation;
   RebuildHouseEnvelope(placed);
  }
  InitializeFloors(placed);
  ApplyRoof(root);
  BindWaterProp(placed);BindPoolSpace(placed);BindNegativeTriggers(placed);
 }
 internal static void PrepareItemControllers(GameObject root,Item data){
  if(data.kind==2||data.kind==4||data.generator==BezierStairs.Generator){var curve=root.GetComponent<ItemCurveController>()??root.AddComponent<ItemCurveController>();curve.Bind(data);}
  if(data.kind==35){var vessel=root.GetComponent<ItemYachtController>()??root.AddComponent<ItemYachtController>();if(!ItemControllers.HasData(data.controllerData,vessel.ControllerId))vessel.route=YachtConfiguration.Copy(YachtConfiguration.Current.routePreset);}
  ItemLightController light=null;if(data.kind==44)light=root.GetComponentInChildren<ItemLightController>(true)??root.AddComponent<ItemLightController>();
  ItemControllers.Restore(root,data.controllerData);
  if(light!=null&&!ItemControllers.HasData(data.controllerData,light.ControllerId)){float range=data.properties?.GetFloat("light.range",3.5f)??3.5f;light.SetRange(range>0?range:3.5f);}
 }
 internal static GameObject CreatePlacedGeometry(int id,Item saved){
  if(saved!=null&&(id==2||id==4))ItemCurveController.RestoreBeforeCreate(saved);
  if(ParametricItemFactory.TryCreate(saved,out var generated))return generated;
  if(IsBuilding(saved)&&saved.generatedHouse)return new GameObject(saved.generatedHouseName??global::Seaside.LocalizedText.Get("f0129ab31fcffec4"));
  if(IsBuilding(saved)){var library=ResortContentLibrary.Current;int visualId=string.IsNullOrEmpty(saved.preset)?saved.kind:library.Get(library.PresetFor(saved)).rootVisualId;return library.CreateVisual(visualId);}
  if(saved!=null&&!string.IsNullOrEmpty(saved.preset)){var library=ResortContentLibrary.Current;return library.CreateVisual(library.PresetFor(saved));}
  return ResortGeometry.Create(id);
 }
 void ApplyRoof(GameObject root){ApplyCutaway(root);}
}
}
