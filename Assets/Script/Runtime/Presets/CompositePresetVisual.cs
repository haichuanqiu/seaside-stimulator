using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Seaside {
public static class CompositePresetVisual {
 public static GameObject Create(int presetId){
  var library=ResortContentLibrary.Current;var definition=library.Get(presetId);var root=new GameObject(definition.name);var layout=YachtConfiguration.Copy(definition.group);
  ResortEditor.ReadGroupDocument(layout);
  if(layout?.items==null)return root;
  foreach(var item in layout.items){var go=CreateItem(definition,item);go.transform.SetParent(root.transform,false);ApplyTransform(go.transform,item);}
  return root;
 }

 static GameObject CreateItem(ResortPresetDefinition definition,ResortEditor.Item item){
  item.sourcePresetId=definition.id;var go=ResortEditor.CreatePlacedGeometry(item.kind,item);ResortEditor.PrepareItemControllers(go,item);
  if(ResortEditor.IsBuilding(item))PrepareHouse(go,item);return go;
 }

 public static GameObject CreateSeaPlatform(){
  var source=ResortContentLibrary.Current.seaPlatformPrefab;if(!source)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("91f7a50cd53c265e"));var root=UnityEngine.Object.Instantiate(source);root.name=global::Seaside.LocalizedText.Get("8861e05218be7e6b");return root;
 }

 static void PrepareHouse(GameObject go,ResortEditor.Item item){
  if(item.blocks?.Count>0||item.interiorWalls?.Count>0)ResortRoomDefaults.BuildEnvelope(go,item.Building);
  ApplyHouseStructure(go,item);
 }

 static void ApplyHouseStructure(GameObject house,ResortEditor.Item item){
  foreach(Transform child in house.transform)if(child.GetComponent<HouseExteriorPart>())child.localPosition+=item.baseFloorOffset;
  foreach(var surface in house.GetComponentsInChildren<BuildingSurface>(true))if(surface.axis==1&&surface.sign>0)surface.transform.localPosition+=item.roofLayerOffset;
  foreach(Transform child in house.transform){
   if(!child.GetComponent<HouseExteriorPart>())continue;
   var tag=child.GetComponent<FloorMembership>();int storey=tag&&tag.storey!=0?tag.storey:item.baseStorey;var state=item.structures?.Find(value=>value.storey==storey&&value.outdoor);if(state==null)continue;
   var origin=item.baseFloorOffset;var point=child.localPosition-origin;child.localPosition=origin+state.offset+new Vector3(point.x*state.scaleX,point.y,point.z*state.scaleZ);child.localScale=Vector3.Scale(child.localScale,new Vector3(state.scaleX,1,state.scaleZ));
  }
 }

 static void ApplyTransform(Transform transform,ResortEditor.Item item){var planar=item.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;transform.SetLocalPositionAndRotation(item.position,Quaternion.Euler(0,item.rotation,0));transform.localScale=new Vector3(planar.x,item.heightScale>0?item.heightScale:1,planar.y)*Mathf.Max(.0001f,item.scale);}
}
}
