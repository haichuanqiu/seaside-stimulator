using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Seaside {
public partial class ResortEditor {
 const int WorkshopLayer=30;
 bool presetWorkshop,presetLibrary,presetGesture,presetDragMode,presetSnap=true;
 AssemblyPreset presetDraft;PlayerPresetStore playerPresetStore;
 PlayerPresetStore PlayerPresets=>playerPresetStore??(playerPresetStore=new PlayerPresetStore(Path.Combine(Application.persistentDataPath,"player-group-presets.json")));
 string presetPartId,presetStatus="",presetSavedState;GameObject presetRoot;readonly Dictionary<string,Transform> presetTransforms=new Dictionary<string,Transform>();readonly Stack<string> presetHistory=new Stack<string>();
 Vector3 presetReturnTarget,presetCameraPosition;Quaternion presetCameraRotation;float presetReturnYaw,presetReturnPitch,presetReturnDistance;int presetReturnMask;bool presetReturnFog;
 Vector2 presetListScroll,presetInspectorScroll,presetLibraryScroll;string presetColorText;bool presetParentMenu;
 int presetDrag=-1,presetDragControl;Plane presetDragPlane;Vector3 presetDragStart,presetMoveRaw;Bounds presetDragBounds;Vector2 presetDragRatio;
 bool PresetDirty=>presetDraft!=null&&AssemblyProtocol.Json(presetDraft)!=presetSavedState;
 AssemblyPart PresetPart=>presetDraft?.parts.Find(p=>p.id==presetPartId);
 void ChoosePlayerPreset(AssemblyPreset value){
  presetLibrary=false;Choose(ResortContentLibrary.PlayerAssemblyId);if(tool!=ResortContentLibrary.PlayerAssemblyId||!preview)return;housePlacementData=ItemSystem.DefaultItem(ResortContentLibrary.PlayerAssemblyId);housePlacementData.assembly=AssemblyProtocol.Copy(value);
  if(preview){preview.SetActive(false);Destroy(preview);}preview=AssemblyVisual.Create(value);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;message=global::Seaside.LocalizedText.Get("c503005132f1bae2")+value.name+global::Seaside.LocalizedText.Get("605df8add735b9dd");
 }
 void OpenPresetWorkshop(AssemblyPreset value=null){
  if(presetWorkshop)return;Cancel();presetLibrary=false;presetWorkshop=true;presetDraft=value==null?new AssemblyPreset():AssemblyProtocol.Copy(value);presetSavedState=AssemblyProtocol.Json(presetDraft);presetPartId=presetDraft.parts.FirstOrDefault()?.id;presetHistory.Clear();presetGesture=false;presetDragMode=false;presetNumberDrafts.Clear();
  presetReturnTarget=target;presetReturnYaw=yaw;presetReturnPitch=pitch;presetReturnDistance=distance;presetReturnMask=cam.cullingMask;presetCameraPosition=cam.transform.position;presetCameraRotation=cam.transform.rotation;presetReturnFog=RenderSettings.fog;
  cam.cullingMask=1<<WorkshopLayer;target=new Vector3(0,10000,0);yaw=35;pitch=28;distance=12;pendingOrbit=Vector2.zero;pendingZoom=0;rightPointerHeld=false;cameraReady=false;RenderSettings.fog=false;Shader.SetGlobalVector("_SeasideDistanceFog",new Vector4(1000000,2000000,0,0));
  RebuildPresetDraft();FramePreset();presetStatus=global::Seaside.LocalizedText.Get("0ddff80aade46550");
 }
 void ClosePresetWorkshop(){
  presetWorkshop=false;EndPresetDrag();if(presetRoot){presetRoot.SetActive(false);Destroy(presetRoot);}presetRoot=null;presetTransforms.Clear();
  cam.cullingMask=presetReturnMask;cam.transform.SetPositionAndRotation(presetCameraPosition,presetCameraRotation);target=presetReturnTarget;yaw=presetReturnYaw;pitch=presetReturnPitch;distance=presetReturnDistance;cameraReady=false;RenderSettings.fog=presetReturnFog;pendingOrbit=Vector2.zero;pendingZoom=0;rightPointerHeld=false;if(Event.current!=null)GUI.FocusControl(null);UpdateDistanceFog();presetStatus=global::Seaside.LocalizedText.Get("e1763410e43a5cdf");
 }
 void RebuildPresetDraft(){
  EndPresetDrag();presetNumberDrafts.Clear();if(presetRoot){presetRoot.SetActive(false);Destroy(presetRoot);}presetTransforms.Clear();presetRoot=AssemblyVisual.Create(presetDraft,WorkshopLayer);presetRoot.transform.position=new Vector3(0,10000,0);foreach(var tag in presetRoot.GetComponentsInChildren<AssemblyPartIdentity>())presetTransforms[tag.id]=tag.transform;Physics.SyncTransforms();presetColorText=PresetPart?.color;
 }
 void RecordPreset(){presetHistory.Push(AssemblyProtocol.Json(presetDraft));}
 void BeginPresetGesture(){if(!presetGesture){RecordPreset();presetGesture=true;}}
 void UndoPreset(){if(presetHistory.Count==0)return;presetDraft=JsonUtility.FromJson<AssemblyPreset>(presetHistory.Pop());if(PresetPart==null)presetPartId=presetDraft.parts.FirstOrDefault()?.id;RebuildPresetDraft();presetStatus=global::Seaside.LocalizedText.Get("09b2dda42c9d749a");}
 void SelectPresetPart(string id){EndPresetDrag();presetPartId=id;presetColorText=PresetPart?.color;presetInspectorScroll=Vector2.zero;presetParentMenu=false;if(Event.current!=null)GUI.FocusControl(null);}
 void AddPresetPart(string type){
  if(presetDraft.parts.Count>=128){presetStatus=global::Seaside.LocalizedText.Get("70544c53035f9809");return;}RecordPreset();var parent=PresetPart?.primitive=="Group"?PresetPart.id:"";var part=new AssemblyPart{id=Guid.NewGuid().ToString("N"),name=AssemblyProtocol.Labels[Array.IndexOf(AssemblyProtocol.Types,type)]+" "+(presetDraft.parts.Count+1),primitive=type,parent=parent,position=type=="Group"?Vector3.zero:new Vector3(0,.5f,0)};presetDraft.parts.Add(part);presetPartId=part.id;RebuildPresetDraft();
 }
 void DeletePresetPart(){var p=PresetPart;if(p==null)return;RecordPreset();var ids=presetDraft.parts.Where(n=>AssemblyProtocol.Descendant(presetDraft,n.id,p.id)).Select(n=>n.id).ToHashSet();presetDraft.parts.RemoveAll(n=>ids.Contains(n.id));presetPartId=presetDraft.parts.FirstOrDefault()?.id;RebuildPresetDraft();}
 void DuplicatePresetPart(){
  var p=PresetPart;if(p==null)return;var all=presetDraft.parts.Where(n=>AssemblyProtocol.Descendant(presetDraft,n.id,p.id)).ToArray();if(presetDraft.parts.Count+all.Length>128){presetStatus=global::Seaside.LocalizedText.Get("47517da50aabe1b6");return;}RecordPreset();var map=all.ToDictionary(n=>n.id,n=>Guid.NewGuid().ToString("N"));foreach(var source in all){var copy=JsonUtility.FromJson<AssemblyPart>(JsonUtility.ToJson(source));copy.id=map[source.id];copy.parent=map.TryGetValue(source.parent??"",out var parent)?parent:source.parent;if(source==p){copy.position+=Vector3.right;copy.name+=global::Seaside.LocalizedText.Get("6ded4e175cd7f0e1");}presetDraft.parts.Add(copy);}presetPartId=map[p.id];RebuildPresetDraft();
 }
 void UpdatePresetPose(AssemblyPart part){if(!presetTransforms.TryGetValue(part.id,out var t))return;t.localPosition=part.position;t.localEulerAngles=part.rotation;t.localScale=part.scale;Physics.SyncTransforms();}
 void SavePresetDraft(bool copy){try{presetDraft=PlayerPresets.Save(presetDraft,copy);presetSavedState=AssemblyProtocol.Json(presetDraft);presetStatus=global::Seaside.LocalizedText.Get("43c098b0ff8d99f0")+presetDraft.name+global::Seaside.LocalizedText.Get("57aa70856c170258");}catch(Exception e){presetStatus=global::Seaside.LocalizedText.Get("6ade7baf8737c099")+e.Message;}}
 bool PresetBounds(out Bounds bounds){bounds=new Bounds();var p=PresetPart;if(p==null||!presetTransforms.TryGetValue(p.id,out var t))return false;bool any=false;foreach(var r in t.GetComponentsInChildren<Renderer>()){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}if(!any)bounds=new Bounds(t.position,Vector3.one*.5f);return true;}
 void FramePreset(){var renderers=presetRoot.GetComponentsInChildren<Renderer>();Bounds b=new Bounds(presetRoot.transform.position,Vector3.one*2);if(renderers.Length>0){b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);}target=b.center;distance=Mathf.Clamp(b.size.magnitude*1.7f,4,250);cameraReady=false;AnimateCamera();}
 void TickPresetWorkshop(){
  var k=Keyboard.current;if(k==null)return;
  bool typing=GUIUtility.keyboardControl!=0;if(!typing){if(k.zKey.wasPressedThisFrame&&k.ctrlKey.isPressed)UndoPreset();if(k.deleteKey.wasPressedThisFrame)DeletePresetPart();if(k.escapeKey.wasPressedThisFrame){presetDragMode=false;EndPresetDrag();}if(k.rKey.wasPressedThisFrame&&PresetPart!=null){RecordPreset();PresetPart.rotation.y=Mathf.Repeat(PresetPart.rotation.y+15,360);UpdatePresetPose(PresetPart);}
   var move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));target+=Quaternion.Euler(0,yaw,0)*move*Time.unscaledDeltaTime*distance*.28f;
  }
  yaw+=pendingOrbit.x*.25f;pitch=Mathf.Clamp(pitch+pendingOrbit.y*.2f,15,82);pendingOrbit=Vector2.zero;distance=Mathf.Clamp(distance*Mathf.Exp(pendingZoom*.07f),2,250);pendingZoom=0;AnimateCamera();
 }
 void EndPresetDrag(){if(presetDrag>=0&&GUIUtility.hotControl==presetDragControl)GUIUtility.hotControl=0;presetDrag=-1;}
 void HandlePresetPointer(EventType type,int button,Vector2 position,Vector2 delta){
  bool over=OverUI(position);
  if(type==EventType.MouseDown){presetGesture=false;}
  if(type==EventType.ScrollWheel&&!over){pendingZoom+=delta.y;Event.current.Use();return;}
  if(type==EventType.MouseDown&&button==1){rightPointerHeld=!over;GUI.FocusControl(null);}
  if(type==EventType.MouseDrag&&button==1&&rightPointerHeld&&!over){pendingOrbit+=delta;Event.current.Use();return;}
  if(type==EventType.MouseUp&&button==1)rightPointerHeld=false;
  if(type==EventType.MouseUp&&button==0){EndPresetDrag();presetGesture=false;return;}
  if(presetDrag>=0&&type==EventType.MouseDrag&&button==0&&!over&&presetDragPlane.Raycast(cam.ScreenPointToRay(position),out float d)){
   var p=PresetPart;var t=presetTransforms[p.id];var hit=cam.ScreenPointToRay(position).GetPoint(d);BeginPresetGesture();
   if(presetDrag==0){presetMoveRaw+=hit-presetDragStart;t.position=presetMoveRaw;p.position=t.localPosition;if(presetSnap){p.position.x=Mathf.Round(p.position.x*2)/2;p.position.z=Mathf.Round(p.position.z*2)/2;}presetDragStart=hit;}
   else {var desired=PositionCorner(presetDragBounds,presetDrag-1)+hit-presetDragStart;var b=PositionHandleMath.Resize(presetDragBounds,presetDrag-1,desired);var ratio=new Vector2(b.size.x/presetDragBounds.size.x,b.size.z/presetDragBounds.size.z);var step=new Vector3(ratio.x/presetDragRatio.x,1,ratio.y/presetDragRatio.y);t.localScale=Vector3.Scale(t.localScale,step);p.scale=new Vector3(Mathf.Clamp(t.localScale.x,.02f,100),Mathf.Clamp(t.localScale.y,.02f,100),Mathf.Clamp(t.localScale.z,.02f,100));t.localScale=p.scale;
    if(PresetBounds(out var current)){t.position+=new Vector3(b.center.x-current.center.x,0,b.center.z-current.center.z);}p.position=t.localPosition;presetDragRatio=ratio;
   }p.position=new Vector3(Mathf.Clamp(p.position.x,-100,100),Mathf.Clamp(p.position.y,-100,100),Mathf.Clamp(p.position.z,-100,100));UpdatePresetPose(p);Event.current.Use();return;
  }
  if(type!=EventType.MouseDown||button!=0||over)return;GUI.FocusControl(null);
  if(presetDragMode&&PresetBounds(out var bounds)){
   int chosen=-1;float best=17*UIScale;for(int i=0;i<5;i++){var point=i==0?bounds.center:PositionCorner(bounds,i-1);var screen=cam.WorldToScreenPoint(point);float dist=Vector2.Distance(position,new Vector2(screen.x,screen.y));if(screen.z>0&&dist<best){best=dist;chosen=i;}}
   if(chosen>=0){presetDragPlane=new Plane(Vector3.up,bounds.center);if(presetDragPlane.Raycast(cam.ScreenPointToRay(position),out float start)){presetDrag=chosen;presetMoveRaw=presetTransforms[PresetPart.id].position;presetDragStart=cam.ScreenPointToRay(position).GetPoint(start);presetDragBounds=bounds;presetDragRatio=Vector2.one;presetDragControl=GUIUtility.GetControlID(162742,FocusType.Passive);GUIUtility.hotControl=presetDragControl;Event.current.Use();return;}}
  }
  var hits=Physics.RaycastAll(cam.ScreenPointToRay(position),cam.farClipPlane,1<<WorkshopLayer);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));foreach(var hit in hits){var tag=hit.transform.GetComponent<AssemblyPartIdentity>();if(tag&&hit.transform.IsChildOf(presetRoot.transform)){SelectPresetPart(tag.id);Event.current.Use();break;}}
 }
 void DrawPresetGizmos(){
  var origin=presetRoot.transform.position;for(int i=-10;i<=10;i++){var color=i==0?new Color(.25f,.55f,.55f):new Color(.2f,.3f,.32f);DrawBezierScreenLine(origin+new Vector3(i,0,-10),origin+new Vector3(i,0,10),color);DrawBezierScreenLine(origin+new Vector3(-10,0,i),origin+new Vector3(10,0,i),color);}
  if(!PresetBounds(out var b))return;var min=b.min;var max=b.max;for(int i=0;i<8;i++)for(int axis=0;axis<3;axis++)if((i&(1<<axis))==0){int next=i|(1<<axis);Func<int,Vector3> corner=n=>new Vector3((n&1)==0?min.x:max.x,(n&2)==0?min.y:max.y,(n&4)==0?min.z:max.z);DrawBezierScreenLine(corner(i),corner(next),new Color(1,.75f,.2f));}
  if(presetDragMode){DrawBezierDot(b.center,new Color(1,.75f,.2f),11,global::Seaside.LocalizedText.Get("fc6bb436b8caf08b"));for(int i=0;i<4;i++)DrawBezierDot(PositionCorner(b,i),new Color(.3f,1,.8f),9,"");}
 }
}
}




