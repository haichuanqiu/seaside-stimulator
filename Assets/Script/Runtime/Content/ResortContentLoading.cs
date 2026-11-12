using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string pendingCompositeRoot;
 Layout pendingHouseCopy;
 Vector3 pendingHouseCopyOrigin;
 float pendingHouseCopyRotation,pendingHouseCopyScale;
 Layout CaptureHouseCopy(Placed house){
  foreach(var placed in objects){ItemSystem.Capture(placed.go,placed.data);}
  var document=CreateGroupDocument();var group=FindDocumentGroup(document.root,house.data.uid);
  if(group==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("adae7848da0cc27b"));
  var copy=JsonUtility.FromJson<Group>(JsonUtility.ToJson(group));
  var result=new Layout();var region=new Group{id="copy-region",name=global::Seaside.LocalizedText.Get("7038476e70093918"),role="region"};region.groups.Add(copy);result.root.groups.Add(region);return result;
 }
 void LoadInitialContent(){
  var content=ResortContentLibrary.Current;var settings=content.Scene.settings;
  var environment=Instantiate(content.environment);environment.name=content.environment.name;
  cam.fieldOfView=settings.fieldOfView;cam.nearClipPlane=settings.nearClip;cam.farClipPlane=settings.farClip;cam.backgroundColor=settings.background;cam.clearFlags=CameraClearFlags.Skybox;
  RenderSettings.ambientLight=settings.ambientLight;
  if(TryLoadPresetStudio()){height=outsideHeight=settings.placementHeight;UpdateDistanceFog();return;}
  InitYacht();Restore(JsonUtility.ToJson(content.Scene.layout));height=outsideHeight=settings.placementHeight;ResetIslandView();UpdateDistanceFog();
 }
 void ResetIslandView(){var settings=ResortContentLibrary.Current.Scene.settings;target=settings.target;yaw=settings.yaw;pitch=settings.pitch;distance=settings.distance;}
 void InstantiateCompositePreset(int id,Vector3 position,float angle,float scale,Layout sourceLayout=null,bool copying=false){
  var layout=YachtConfiguration.Copy(sourceLayout??ItemSystem.Preset(id).group);
  ReadGroupDocument(layout);
  if(layout==null||layout.items==null||layout.items.Count==0)throw new InvalidOperationException("Empty composite preset "+id);
  var ids=new Dictionary<string,string>();
  Action<string> register=value=>{if(!string.IsNullOrEmpty(value)&&!ids.ContainsKey(value))ids.Add(value,Guid.NewGuid().ToString("N"));};
  foreach(var item in layout.items){register(item.uid);foreach(var block in item.blocks)register(block.uid);foreach(var key in item.bezierKeys)register(key.uid);}
  Func<string,string> map=value=>!string.IsNullOrEmpty(value)&&ids.TryGetValue(value,out var replacement)?replacement:value;
  string rootId=null;var rotation=Quaternion.Euler(0,angle,0);
  for(int itemIndex=0;itemIndex<layout.items.Count;itemIndex++){var item=layout.items[itemIndex];if(!copying){item.sourcePresetId=id;item.sourceItemIndex=itemIndex;}if(rootId==null&&IsContainer(item)&&string.IsNullOrEmpty(item.owner))rootId=map(item.uid);item.uid=map(item.uid);item.owner=map(item.owner);item.branchParent=map(item.branchParent);item.branchEndEntrance=map(item.branchEndEntrance);foreach(var block in item.blocks)block.uid=map(block.uid);foreach(var key in item.bezierKeys){key.uid=map(key.uid);if(key.binding!=null){key.binding.target=map(key.binding.target);key.binding.keyId=map(key.binding.keyId);}}item.position=position+rotation*(item.position*scale);item.rotation+=angle;item.scale*=scale;}
  foreach(var item in layout.items)if(item.kind==2||item.kind==4)ItemControllers.RemoveData(item.controllerData,typeof(ItemCurveController).FullName);
  bool previous=restoringLayout;restoringLayout=true;
  try{foreach(var item in layout.items)if(IsContainer(item))AddSavedItem(item);foreach(var item in layout.items)if(!IsContainer(item))AddSavedItem(item);}finally{restoringLayout=previous;}
  var root=FindItem(rootId);if(root!=null){root.go.name=ItemSystem.Names[id];objects.Remove(root);objects.Add(root);}
  ReconcileSceneHierarchy();
  var destination=GraphNode(hierarchyPlacementParent);var activeHouse=CurrentHouse();if(activeHouse!=null&&IsBuilding(activeHouse.data)){var layers=Layers(activeHouse.data);int layer=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)].id;destination=HouseScopeNode(activeHouse,houseExteriorView,layer);}if(destination==null||destination.type==SceneNodeKind.Island||destination.type==SceneNodeKind.Item)destination=sceneHierarchy.nodes.Find(n=>n.type==SceneNodeKind.Region);
  var sourceRegion=layout.hierarchy.nodes.Find(n=>n.type==SceneNodeKind.Region);var top=sourceRegion==null?new List<SceneNode>():layout.hierarchy.Children(sourceRegion.id);
  SceneNode wrapper=null;if(top.Count!=1||top[0].type!=SceneNodeKind.Layer){wrapper=NewNode(SceneNodeKind.Layer,destination.id,ItemSystem.Names[id]);wrapper.position=position;wrapper.angles=Vector3.up*angle;wrapper.localScale=Vector3.one*scale;}
  var nodes=new Dictionary<string,string>{{"island",destination.id}};
  string firstRoot=wrapper?.id;
  foreach(var source in layout.hierarchy.nodes){
   if(source.type==SceneNodeKind.Island)continue;
   if(source.type==SceneNodeKind.Region){nodes[source.id]=wrapper?.id??destination.id;continue;}
   if(!nodes.TryGetValue(source.parent,out var parent))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("9497359eac571652")+source.name);
   SceneNode node=null;var item=FindItem(map(source.placedUid));
   if(item!=null){node=PlacedNode(item.data.uid);if(node==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("be46f2a81af342e0")+source.name);node.name=IsBuilding(item.data)?source.name:item.data.generator=="seaPlatform"?global::Seaside.LocalizedText.Get("8861e05218be7e6b"):item.data.generator=="primitive"?item.data.primitiveName:ItemSystem.Names[item.data.kind];node.type=source.type;node.interaction=source.interaction;}
   else if(!string.IsNullOrEmpty(source.houseScope)){var owner=FindItem(map(source.houseOwner));if(owner==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("b5e50bfc607e8c58")+source.name);node=HouseScopeNode(owner,source.houseScope=="exterior",source.houseStorey);}
   else if(source.type==SceneNodeKind.Layer){node=NewNode(SceneNodeKind.Layer,parent,source.name);node.position=position+rotation*(source.position*scale);node.angles=source.angles+Vector3.up*angle;node.localScale=source.localScale*scale;}
   if(node==null)continue;node.parent=parent;node.houseExterior=source.houseExterior;nodes[source.id]=node.id;if(firstRoot==null&&parent==destination.id)firstRoot=node.id;
  }
  sceneHierarchy.Invalidate();BindHierarchyOwners();pendingCompositeRoot=firstRoot;
 }
}
}
