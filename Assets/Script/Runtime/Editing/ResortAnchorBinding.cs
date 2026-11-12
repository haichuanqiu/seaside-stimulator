using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 class PendingAnchor {public BezierAnchorBinding x,z,follow;}
 readonly Dictionary<BezierKey,PendingAnchor> pendingKeyAnchors=new Dictionary<BezierKey,PendingAnchor>();
 SliderAnchor clickedSliderAnchor;bool sliderPositionChanged;
 static string KeyUid(BezierKey key){if(string.IsNullOrEmpty(key.uid))key.uid=System.Guid.NewGuid().ToString("N");return key.uid;}
 void ReleaseKeyBinding(BezierKey key){if(key.binding!=null)key.binding.active=false;pendingKeyAnchors.Remove(key);}
 void ReleaseCurveBindings(Placed path){if(IsBezierKind(path.data.kind)&&path.data.bezierKeys!=null)foreach(var key in path.data.bezierKeys)ReleaseKeyBinding(key);}
 bool ResolveAnchor(BezierAnchorBinding reference,out Vector3 surface){
  surface=Vector3.zero;if(reference==null)return false;var target=FindItem(reference.target);if(target==null||!target.go)return false;
  if(reference.type=="entrance"&&target.data.kind==31){surface=EntranceAnchor(target);return true;}
  var keys=target.data.bezierKeys;if(target.data.kind!=4||keys==null||keys.Count<2)return false;
  if(reference.type=="key"){
   var key=keys.Find(k=>KeyUid(k)==reference.keyId);if(key==null)return false;surface=target.go.transform.TransformPoint(key.position+Vector3.up*.27f);return true;
  }
  if(reference.type=="edge"){
   if(!ResolveDisplayedEdge(target,reference,out var anchor))return false;
   surface=anchor.surface;return true;
  }
  return false;
 }
 bool BindingWouldCycle(Placed path,BezierAnchorBinding reference){return AnchorDependencyReaches(reference.target,path.data.uid,new HashSet<string>());}
 bool AnchorDependencyReaches(string current,string destination,HashSet<string> visited){
  if(current==destination)return true;if(string.IsNullOrEmpty(current)||!visited.Add(current))return false;var target=FindItem(current);if(target==null||target.data.kind!=4)return false;
  if(AnchorDependencyReaches(target.data.branchParent,destination,visited))return true;
  foreach(var key in target.data.bezierKeys)if(key.binding!=null&&key.binding.active&&AnchorDependencyReaches(key.binding.target,destination,visited))return true;return false;
 }
 void RecordKeyAnchorClick(Placed path,BezierKey key,int axis,SliderAnchor marker){
  if(marker==null)return;
  if(marker.reference==null){BeginParameterChange();ReleaseKeyBinding(key);return;}
  BeginParameterChange();if(key.binding!=null)key.binding.active=false;
  int keyIndex=path.data.bezierKeys.IndexOf(key);if(keyIndex==0)path.data.branchParent=null;if(keyIndex==path.data.bezierKeys.Count-1)path.data.branchEndEntrance=null;
  if(!pendingKeyAnchors.TryGetValue(key,out var pending)){pending=new PendingAnchor();pendingKeyAnchors[key]=pending;}
  if(axis==0)pending.x=marker.reference.Copy();else if(axis==2)pending.z=marker.reference.Copy();
  else{pending.x=null;pending.z=null;}
  // Only a marker captured as purple may offer the explicit follow action.
  pending.follow=marker.nearest?marker.reference.Copy():null;
 }
 void CommitKeyAnchorBinding(Placed path,BezierKey key){
  if(!pendingKeyAnchors.TryGetValue(key,out var pending)||pending.x==null||pending.z==null||pending.x.Identity!=pending.z.Identity)return;
  if(pending.follow==null||pending.follow.Identity!=pending.x.Identity)return;
  if(key.binding!=null&&key.binding.active&&key.binding.Identity==pending.x.Identity)return;
  BindKeyToAnchor(path,key,pending.x,true);
 }
 void BindKeyToAnchor(Placed path,BezierKey key,BezierAnchorBinding reference,bool fullAlignment){
  if(BindingWouldCycle(path,reference)){message=global::Seaside.LocalizedText.Get("2d35229e07ff828f");pendingKeyAnchors.Remove(key);return;}
  if(!ResolveAnchor(reference,out var surface)){pendingKeyAnchors.Remove(key);return;}
  BeginParameterChange();var world=path.go.transform.TransformPoint(key.position);var target=surface-path.go.transform.TransformVector(Vector3.up*.27f);
  var binding=reference.Copy();binding.active=true;binding.heightOffset=fullAlignment?0:world.y-target.y;key.binding=binding;
  PrepareBezierAnchorGrowth(path,path.data.bezierKeys.IndexOf(key));
  world.x=target.x;world.z=target.z;if(fullAlignment)world.y=target.y;key.position=path.go.transform.InverseTransformPoint(world);
  int index=path.data.bezierKeys.IndexOf(key);if(index==0)path.data.branchParent=null;if(index==path.data.bezierKeys.Count-1)path.data.branchEndEntrance=null;
  RebuildBezier(path);message=global::Seaside.LocalizedText.Get("30947a8431da1973")+binding.label+global::Seaside.LocalizedText.Get("d580f21f6b86a3d1");
 }
 float DrawFollowAnchorButton(Placed path,BezierKey key,float y){
  if(!pendingKeyAnchors.TryGetValue(key,out var pending)||pending.follow==null||key.binding!=null&&key.binding.active&&key.binding.Identity==pending.follow.Identity)return 0;
  var old=GUI.backgroundColor;GUI.backgroundColor=NearestAnchorColor;
  var style=new GUIStyle(button){fontSize=13,wordWrap=true,normal={textColor=Color.white},fixedHeight=0};
  if(GUI.Button(new Rect(0,y,185,42),global::Seaside.LocalizedText.Get("c91df0c7b2745251")+pending.follow.label,style))BindKeyToAnchor(path,key,pending.follow,true);
  GUI.backgroundColor=old;return 52;
 }
 void RefreshBezierAnchorBindings(){UpgradeLegacyBranchBindings();var completed=new HashSet<string>();var visiting=new HashSet<string>();foreach(var path in objects)if(IsBezierKind(path.data.kind))RefreshBoundCurve(path,completed,visiting);}
 void RefreshBoundCurve(Placed path,HashSet<string> completed,HashSet<string> visiting){
  if(path.data.bezierKeys==null||path.data.bezierKeys.Count<2||completed.Contains(path.data.uid)||!visiting.Add(path.data.uid))return;
  var parent=FindItem(path.data.branchParent);if(parent!=null&&parent.data.kind==4)RefreshBoundCurve(parent,completed,visiting);
  foreach(var key in path.data.bezierKeys)if(key.binding!=null&&key.binding.active){var target=FindItem(key.binding.target);if(target!=null&&target.data.kind==4)RefreshBoundCurve(target,completed,visiting);}
  RefreshBezierBranch(path,new HashSet<string>());bool changed=false;
  foreach(var key in path.data.bezierKeys)if(key.binding!=null&&key.binding.active){
   if(!ResolveAnchor(key.binding,out var surface)){key.binding.active=false;pendingKeyAnchors.Remove(key);continue;}
   key.binding.heightOffset=0;var point=surface-path.go.transform.TransformVector(Vector3.up*.27f);var local=path.go.transform.InverseTransformPoint(point);
   if((local-key.position).sqrMagnitude>.0000001f){key.position=local;changed=true;}
  }
  if(changed)RebuildBezier(path);visiting.Remove(path.data.uid);completed.Add(path.data.uid);
 }
 void DrawKeyBindingStatus(BezierKey key,float y){
  if(key.binding==null||!key.binding.active)return;
  var previous=GUI.color;GUI.color=NearestAnchorColor;
  GUI.DrawTexture(new Rect(3,y+11,12,10),Texture2D.whiteTexture);
  GUI.DrawTexture(new Rect(5,y+5,2,7),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(11,y+5,2,7),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(5,y+4,8,2),Texture2D.whiteTexture);
  GUI.color=previous;GUI.Label(new Rect(22,y,163,39),global::Seaside.LocalizedText.Get("909e845ac11b250b")+key.binding.label,new GUIStyle(small){normal={textColor=NearestAnchorColor},wordWrap=true});
 }
}
}
