using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 int bezierKey,bezierHandle;Vector2 bezierScroll;string bezierSelection;
 Vector2 selectedInspectorScroll;
 string slideCurveEditor;
 bool CanEditCurve=>!positionEditing&&selected!=null&&(selected.data.generator==BezierStairs.Generator||selected.data.kind==4||selected.data.kind==2&&slideCurveEditor==selected.data.uid);
 class SliderAnchor {public float value;public string label;public bool nearest;public BezierAnchorBinding reference;public SliderAnchor(float v,string text,bool highlighted=false,BezierAnchorBinding link=null){value=v;label=text;nearest=highlighted;reference=link;}}
 void RebuildBezier(Placed p){
  var curve=p.go.GetComponent<ItemCurveController>()??p.go.AddComponent<ItemCurveController>();curve.Bind(p.data);curve.Rebuild();
  if(p.data.kind==2)InitializeFloors(p);else if(p.data.kind==4)InitializeBoardwalk(p);
 }
 void EnsureBezierKeys(Placed p){
  if(p.data.kind==2){EnsureSlideCurve(p.data);return;}
  if(p.data.bezierKeys==null||p.data.bezierKeys.Count<2){p.data.bezierKeys=BezierBoardwalk.Default(p.data.boardwalkLength>0?p.data.boardwalkLength:6);RebuildBezier(p);}
 }
 bool DrawBezierInspector(float x){
  if(preview||!CanEditCurve)return false;
  var p=selected;EnsureBezierKeys(p);
  if(bezierSelection!=p.data.uid){bezierSelection=p.data.uid;bezierKey=0;bezierHandle=0;bezierScroll=Vector2.zero;}
  var keys=p.data.bezierKeys;bezierKey=Mathf.Clamp(bezierKey,0,keys.Count-1);
  float available=Mathf.Max(160,Screen.height/UIScale-300);
  bezierScroll=GUI.BeginScrollView(new Rect(x,235,205,available),bezierScroll,new Rect(0,0,185,stairAiTarget==p.data.uid?1850:1450));
  GUI.Label(new Rect(0,0,185,25),global::Seaside.LocalizedText.Get("35597dd260a8477c")+keys.Count+global::Seaside.LocalizedText.Get("e155cf3333ed6496"),small);
  float top=p.data.kind==2?112:32;
  if(p.data.kind==2&&GUI.Button(new Rect(0,29,185,32),global::Seaside.LocalizedText.Get("613526a209a4e6b6"),button)){slideCurveEditor=null;StopBezierGizmoDrag();GUI.EndScrollView();return true;}
  if(p.data.generator==BezierStairs.Generator)DrawStairCurveAi(p,ref top);
  int next=GUI.SelectionGrid(new Rect(0,top,185,Mathf.Ceil(keys.Count/4f)*30),bezierKey,KeyLabels(keys.Count),4,button);if(next!=bezierKey){bezierKey=next;bezierHandle=0;}
  float y=top+10+Mathf.Ceil(keys.Count/4f)*30;
  if(GUI.Button(new Rect(0,y,90,32),global::Seaside.LocalizedText.Get("8eecddb10a7ad58a"),button)&&keys.Count<32){Remember();InsertBezierKey(p);keys=p.data.bezierKeys;}
  if(GUI.Button(new Rect(96,y,89,32),global::Seaside.LocalizedText.Get("06cbd1b8eb3c8f84"),button)&&keys.Count>2){Remember();if(bezierKey==0)p.data.branchParent=null;if(bezierKey==keys.Count-1)p.data.branchEndEntrance=null;keys.RemoveAt(bezierKey);bezierKey=Mathf.Min(bezierKey,keys.Count-1);RebuildBezier(p);}
  y+=43;bezierHandle=GUI.SelectionGrid(new Rect(0,y,185,32),bezierHandle,new[]{global::Seaside.LocalizedText.Get("1fb4d574da92f1c1"),global::Seaside.LocalizedText.Get("cbae0a62c27c1708"),global::Seaside.LocalizedText.Get("f64ec5277e7999fc")},3,button);y+=45;
  var key=keys[bezierKey];Vector3 local=key.position+(bezierHandle==1?key.inTangent:bezierHandle==2?key.outTangent:Vector3.zero);Vector3 point=p.go.transform.TransformPoint(local),newPoint=point;
  DrawKeyBindingStatus(key,y);if(bezierHandle==0)DrawFollowAnchorButton(p,key,y);y+=43;
  for(int axis=0;axis<3;axis++){
   int a=axis==0?0:axis==1?2:1;string name=a==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):a==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed");
   GUI.Label(new Rect(0,y,185,24),name+"  "+point[a].ToString("F3")+" m",small);
   var anchors=BezierAnchors(p,a);if(a==1)AddPointSurfaceAnchors(point,anchors);
   newPoint[a]=FineSlider(new Rect(0,y+29,185,20),point[a],a==1?-.1f:-250,a==1?100:250,false,anchors,"key:"+bezierKey+":"+bezierHandle+":"+a);
   if(bezierHandle==0){
    if(clickedSliderAnchor!=null)RecordKeyAnchorClick(p,key,a,clickedSliderAnchor);
    else if(sliderPositionChanged||Mathf.Abs(newPoint[a]-point[a])>.00001f){BeginParameterChange();ReleaseKeyBinding(key);}
   }
   y+=80;
  }
  if((newPoint-point).sqrMagnitude>.00000001f){BeginParameterChange();PrepareBezierAnchorGrowth(p,bezierKey);var pos=p.go.transform.InverseTransformPoint(newPoint);if(bezierHandle==0){if(bezierKey==0)p.data.branchParent=null;if(bezierKey==keys.Count-1)p.data.branchEndEntrance=null;key.position=pos;}else if(bezierHandle==1)key.inTangent=pos-key.position;else key.outTangent=pos-key.position;RebuildBezier(p);}
  if(bezierHandle==0)CommitKeyAnchorBinding(p,key);
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("60316030b9a4d57c"),button)){Remember();var before=keys[Mathf.Max(0,bezierKey-1)].position;var after=keys[Mathf.Min(keys.Count-1,bezierKey+1)].position;var tangent=(after-before)/(bezierKey==0||bezierKey==keys.Count-1?3:6);key.inTangent=-tangent;key.outTangent=tangent;RebuildBezier(p);}y+=42;
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("e447f9198b71a1dc"),button)){Placed nearest=null;float distance=float.MaxValue;foreach(var house in objects)if(house.data.kind==31){float d=(EntranceAnchor(house)-point).sqrMagnitude;if(d<distance){distance=d;nearest=house;}}if(nearest!=null){Remember();ReleaseKeyBinding(key);var entrance=EntranceAnchor(nearest);entrance.y-=.27f*p.data.scale;key.position=p.go.transform.InverseTransformPoint(entrance);RebuildBezier(p);}}y+=47;
  var curve=p.go.GetComponent<ItemCurveController>();IEditableItemCurve editableCurve=curve;float currentWidth=editableCurve.Width;GUI.Label(new Rect(0,y,185,24),(p.data.kind==2?global::Seaside.LocalizedText.Get("8df5f00739f87fdd"):p.data.generator==BezierStairs.Generator?global::Seaside.LocalizedText.Get("94a8e92a2b190c06"):global::Seaside.LocalizedText.Get("02c42873d00f5e37"))+currentWidth.ToString("F2")+" m",small);float width=FineSlider(new Rect(0,y+29,185,20),currentWidth,.6f,12,false,null,"pathWidth");if(Mathf.Abs(width-currentWidth)>.0001f){BeginParameterChange();editableCurve.Width=width;if(p.data.kind==2)InitializeFloors(p);else if(p.data.kind==4)InitializeBoardwalk(p);}y+=80;
  GUI.Label(new Rect(0,y,185,70),global::Seaside.LocalizedText.Get("f1e46722ba6cb351"),small);
  DrawItemHorizontalPosition(p,0,y+80);
  GUI.Label(new Rect(0,y+240,185,24),global::Seaside.LocalizedText.Get("11015c43ceea331b")+p.data.position.y.ToString("F3")+" m",small);
  float bodyHeight=FineSlider(new Rect(0,y+270,185,20),p.data.position.y,-.1f,100,true,null,"bodyHeight");
  float bodyAngle=Mathf.Repeat(p.data.rotation,360);GUI.Label(new Rect(0,y+320,185,24),global::Seaside.LocalizedText.Get("8972babbab45f003")+bodyAngle.ToString("F2")+"°",small);
  float bodyTurn=FineSlider(new Rect(0,y+350,185,20),bodyAngle,0,360,false,null,"bodyAngle");
  if(Mathf.Abs(bodyHeight-p.data.position.y)>.00001f||Mathf.Abs(bodyTurn-bodyAngle)>.00001f){BeginParameterChange();ReleaseCurveBindings(p);p.data.position=new Vector3(p.data.position.x,bodyHeight,p.data.position.z);p.data.rotation+=bodyTurn-bodyAngle;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));InitializeFloors(p);}
  if(GUI.Button(new Rect(0,y+400,88,34),global::Seaside.LocalizedText.Get("b3fa06b3b464a867"),button))BeginCopyOrMove(true);DrawPositionEditButton(new Rect(95,y+400,88,34));
  GUI.EndScrollView();return true;
 }
 static string[] KeyLabels(int n){var labels=new string[n];for(int i=0;i<n;i++)labels[i]="K"+(i+1);return labels;}
 List<SliderAnchor> BezierAnchors(Placed p,int axis){
  RefreshNearestBezierAnchor();var result=new List<SliderAnchor>();int index=0;foreach(var other in objects)if(other.data.kind==31){var entry=EntranceAnchor(other);if(axis==1)entry.y-=.27f*p.data.scale;result.Add(new SliderAnchor(entry[axis],global::Seaside.LocalizedText.Get("693943a928a703bd")+(++index),nearestBezierAnchor==EntranceAnchorId(other),new BezierAnchorBinding{target=other.data.uid,type="entrance",label=global::Seaside.LocalizedText.Get("693943a928a703bd")+index}));}
  int pathIndex=0;foreach(var path in objects)if(path!=p&&path.data.kind==4&&path.data.bezierKeys!=null){pathIndex++;for(int i=0;i<path.data.bezierKeys.Count;i++)result.Add(new SliderAnchor(path.go.transform.TransformPoint(path.data.bezierKeys[i].position)[axis],global::Seaside.LocalizedText.Get("33e6fbf9dac4fffe")+pathIndex+" · Key "+(i+1),nearestBezierAnchor==KeyAnchorId(path,i),new BezierAnchorBinding{target=path.data.uid,type="key",keyId=KeyUid(path.data.bezierKeys[i]),label=global::Seaside.LocalizedText.Get("33e6fbf9dac4fffe")+pathIndex+" · Key "+(i+1)}));foreach(var anchor in BezierBranchAnchors(path)){var target=anchor.surface;if(axis==1)target.y-=.27f*p.data.scale;result.Add(new SliderAnchor(target[axis],global::Seaside.LocalizedText.Get("33e6fbf9dac4fffe")+pathIndex+global::Seaside.LocalizedText.Get("5662e248dccad0d0"),nearestBezierAnchor==EdgeAnchorId(path,anchor),EdgeReference(path,anchor)));}}
  return result;
 }
 List<SliderAnchor> PositionAnchors(int axis){
  var result=new List<SliderAnchor>();int houseIndex=0;
  foreach(var p in objects){
   if(p!=selected&&p.data.kind==31)result.Add(new SliderAnchor(EntranceAnchor(p)[axis],global::Seaside.LocalizedText.Get("693943a928a703bd")+(++houseIndex)));
   if(p!=selected&&p.data.kind==4&&p.data.bezierKeys!=null)for(int i=0;i<p.data.bezierKeys.Count;i++)result.Add(new SliderAnchor(p.go.transform.TransformPoint(p.data.bezierKeys[i].position)[axis],global::Seaside.LocalizedText.Get("2bdf113aaa503baa")+(i+1)));
  }
  return result;
 }
 void DrawItemHorizontalPosition(Placed item,float x,float startY=770){
  if(selectedBlock!=null||IsContainer(item.data))return;
  var position=item.data.position;
  GUI.Label(new Rect(x,startY,185,24),global::Seaside.LocalizedText.Get("d026394347381a85")+position.x.ToString("F3")+" m",small);
  float nextX=FineSlider(new Rect(x,startY+30,185,20),position.x,-250,250,false,PositionAnchors(0),"itemX");
  GUI.Label(new Rect(x,startY+80,185,24),global::Seaside.LocalizedText.Get("a9797d5673c9d9bf")+position.z.ToString("F3")+" m",small);
  float nextZ=FineSlider(new Rect(x,startY+110,185,20),position.z,-250,250,false,PositionAnchors(2),"itemZ");
  if(Mathf.Abs(nextX-position.x)>.00001f||Mathf.Abs(nextZ-position.z)>.00001f){BeginParameterChange();ReleaseCurveBindings(item);item.data.position=new Vector3(nextX,position.y,nextZ);item.go.transform.position=item.data.position;InitializeFloors(item);}
 }
 void AddPointSurfaceAnchors(Vector3 point,List<SliderAnchor> anchors){foreach(var hit in Physics.RaycastAll(new Vector3(point.x,101,point.z),Vector3.down,102,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){if(hit.normal.y<.6f||hit.transform.IsChildOf(selected.go.transform)||hit.transform.GetComponentInParent<PlacementPreview>())continue;var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;anchors.Add(new SliderAnchor(hit.point.y-.27f*selected.data.scale,global::Seaside.LocalizedText.Get("d17b08f27c3293ac")));}}
 void InsertBezierKey(Placed p){
  var keys=p.data.bezierKeys;
  if(bezierKey==keys.Count-1){p.data.branchEndEntrance=null;var a=keys[bezierKey];Vector3 direction=a.outTangent.sqrMagnitude>.001f?a.outTangent:Vector3.forward;keys.Add(new BezierKey(a.position+direction*3,direction));bezierKey++;}
  else{
   var a=keys[bezierKey];var b=keys[bezierKey+1];var q0=(a.position+a.position+a.outTangent)/2;var q1=(a.position+a.outTangent+b.position+b.inTangent)/2;var q2=(b.position+b.inTangent+b.position)/2;var r0=(q0+q1)/2;var r1=(q1+q2)/2;var middle=(r0+r1)/2;
   a.outTangent=q0-a.position;b.inTangent=q2-b.position;keys.Insert(++bezierKey,new BezierKey(middle,Vector3.zero){inTangent=r0-middle,outTangent=r1-middle});
  }
  bezierHandle=0;RebuildBezier(p);
 }
 void DrawBezierWorldKeys(){DrawBezierGizmos();}
 void DrawBezierScreenLine(Vector3 worldA,Vector3 worldB,Color color){var a=cam.WorldToScreenPoint(worldA);var b=cam.WorldToScreenPoint(worldB);if(a.z<=0||b.z<=0)return;Vector2 start=new Vector2(a.x,Screen.height-a.y)/UIScale,end=new Vector2(b.x,Screen.height-b.y)/UIScale;var delta=end-start;var matrix=GUI.matrix;var previous=GUI.color;GUI.color=color;GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(start.x,start.y,0),Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg),Vector3.one);GUI.DrawTexture(new Rect(0,-.75f,delta.magnitude,1.5f),Texture2D.whiteTexture);GUI.matrix=matrix;GUI.color=previous;}
 bool PickBezierKey(Vector2 position){if(!HitBezierGizmo(position,out int index,out int handle))return false;bezierKey=index;bezierHandle=handle;return true;}
}
}
