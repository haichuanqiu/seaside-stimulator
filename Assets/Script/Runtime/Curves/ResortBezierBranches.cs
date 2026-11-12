using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 struct BranchAnchor {public int segment,side,slot;public float t;public Vector3 surface,direction;}
 BranchAnchor BezierEdgeAnchor(Placed p,int segment,float t,int side){
  var keys=p.data.bezierKeys;segment=Mathf.Clamp(segment,0,keys.Count-2);
  var point=BezierBoardwalk.Point(keys[segment],keys[segment+1],t);
  var tangent=BezierBoardwalk.Point(keys[segment],keys[segment+1],Mathf.Min(1,t+.001f))-BezierBoardwalk.Point(keys[segment],keys[segment+1],Mathf.Max(0,t-.001f));tangent.y=0;if(tangent.sqrMagnitude<.000001f)tangent=Vector3.forward;
  var outward=Vector3.Cross(Vector3.up,tangent.normalized)*side;
  return new BranchAnchor{segment=segment,t=t,side=side,surface=p.go.transform.TransformPoint(point+outward*p.data.pathWidth/2+Vector3.up*.27f),direction=p.go.transform.TransformDirection(outward).normalized};
 }
 List<BranchAnchor> BezierBranchAnchors(Placed p){
  var result=new List<BranchAnchor>();if(p.data.kind!=4||p.data.bezierKeys==null||p.data.bezierKeys.Count<2)return result;
  float spacing=Mathf.Max(2,p.data.pathWidth*p.data.scale);float remaining=spacing*Mathf.Clamp01(p.data.anchorPhase);
  bool reverse=p.data.anchorsFromEnd;
  for(int part=0;part<p.data.bezierKeys.Count-1;part++){
   int segment=reverse?p.data.bezierKeys.Count-2-part:part;
   var a=p.data.bezierKeys[segment];var b=p.data.bezierKeys[segment+1];float estimate=(a.outTangent.magnitude+b.inTangent.magnitude+Vector3.Distance(a.position+a.outTangent,b.position+b.inTangent))*p.data.scale;
   int samples=Mathf.Clamp(Mathf.CeilToInt(estimate/.2f),16,1024);var previous=p.go.transform.TransformPoint(BezierBoardwalk.Point(a,b,reverse?1:0));
   for(int i=1;i<=samples;i++){
    float nextT=reverse?1-i/(float)samples:i/(float)samples;
    var next=p.go.transform.TransformPoint(BezierBoardwalk.Point(a,b,nextT));float length=Vector3.Distance(previous,next),consumed=0;
    while(length-consumed>=remaining&&result.Count<256){consumed+=remaining;float progress=(i-1+consumed/Mathf.Max(length,.00001f))/samples;float t=reverse?1-progress:progress;int slot=result.Count/2;var left=BezierEdgeAnchor(p,segment,t,-1);var right=BezierEdgeAnchor(p,segment,t,1);left.slot=right.slot=slot;result.Add(left);result.Add(right);remaining=spacing;}
    remaining-=length-consumed;previous=next;
   }
  }
  return result;
 }
 void PrepareBezierAnchorGrowth(Placed path,int keyIndex){
  if(path.data.kind!=4)return;
  var keys=path.data.bezierKeys;if(keys==null||keys.Count<2||(keyIndex!=0&&keyIndex!=keys.Count-1))return;
  bool reverse=keyIndex==0;if(path.data.anchorsFromEnd==reverse)return;
  UpgradeLegacyBranchBindings();var oldAnchors=BezierBranchAnchors(path);
  // Preserve the current anchor lattice when changing which endpoint supplies the origin.
  float length=0;
  for(int segment=0;segment<keys.Count-1;segment++){
   var a=keys[segment];var b=keys[segment+1];float estimate=(a.outTangent.magnitude+b.inTangent.magnitude+Vector3.Distance(a.position+a.outTangent,b.position+b.inTangent))*path.data.scale;
   int samples=Mathf.Clamp(Mathf.CeilToInt(estimate/.2f),16,1024);var previous=path.go.transform.TransformPoint(BezierBoardwalk.Point(a,b,0));
   for(int i=1;i<=samples;i++){var next=path.go.transform.TransformPoint(BezierBoardwalk.Point(a,b,i/(float)samples));length+=Vector3.Distance(previous,next);previous=next;}
  }
  float spacing=Mathf.Max(2,path.data.pathWidth*path.data.scale);float offset=spacing*Mathf.Clamp01(path.data.anchorPhase);
  path.data.anchorPhase=length>=offset?Mathf.Clamp01((length-offset-Mathf.Floor((length-offset)/spacing)*spacing)/spacing):.5f;
  path.data.anchorsFromEnd=reverse;
  RemapEdgeBindings(path,oldAnchors,BezierBranchAnchors(path));
 }
 void DrawBezierBranchAnchors(Placed p,bool active=true){foreach(var anchor in BezierBranchAnchors(p))DrawBezierDot(anchor.surface+Vector3.up*.012f,active?new Color(.6f,1,.4f):new Color(.5f,.75f,.5f,.65f),active?4:3,"＋",EdgeAnchorId(p,anchor));}
 bool TryCreateBezierBranch(Vector2 mouse){
  if(selected==null||selected.data.kind!=4||selected.data.bezierKeys==null||selected.data.bezierKeys.Count<2)return false;
  bool found=false;var chosen=new BranchAnchor();float nearest=11*UIScale;Placed parent=null;
  foreach(var path in objects)if(path.data.kind==4)foreach(var anchor in BezierBranchAnchors(path)){var screen=cam.WorldToScreenPoint(anchor.surface+Vector3.up*.012f);float distance=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&distance<nearest){nearest=distance;chosen=anchor;found=true;parent=path;}}
  if(!found)return false;
  Remember();float size=parent.data.scale;var root=chosen.surface-Vector3.up*(.27f*size);
  var keys=new List<BezierKey>{new BezierKey(Vector3.zero,Vector3.forward*2),new BezierKey(Vector3.forward*6,Vector3.forward*2)};
  var data=new Item{kind=4,bezierKeys=keys,pathWidth=parent.data.pathWidth,branchParent=parent.data.uid,branchSegment=chosen.segment,branchT=chosen.t,branchSide=chosen.side};
  Add(4,root,Mathf.Atan2(chosen.direction.x,chosen.direction.z)*Mathf.Rad2Deg,size,null,null,data);
  var child=FindItem(data.uid);FinishPlacement(child);bezierSelection=data.uid;bezierKey=1;bezierHandle=0;browseCatalog=true;
  message=global::Seaside.LocalizedText.Get("1b4bed6f3b391852");return true;
 }
 void RefreshBezierBranches(){var visited=new HashSet<string>();foreach(var p in objects)if(p.data.kind==4)RefreshBezierBranch(p,visited);}
 void RefreshBezierBranch(Placed child,HashSet<string> visited){
  if(!visited.Add(child.data.uid)||child.data.bezierKeys==null||child.data.bezierKeys.Count<2)return;
  bool changed=false;
  if(!string.IsNullOrEmpty(child.data.branchParent)){
   var parent=FindItem(child.data.branchParent);
   if(parent==null||parent.data.bezierKeys==null||parent.data.bezierKeys.Count<2)child.data.branchParent=null;
   else{
    RefreshBezierBranch(parent,visited);
    var anchor=BezierEdgeAnchor(parent,child.data.branchSegment,child.data.branchT,child.data.branchSide);
    var start=child.go.transform.InverseTransformPoint(anchor.surface)-Vector3.up*.27f;
    if((start-child.data.bezierKeys[0].position).sqrMagnitude>.000001f){child.data.bezierKeys[0].position=start;changed=true;}
   }
  }
  if(!string.IsNullOrEmpty(child.data.branchEndEntrance)){
   var entrance=FindItem(child.data.branchEndEntrance);
   if(entrance==null||entrance.data.kind!=31)child.data.branchEndEntrance=null;
   else{int last=child.data.bezierKeys.Count-1;var end=child.go.transform.InverseTransformPoint(EntranceAnchor(entrance))-Vector3.up*.27f;if((end-child.data.bezierKeys[last].position).sqrMagnitude>.000001f){child.data.bezierKeys[last].position=end;changed=true;}}
  }
  if(changed)RebuildBezier(child);
 }
}
}
