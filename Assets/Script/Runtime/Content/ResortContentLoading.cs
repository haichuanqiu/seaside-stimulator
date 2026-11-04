using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void LoadInitialContent(){
  var content=ResortContentLibrary.Current;var settings=content.Scene.settings;
  var environment=Instantiate(content.environment);environment.name=content.environment.name;
  cam.fieldOfView=settings.fieldOfView;cam.nearClipPlane=settings.nearClip;cam.farClipPlane=settings.farClip;cam.backgroundColor=settings.background;cam.clearFlags=CameraClearFlags.Skybox;
  RenderSettings.ambientLight=settings.ambientLight;
  if(TryLoadPresetStudio()){height=outsideHeight=settings.placementHeight;UpdateDistanceFog();return;}
  InitYacht();Restore(JsonUtility.ToJson(content.Scene.layout));height=outsideHeight=settings.placementHeight;ResetIslandView();UpdateDistanceFog();
 }
 void ResetIslandView(){var settings=ResortContentLibrary.Current.Scene.settings;target=settings.target;yaw=settings.yaw;pitch=settings.pitch;distance=settings.distance;}
 void InstantiateCompositePreset(int id,Vector3 position,float angle,float scale){
  var layout=YachtConfiguration.Copy(ResortContentLibrary.Current.Get(id).composition);
  if(layout==null||layout.items==null||layout.items.Count==0)throw new InvalidOperationException("Empty composite preset "+id);
  CompositePresetVisual.EnsureSeparatePlatform(layout);
  var ids=new Dictionary<string,string>();
  Action<string> register=value=>{if(!string.IsNullOrEmpty(value)&&!ids.ContainsKey(value))ids.Add(value,Guid.NewGuid().ToString("N"));};
  foreach(var item in layout.items){register(item.uid);foreach(var block in item.blocks)register(block.uid);foreach(var key in item.bezierKeys)register(key.uid);}
  Func<string,string> map=value=>!string.IsNullOrEmpty(value)&&ids.TryGetValue(value,out var replacement)?replacement:value;
  string rootId=null;var rotation=Quaternion.Euler(0,angle,0);
  for(int itemIndex=0;itemIndex<layout.items.Count;itemIndex++){var item=layout.items[itemIndex];item.sourcePresetId=id;item.sourceItemIndex=itemIndex;if(item.kind==0&&string.IsNullOrEmpty(item.owner))rootId=map(item.uid);item.uid=map(item.uid);item.owner=map(item.owner);item.branchParent=map(item.branchParent);item.branchEndEntrance=map(item.branchEndEntrance);foreach(var block in item.blocks)block.uid=map(block.uid);foreach(var key in item.bezierKeys){key.uid=map(key.uid);if(key.binding!=null){key.binding.target=map(key.binding.target);key.binding.keyId=map(key.binding.keyId);}}item.position=position+rotation*(item.position*scale);item.rotation+=angle;item.scale*=scale;}
  bool previous=restoringLayout;restoringLayout=true;
  try{foreach(var item in layout.items)if(IsContainer(item.kind))AddSavedItem(item);foreach(var item in layout.items)if(!IsContainer(item.kind))AddSavedItem(item);}finally{restoringLayout=previous;}
  var root=FindItem(rootId);if(root==null)throw new InvalidOperationException("Composite has no root "+id);root.go.name=ResortItemCatalog.Names[id];objects.Remove(root);objects.Add(root);
  ReconcileSceneHierarchy();
  foreach(var sourceUid in ResortContentLibrary.Current.Get(id).exteriorItemUids??Array.Empty<string>()){
   var node=PlacedNode(map(sourceUid));if(node!=null){node.houseExterior=true;var item=FindItem(node.placedUid);var owner=FindItem(item?.data.owner);if(owner!=null&&owner.data.kind==0)node.parent=HouseScopeNode(owner,true).id;}
  }
 }
}
}
