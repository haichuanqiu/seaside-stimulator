using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Texture2D bezierDotTexture;
 bool bezierDragging,bezierDragRecorded;string bezierDragOwner;
 int bezierDragKey,bezierDragHandle,bezierDragControl;
 Vector3 bezierDragWorld,bezierDragHit;float bezierDragLocalY;Plane bezierDragPlane;
 Vector3 BezierHandleLocal(BezierKey key,int handle)=>key.position+(handle==1?key.inTangent:handle==2?key.outTangent:Vector3.zero);
 bool HitBezierGizmo(Vector2 mouse,out int index,out int handle){
  index=-1;handle=0;if(walkMode||preview||!CanEditCurve||selected.data.bezierKeys==null)return false;
  float best=14*UIScale;var keys=selected.data.bezierKeys;
  for(int i=0;i<keys.Count;i++){
   var screen=cam.WorldToScreenPoint(selected.go.transform.TransformPoint(keys[i].position+Vector3.up*.3f));
   float distance=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&distance<best){best=distance;index=i;handle=0;}
  }
  if(bezierKey>=0&&bezierKey<keys.Count)for(int h=1;h<=2;h++){
   var screen=cam.WorldToScreenPoint(selected.go.transform.TransformPoint(BezierHandleLocal(keys[bezierKey],h)+Vector3.up*.3f));
   float distance=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&distance<best){best=distance;index=bezierKey;handle=h;}
  }
  return index>=0;
 }
 bool HandleBezierGizmoPointer(EventType type,int button,Vector2 mouse){
  int control=GUIUtility.GetControlID(17349281,FocusType.Passive);
  if(!CanEditCurve){if(bezierDragging)StopBezierGizmoDrag();return false;}
  if(bezierDragging){
   var item=FindItem(bezierDragOwner);
   if(item==null||selected!=item||bezierDragKey>=item.data.bezierKeys.Count){StopBezierGizmoDrag();return false;}
   if(type==EventType.MouseUp&&button==0){StopBezierGizmoDrag();return true;}
   if(type==EventType.MouseDrag&&button==0){
    var ray=cam.ScreenPointToRay(mouse);
    if(!OverUI(mouse)&&bezierDragPlane.Raycast(ray,out float distance)){
     var world=bezierDragWorld+ray.GetPoint(distance)-bezierDragHit;
     var local=item.go.transform.InverseTransformPoint(world);local.y=bezierDragLocalY;
     var key=item.data.bezierKeys[bezierDragKey];var before=BezierHandleLocal(key,bezierDragHandle);
     if((local-before).sqrMagnitude>.0000001f){
      if(!bezierDragRecorded){Remember();bezierDragRecorded=true;}PrepareBezierAnchorGrowth(item,bezierDragKey);
      if(bezierDragHandle==0){ReleaseKeyBinding(key);if(bezierDragKey==0)item.data.branchParent=null;if(bezierDragKey==item.data.bezierKeys.Count-1)item.data.branchEndEntrance=null;key.position=local;}else if(bezierDragHandle==1)key.inTangent=local-key.position;else key.outTangent=local-key.position;
      RebuildBezier(item);
     }
    }
    return true;
   }
   return button==0&&(type==EventType.MouseDown||type==EventType.MouseUp);
  }
  if(type!=EventType.MouseDown||button!=0||OverUI(mouse))return false;
  if(!HitBezierGizmo(mouse,out int index,out int handle)){
   if(!SelectOtherBezierGizmo(mouse)||!HitBezierGizmo(mouse,out index,out handle))return TryCreateBezierBranch(mouse);
  }
  bezierKey=index;bezierHandle=handle;bezierSelection=selected.data.uid;
  var start=BezierHandleLocal(selected.data.bezierKeys[index],handle);bezierDragWorld=selected.go.transform.TransformPoint(start);bezierDragLocalY=start.y;
  var visual=selected.go.transform.TransformPoint(start+Vector3.up*.3f);bezierDragPlane=new Plane(Vector3.up,visual);
  if(bezierDragPlane.Raycast(cam.ScreenPointToRay(mouse),out float hitDistance)){
   bezierDragHit=cam.ScreenPointToRay(mouse).GetPoint(hitDistance);bezierDragOwner=selected.data.uid;bezierDragKey=index;bezierDragHandle=handle;bezierDragging=true;bezierDragRecorded=false;bezierDragControl=control;GUIUtility.hotControl=control;
  }
  return true;
 }
 void StopBezierGizmoDrag(){if(GUIUtility.hotControl==bezierDragControl)GUIUtility.hotControl=0;bezierDragging=false;bezierDragOwner=null;bezierDragRecorded=false;}
 void DrawBezierDot(Vector3 world,Color color,float radius,string text,string anchorId=null){
  if(anchorId!=null&&anchorId==nearestBezierAnchor)color=NearestAnchorColor;var screen=cam.WorldToScreenPoint(world);if(screen.z<=0||OverUI(new Vector2(screen.x,screen.y)))return;
  if(!bezierDotTexture){int size=32;bezierDotTexture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Bezier gizmo circle",hideFlags=HideFlags.HideAndDontSave};var pixels=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){float distance=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*size/2);pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(size/2-distance));}bezierDotTexture.SetPixels(pixels);bezierDotTexture.Apply();}
  var point=new Vector2(screen.x/UIScale,(Screen.height-screen.y)/UIScale);var previous=GUI.color;GUI.color=new Color(.04f,.09f,.1f,.95f);GUI.DrawTexture(new Rect(point.x-radius-2,point.y-radius-2,(radius+2)*2,(radius+2)*2),bezierDotTexture);GUI.color=color;GUI.DrawTexture(new Rect(point.x-radius,point.y-radius,radius*2,radius*2),bezierDotTexture);GUI.color=previous;
  GUI.Label(new Rect(point.x+radius+5,point.y-10,70,22),text,small);
 }
 void DrawBezierGizmos(){
  if(walkMode||!CanEditCurve||preview||selected.data.bezierKeys==null)return;
  RefreshNearestBezierAnchor();var p=selected;var keys=p.data.bezierKeys;
  foreach(var other in objects)if(other!=p&&other.data.kind==4&&other.data.bezierKeys!=null){
   var otherKeys=other.data.bezierKeys;
   for(int i=0;i<otherKeys.Count-1;i++){var last=other.go.transform.TransformPoint(BezierBoardwalk.Point(otherKeys[i],otherKeys[i+1],0)+Vector3.up*.3f);for(int step=1;step<=32;step++){var next=other.go.transform.TransformPoint(BezierBoardwalk.Point(otherKeys[i],otherKeys[i+1],step/32f)+Vector3.up*.3f);DrawBezierScreenLine(last,next,new Color(.45f,.7f,.8f,.45f));last=next;}}
   for(int i=0;i<otherKeys.Count;i++)DrawBezierDot(other.go.transform.TransformPoint(otherKeys[i].position+Vector3.up*.3f),new Color(.5f,.75f,.85f,.7f),5,"K"+(i+1),KeyAnchorId(other,i));
   DrawBezierBranchAnchors(other,false);
  }
  for(int i=0;i<keys.Count-1;i++){
   var last=p.go.transform.TransformPoint(BezierBoardwalk.Point(keys[i],keys[i+1],0)+Vector3.up*.3f);
   for(int step=1;step<=64;step++){var next=p.go.transform.TransformPoint(BezierBoardwalk.Point(keys[i],keys[i+1],step/64f)+Vector3.up*.3f);DrawBezierScreenLine(last,next,new Color(.15f,.85f,1));last=next;}
  }
  if(bezierKey>=0&&bezierKey<keys.Count){
   var key=keys[bezierKey];var center=p.go.transform.TransformPoint(key.position+Vector3.up*.3f);
   for(int h=1;h<=2;h++){var handle=p.go.transform.TransformPoint(BezierHandleLocal(key,h)+Vector3.up*.3f);DrawBezierScreenLine(center,handle,new Color(1,.75f,.3f));DrawBezierDot(handle,bezierHandle==h?Color.white:new Color(1,.75f,.3f),bezierHandle==h?6:4,h==1?global::Seaside.LocalizedText.Get("cbae0a62c27c1708"):global::Seaside.LocalizedText.Get("f64ec5277e7999fc"));}
   DrawBezierScreenLine(center,center+Vector3.right*.8f,new Color(1,.25f,.2f));DrawBezierScreenLine(center,center+Vector3.forward*.8f,new Color(.2f,.45f,1));
  }
  for(int i=0;i<keys.Count;i++)DrawBezierDot(p.go.transform.TransformPoint(keys[i].position+Vector3.up*.3f),keys[i].binding!=null&&keys[i].binding.active?NearestAnchorColor:i==bezierKey?new Color(1,.75f,.15f):new Color(.15f,.85f,1),i==bezierKey?8:6,"K"+(i+1),KeyAnchorId(p,i));
  DrawBezierBranchAnchors(p);
  int houseNumber=0;foreach(var house in objects)if(house.data.kind==31)DrawBezierDot(EntranceAnchor(house),new Color(.4f,1,.65f),4,global::Seaside.LocalizedText.Get("645965b93f976fdd")+(++houseNumber),EntranceAnchorId(house));
 }
 bool SelectOtherBezierGizmo(Vector2 mouse){
  Placed candidate=null;int index=-1;float nearest=12*UIScale;
  foreach(var p in objects)if(p!=selected&&p.data.kind==4&&p.data.bezierKeys!=null)for(int i=0;i<p.data.bezierKeys.Count;i++){
   var screen=cam.WorldToScreenPoint(p.go.transform.TransformPoint(p.data.bezierKeys[i].position+Vector3.up*.3f));float distance=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&distance<nearest){nearest=distance;candidate=p;index=i;}
  }
  if(candidate==null)return false;SelectItemNode(candidate);bezierSelection=candidate.data.uid;bezierKey=index;bezierHandle=0;return true;
 }
}
}
