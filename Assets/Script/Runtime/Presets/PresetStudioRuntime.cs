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
  RestoreSceneHierarchy(null);presetStudio.definitionId=id;var definition=ItemSystem.Preset(id);
  if(definition.presetKind!=ResortPresetKind.Item){InstantiateCompositePreset(id,Vector3.zero,0,1);pendingCompositeRoot=null;}
  else Add(id,Vector3.zero,0,1);
  foreach(var placed in objects)InitializeFloors(placed);ResetIslandView();message=global::Seaside.LocalizedText.Get("e7ac41d657fa006d")+definition.name;
 }

 void DrawPresetStudioToolbar(float width){
  if(studioPresetIds.Length==0)return;float x=width-660;
  if(GUI.Button(new Rect(x,24,54,36),"◀",button)){studioPresetIndex=(studioPresetIndex-1+studioPresetIds.Length)%studioPresetIds.Length;}
  int id=studioPresetIds[studioPresetIndex];GUI.Label(new Rect(x+62,27,270,30),$"{id:00} · {ItemSystem.Preset(id).name}",small);
  if(GUI.Button(new Rect(x+340,24,88,36),global::Seaside.LocalizedText.Get("f3fbd430a25a0a2c"),button))LoadStudioPreset(id);
  if(GUI.Button(new Rect(x+438,24,100,36),global::Seaside.LocalizedText.Get("7738b8a3482acdc3"),button))PublishStudioPreset(id);
  if(GUI.Button(new Rect(x+548,24,88,36),global::Seaside.LocalizedText.Get("926a50b98ece2667"),button))UndoHierarchy();
 }

 void PublishStudioPreset(int id){
  try{
   var layout=JsonUtility.FromJson<Layout>(Snapshot());ReadGroupDocument(layout);
   if(!PresetStudioWorkspace.Publish(id,layout)){message=global::Seaside.LocalizedText.Get("7427a1e81b2c0ac7");return;}
   var definition=ItemSystem.Preset(id);bool composite=definition.presetKind!=ResortPresetKind.Item;message=(composite?global::Seaside.LocalizedText.Get("0774a4927f622c11"):global::Seaside.LocalizedText.Get("c3d084da0b5f91c6"))+definition.name;
  }catch(Exception exception){message=global::Seaside.LocalizedText.Get("2ef6ab3e659c0c34")+exception.Message;}
 }
}
}
