using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool positionEditing,positionHandleRecorded;string positionEditOwner;SelectionDepth positionEditDepth;bool positionEditOutdoor;
 int positionHandle=-1,positionHandleControl;Plane positionHandlePlane;Matrix4x4 positionAxes;Bounds positionStartBounds;Vector3 positionStartHit;Vector2 positionAppliedRatio;
 bool PositionGroup=>HouseExteriorScopeActive||selectionDepth==SelectionDepth.House||selectionDepth==SelectionDepth.Floor||StructureScope;
 void BeginPositionEdit(){

  var item=PositionGroup?CurrentHouse():selected;if(item==null)return;
  EndHierarchyReposition();slideCurveEditor=null;StopBezierGizmoDrag();EndPositionEdit();
  positionEditing=true;positionEditOwner=item.data.uid;positionEditDepth=selectionDepth;positionEditOutdoor=outdoorArea;placementClick=false;
  message=global::Seaside.LocalizedText.Get("af045e09c84117a6");
 }
 // LateUpdate applies the final cuts when the handle is released.
 void RefreshPositionCuts(){if(positionHandle<0)NegativeSpaceSystem.Refresh();}
 void EndPositionEdit(){if(positionHandle>=0&&GUIUtility.hotControl==positionHandleControl)GUIUtility.hotControl=0;positionHandle=-1;positionEditing=false;}
 void DrawPositionEditButton(Rect rect){if(GUI.Button(rect,positionEditing?global::Seaside.LocalizedText.Get("37b5a36966aeab63"):global::Seaside.LocalizedText.Get("26a73fd407a70a45"),button)){if(positionEditing)EndPositionEdit();else BeginPositionEdit();}}
 bool PositionTarget(out Placed item){
  item=FindItem(positionEditOwner);if(!positionEditing||item==null||!item.go||preview||walkMode||selectionDepth!=positionEditDepth||StructureScope&&outdoorArea!=positionEditOutdoor||(PositionGroup?CurrentHouse():selected)!=item){if(positionEditing)EndPositionEdit();return false;}return true;
 }
 List<Renderer> PositionRenderers(Placed item){
  if(HouseExteriorScopeActive){var exterior=new List<Renderer>();foreach(var tag in item.go.GetComponentsInChildren<FloorMembership>(true))if(HouseExteriorSurface(tag))exterior.AddRange(tag.GetComponentsInChildren<Renderer>());return exterior;}
  if(SelectedExteriorDeck)return new List<Renderer>(selectedFloor.GetComponentsInChildren<Renderer>());
  if(selectedBlock!=null)return RoomBlockRenderers(selectedBlock);
  if(StructureScope)return StructureRenderers().FindAll(renderer=>PositionHardRenderer(renderer,item));var result=new List<Renderer>();
  if(!PositionGroup){result.AddRange(item.go.GetComponentsInChildren<Renderer>());return result;}
  int layer=CurrentGroupLayer(item);
  if(selectionDepth==SelectionDepth.House)result.AddRange(item.go.GetComponentsInChildren<Renderer>());
  else foreach(var tag in item.go.GetComponentsInChildren<FloorMembership>(true))if(tag.storey==layer&&!HouseExteriorSurface(tag))result.AddRange(tag.GetComponentsInChildren<Renderer>());
  foreach(var child in objects)if(child.data.owner==item.data.uid&&(selectionDepth==SelectionDepth.House||child.data.storey==layer&&!IsHouseExteriorMember(child,item))&&(StructuralItem(child)||IsRoof(child.data.kind)||child.data.kind==4))result.AddRange(child.go.GetComponentsInChildren<Renderer>());
  result.RemoveAll(renderer=>!PositionHardRenderer(renderer,item));
  return result;
 }
 bool PositionHardRenderer(Renderer renderer,Placed house){if(!renderer||renderer.GetComponentInParent<WindowHandle>())return false;var member=WalkPlaced(renderer.transform);return member==house||member!=null&&(StructuralItem(member)||IsRoof(member.data.kind)||member.data.kind==4);}
 bool PositionBounds(Placed item,out Bounds bounds){
  bounds=new Bounds();bool any=false;var inverse=positionAxes.inverse;
  if(selectedBlock!=null){var b=selectedBlock;bounds=new Bounds(inverse.MultiplyPoint3x4(item.go.transform.TransformPoint(b.origin))+new Vector3(0,.045f,0),new Vector3(b.size.x,0,b.size.z));return true;}
  foreach(var renderer in PositionRenderers(item)){
   if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
   var filter=renderer.GetComponent<MeshFilter>();var local=filter&&filter.sharedMesh?filter.sharedMesh.bounds:renderer.bounds;
   for(int i=0;i<8;i++){var p=local.center+Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));if(filter&&filter.sharedMesh)p=filter.transform.TransformPoint(p);p=inverse.MultiplyPoint3x4(p);if(!any){bounds=new Bounds(p,Vector3.zero);any=true;}else bounds.Encapsulate(p);}
  }
  if(!any)return false;float height=SelectedExteriorDeck?selectedFloor.GetComponent<Renderer>().bounds.max.y:PositionGroup?(StructureScope?StructurePosition(item,CurrentGroupLayer(item)):GroupPosition(item,CurrentGroupLayer(item))).y:item.data.position.y;
  var center=bounds.center;center.y=height+.045f;bounds.center=center;var size=bounds.size;size.y=0;size.x=Mathf.Max(.1f,size.x);size.z=Mathf.Max(.1f,size.z);bounds.size=size;return true;
 }
 static Vector3 PositionCorner(Bounds bounds,int corner)=>new Vector3((corner&1)==0?bounds.min.x:bounds.max.x,bounds.center.y,(corner&2)==0?bounds.min.z:bounds.max.z);
 void DrawPositionHandles(){
  if(!PositionTarget(out var item))return;if(positionHandle<0)positionAxes=selectedBlock!=null?item.go.transform.localToWorldMatrix*Matrix4x4.TRS(selectedBlock.origin,selectedBlock.Orientation,Vector3.one):Matrix4x4.Rotate(Quaternion.Euler(0,item.data.rotation,0));if(!PositionBounds(item,out var bounds))return;
  for(int i=0;i<4;i++){var point=PositionCorner(bounds,i);var next=PositionCorner(bounds,i^1);DrawBezierScreenLine(positionAxes.MultiplyPoint3x4(point),positionAxes.MultiplyPoint3x4(next),new Color(.3f,1,.8f));next=PositionCorner(bounds,i^2);DrawBezierScreenLine(positionAxes.MultiplyPoint3x4(point),positionAxes.MultiplyPoint3x4(next),new Color(.3f,1,.8f));DrawBezierDot(positionAxes.MultiplyPoint3x4(point),positionHandle==i+1?Color.white:new Color(.3f,1,.8f),9,"");}
  DrawBezierDot(positionAxes.MultiplyPoint3x4(bounds.center),positionHandle==0?Color.white:new Color(1,.75f,.2f),11,global::Seaside.LocalizedText.Get("fc6bb436b8caf08b"));
 }
 bool HandlePositionHandles(EventType type,int button,Vector2 mouse){
  int control=GUIUtility.GetControlID(17349286,FocusType.Passive);if(!PositionTarget(out var item))return false;
  if(positionHandle>=0){
   if(type==EventType.MouseUp&&button==0){if(GUIUtility.hotControl==positionHandleControl)GUIUtility.hotControl=0;positionHandle=-1;return true;}
   if(type==EventType.MouseDrag&&button==0&&!OverUI(mouse)&&positionHandlePlane.Raycast(cam.ScreenPointToRay(mouse),out float distance)){
    var hit=positionAxes.inverse.MultiplyPoint3x4(cam.ScreenPointToRay(mouse).GetPoint(distance));
    if(!positionHandleRecorded){Remember();positionHandleRecorded=true;}
    if(positionHandle==0){var delta=positionAxes.MultiplyVector(hit-positionStartHit);delta.y=0;MovePositionTarget(item,delta);positionStartHit=hit;}
    else{
     int corner=positionHandle-1;var initial=PositionCorner(positionStartBounds,corner);
     var desired=initial+hit-positionStartHit;var resized=PositionHandleMath.Resize(positionStartBounds,corner,desired);
     var ratio=new Vector2(resized.size.x/positionStartBounds.size.x,resized.size.z/positionStartBounds.size.z);
     var step=new Vector2(ratio.x/positionAppliedRatio.x,ratio.y/positionAppliedRatio.y);ScalePositionTarget(item,step);positionAppliedRatio=ratio;
     if(PositionBounds(item,out var current)){var delta=positionAxes.MultiplyVector(resized.center-current.center);delta.y=0;MovePositionTarget(item,delta);}
    }
    Physics.SyncTransforms();RefreshCutaway();RefreshFloorVisuals();return true;
   }
   return button==0&&(type==EventType.MouseDown||type==EventType.MouseDrag||type==EventType.MouseUp);
  }
  if(type!=EventType.MouseDown||button!=0||OverUI(mouse))return false;
  if(positionHandle<0)positionAxes=selectedBlock!=null?item.go.transform.localToWorldMatrix*Matrix4x4.TRS(selectedBlock.origin,selectedBlock.Orientation,Vector3.one):Matrix4x4.Rotate(Quaternion.Euler(0,item.data.rotation,0));if(!PositionBounds(item,out var bounds))return true;
  int chosen=-1;float best=17*UIScale;
  for(int i=0;i<5;i++){var p=positionAxes.MultiplyPoint3x4((i==0?bounds.center:PositionCorner(bounds,i-1)));var screen=cam.WorldToScreenPoint(p);float d=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&d<best){best=d;chosen=i;}}
  if(chosen<0)return true;
  positionHandlePlane=new Plane(Vector3.up,positionAxes.MultiplyPoint3x4(bounds.center));if(!positionHandlePlane.Raycast(cam.ScreenPointToRay(mouse),out float start))return true;
  positionStartBounds=bounds;positionStartHit=positionAxes.inverse.MultiplyPoint3x4(cam.ScreenPointToRay(mouse).GetPoint(start));positionHandle=chosen;positionAppliedRatio=Vector2.one;positionHandleRecorded=false;positionHandleControl=control;GUIUtility.hotControl=control;return true;
 }
 void MovePositionTarget(Placed item,Vector3 delta){
  if(delta.sqrMagnitude<.00000001f)return;
  if(HouseExteriorScopeActive){TransformHouseExterior(item,delta,Vector2.one);return;}
  if(SelectedExteriorDeck){TransformExteriorDeck(item,delta,Vector2.one);return;}
  if(selectedBlock!=null){TransformRoomBlock(delta,Vector2.one);return;}
  if(PositionGroup)MoveHierarchyGroup(item,CurrentGroupLayer(item),delta);
  else{ReleaseCurveBindings(item);item.data.position+=delta;item.go.transform.position=item.data.position;if(IsContainer(item.data))SyncOwnedTransforms();InitializeFloors(item);}
 }
 void ScalePositionTarget(Placed item,Vector2 ratio){
  if(HouseExteriorScopeActive){TransformHouseExterior(item,Vector3.zero,ratio);return;}
  if(SelectedExteriorDeck){TransformExteriorDeck(item,Vector3.zero,ratio);return;}
  if(selectedBlock!=null){TransformRoomBlock(Vector3.zero,ratio);return;}
  Vector3 pivot=Vector3.zero;if(PositionBounds(item,out var bounds))pivot=item.go.transform.InverseTransformPoint(positionAxes.MultiplyPoint3x4(bounds.center));
  if(StructureScope){TransformStructure(item,CurrentGroupLayer(item),Vector3.zero,ratio,pivot,true);return;}
  if(IsBuilding(item.data)){
   bool before=outdoorArea;
   var layers=selectionDepth==SelectionDepth.Floor?new List<int>{CurrentGroupLayer(item)}:Layers(item.data).ConvertAll(layer=>layer.id);
   try{foreach(int layer in layers){outdoorArea=false;TransformStructure(item,layer,Vector3.zero,ratio,pivot,true);if(selectionDepth==SelectionDepth.House){outdoorArea=true;TransformStructure(item,layer,Vector3.zero,ratio,pivot,true);}}}finally{outdoorArea=before;}return;
  }
  var oldMatrix=item.go.transform.localToWorldMatrix;var planar=item.data.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;
  ReleaseCurveBindings(item);item.data.planarScale=new Vector2(planar.x*ratio.x,planar.y*ratio.y);item.go.transform.localScale=ItemScale(item.data);
  if(IsContainer(item.data)){
   var change=item.go.transform.localToWorldMatrix*oldMatrix.inverse;
   foreach(var child in objects)if(child.data.owner==item.data.uid&&child.data.kind!=YachtKind){
    var right=change.MultiplyVector(child.go.transform.right);var forward=change.MultiplyVector(child.go.transform.forward);var p=child.data.planarScale;if(p.x<=0||p.y<=0)p=Vector2.one;
    child.data.position=change.MultiplyPoint3x4(child.data.position);if(StructuralItem(child)||IsRoof(child.data.kind)||child.data.kind==4){child.data.planarScale=new Vector2(p.x*right.magnitude,p.y*forward.magnitude);child.data.rotation=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;}
    child.go.transform.SetPositionAndRotation(child.data.position,Quaternion.Euler(0,child.data.rotation,0));child.go.transform.localScale=ItemScale(child.data);InitializeFloors(child);
   }
   houseMatrices[item.data.uid]=item.go.transform.localToWorldMatrix;houseRotations[item.data.uid]=item.go.transform.rotation;
  }
  InitializeFloors(item);
 }
}
public static class PositionHandleMath {
 public static Bounds Resize(Bounds original,int corner,Vector3 desired){
  var opposite=new Vector3((corner&1)==0?original.max.x:original.min.x,original.center.y,(corner&2)==0?original.max.z:original.min.z);
  float sx=(corner&1)==0?-1:1,sz=(corner&2)==0?-1:1;
  float width=Mathf.Clamp((desired.x-opposite.x)*sx,.1f,Mathf.Max(.1f,original.size.x*20));float depth=Mathf.Clamp((desired.z-opposite.z)*sz,.1f,Mathf.Max(.1f,original.size.z*20));
  var moving=opposite+new Vector3(sx*width,0,sz*depth);return new Bounds((moving+opposite)/2,new Vector3(width,0,depth));
 }
}
}
