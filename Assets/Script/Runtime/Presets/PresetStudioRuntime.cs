using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Seaside {
public partial class ResortEditor {
 PresetStudioWorkspace presetStudio;
 int[] studioPresetIds=Array.Empty<int>();int studioPresetIndex;
 bool StudioMode=>presetStudio;

 bool TryLoadPresetStudio(){
  presetStudio=FindFirstObjectByType<PresetStudioWorkspace>();if(!presetStudio)return false;
  studioPresetIds=ResortContentLibrary.Current.presets.Select(entry=>entry.definition?JsonUtility.FromJson<ResortPresetDefinition>(entry.definition.text):null).Where(value=>value!=null).OrderBy(value=>value.id).Select(value=>value.id).ToArray();
  studioPresetIndex=Mathf.Max(0,Array.IndexOf(studioPresetIds,presetStudio.definitionId));
  if(studioPresetIds.Length>0)LoadStudioPreset(studioPresetIds[studioPresetIndex]);return true;
 }

 void LoadStudioPreset(int id){
  Cancel();if(room)ExitRoom();foreach(var placed in objects)if(placed.go){placed.go.SetActive(false);Destroy(placed.go);}objects.Clear();houseMatrices.Clear();houseRotations.Clear();selected=null;selectedBlock=null;selectedFloor=null;selectedWindow=null;parentRoomBlock=null;
  presetStudio.definitionId=id;var definition=ResortContentLibrary.Current.Get(id);
  if(definition.composition!=null&&definition.composition.items!=null&&definition.composition.items.Count>0)InstantiateCompositePreset(id,Vector3.zero,0,1);
  else Add(id,Vector3.zero,0,1);
  RestoreSceneHierarchy(null);foreach(var placed in objects)InitializeFloors(placed);ResetIslandView();message="预设工作室 · 已从 JSON 加载 "+definition.name;
 }

 void DrawPresetStudioToolbar(float width){
  if(studioPresetIds.Length==0)return;float x=width-660;
  if(GUI.Button(new Rect(x,24,54,36),"◀",button)){studioPresetIndex=(studioPresetIndex-1+studioPresetIds.Length)%studioPresetIds.Length;}
  int id=studioPresetIds[studioPresetIndex];GUI.Label(new Rect(x+62,27,270,30),$"{id:00} · {ResortContentLibrary.Current.Get(id).name}",small);
  if(GUI.Button(new Rect(x+340,24,88,36),"加载 JSON",button))LoadStudioPreset(id);
  if(GUI.Button(new Rect(x+438,24,100,36),"Save 发布",button))PublishStudioPreset(id);
  if(GUI.Button(new Rect(x+548,24,88,36),"撤销",button))UndoHierarchy();
 }

 void PublishStudioPreset(int id){
  try{
   var layout=JsonUtility.FromJson<Layout>(Snapshot());
   if(!PresetStudioWorkspace.Publish(id,layout)){message="发布桥接器未连接，请确认在 Unity Editor 中运行";return;}
   var definition=ResortContentLibrary.Current.Get(id);bool composite=definition.composition!=null&&definition.composition.items!=null&&definition.composition.items.Count>0;message=(composite?"已发布 JSON · ":"已发布 Prefab + JSON · ")+definition.name;
  }catch(Exception exception){message="发布失败 · "+exception.Message;}
 }
}
}
