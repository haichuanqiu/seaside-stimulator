using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Seaside {
public static class CompositePresetVisual {
 public static GameObject Create(int presetId){
  var library=ResortContentLibrary.Current;var definition=library.Get(presetId);var root=new GameObject(definition.name);var layout=YachtConfiguration.Copy(definition.composition);
  if(layout?.items==null)return root;
  EnsureSeparatePlatform(layout);
  foreach(var item in layout.items){var go=CreateItem(definition,item);go.transform.SetParent(root.transform,false);ApplyTransform(go.transform,item);}
  return root;
 }

 static GameObject CreateItem(ResortPresetDefinition definition,ResortEditor.Item item){
  if(item.seaPlatform)return CreateSeaPlatform();
  if(item.kind==19&&item.generatedStair.x>0)return GeneratedHouseStairs.Create(item.generatedStair);
  if(item.kind==2&&item.bezierKeys?.Count>=2)return BezierWaterSlide.Create(item.bezierKeys,item.pathWidth);
  if(item.kind==4&&item.bezierKeys?.Count>=2)return BezierBoardwalk.Create(item.bezierKeys,item.pathWidth);
  if(item.kind==4&&item.boardwalkLength>0)return ResortFloorSpace.Boardwalk(item.boardwalkLength);
  if(item.kind==18&&item.roofShape!=Vector3.zero)return LagoonPalace.CreateRoof(item.roofShape,item.roofCorners,item.roofLayered);
  if(item.kind==ResortContentLibrary.PlayerAssemblyId&&item.assembly!=null)return AssemblyVisual.Create(item.assembly);
  var library=ResortContentLibrary.Current;var go=library.CreateVisual(item.kind==0?definition.rootVisualId:item.kind);
  if(item.kind==0)PrepareHouse(go,item);return go;
 }

 public static void EnsureSeparatePlatform(ResortEditor.Layout layout){
  if(layout?.items==null||layout.items.Exists(value=>value.seaPlatform))return;
  var house=layout.items.Find(value=>value.kind==0&&string.IsNullOrEmpty(value.owner));if(house==null)return;
  house.platformDetached=true;var state=house.structures?.Find(value=>value.storey==house.baseStorey&&value.outdoor);
  var local=house.baseFloorOffset+(state?.offset??Vector3.zero);var platform=new ResortEditor.Item{
   uid=Guid.NewGuid().ToString("N"),owner=house.uid,kind=14,seaPlatform=true,area=2,storey=house.baseStorey,
   position=house.position+Quaternion.Euler(0,house.rotation,0)*(local*house.scale),rotation=house.rotation,scale=house.scale,
   planarScale=state==null?Vector2.one:new Vector2(state.scaleX,state.scaleZ)
  };
  layout.items.Insert(Mathf.Max(0,layout.items.IndexOf(house)),platform);
 }

 public static GameObject CreateSeaPlatform(){
  var root=ResortContentLibrary.Current.CreateVisual(0);root.name="海上平台";
  foreach(Transform child in root.transform.Cast<Transform>().ToArray())if(!IsPlatformPart(child))UnityEngine.Object.Destroy(child.gameObject);
  return root;
 }

 public static void RemovePlatform(GameObject root){foreach(Transform child in root.transform.Cast<Transform>().Where(IsPlatformPart).ToArray())UnityEngine.Object.Destroy(child.gameObject);}
 static bool IsPlatformPart(Transform child)=>child.name=="Deck"||child.name=="Deck seam"||child.name=="Stilt";

 static void PrepareHouse(GameObject go,ResortEditor.Item item){
  if(item.platformDetached)RemovePlatform(go);
  if(item.contentsDetached){var names=new HashSet<string>(new[]{5,6,7,8,10,11,25}.Select(value=>ResortContentLibrary.Current.Get(value).name));foreach(var child in go.GetComponentsInChildren<Transform>(true).Where(value=>value!=go.transform&&names.Contains(value.name)).ToArray())if(child)UnityEngine.Object.Destroy(child.gameObject);}
  if(item.roofsDetached){foreach(Transform child in go.transform.Cast<Transform>().Where(value=>value.name=="Roof").ToArray())UnityEngine.Object.Destroy(child.gameObject);foreach(var roof in go.GetComponentsInChildren<RoofGeometrySpec>(true))if(roof)UnityEngine.Object.Destroy(roof.gameObject);}
  if(item.blocks?.Count>0){var building=go.GetComponentInChildren<ResortBuilding>(true);if(!building)building=go.AddComponent<ResortBuilding>();building.Initialize(item.blocks,item.windows,item.interiorWalls);}
  ApplyHouseStructure(go,item);
 }

 static void ApplyHouseStructure(GameObject house,ResortEditor.Item item){
  foreach(Transform child in house.transform)if(child.name=="Deck"||child.name=="Deck seam"||child.name=="Stilt")child.localPosition+=item.baseFloorOffset;
  foreach(var surface in house.GetComponentsInChildren<BuildingSurface>(true))if(surface.name=="Module roof")surface.transform.localPosition+=item.roofLayerOffset;
  foreach(Transform child in house.transform){
   if(child.name!="Deck"&&child.name!="Deck seam"&&child.name!="Stilt")continue;
   var tag=child.GetComponent<FloorMembership>();int storey=tag&&tag.storey!=0?tag.storey:item.baseStorey;var state=item.structures?.Find(value=>value.storey==storey&&value.outdoor);if(state==null)continue;
   var origin=item.baseFloorOffset;var point=child.localPosition-origin;child.localPosition=origin+state.offset+new Vector3(point.x*state.scaleX,point.y,point.z*state.scaleZ);child.localScale=Vector3.Scale(child.localScale,new Vector3(state.scaleX,1,state.scaleZ));
  }
 }

 static void ApplyTransform(Transform transform,ResortEditor.Item item){var planar=item.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;transform.SetLocalPositionAndRotation(item.position,Quaternion.Euler(0,item.rotation,0));transform.localScale=new Vector3(planar.x,1,planar.y)*Mathf.Max(.0001f,item.scale);}
}
}
