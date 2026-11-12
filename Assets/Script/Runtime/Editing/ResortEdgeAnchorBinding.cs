using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 BezierAnchorBinding EdgeReference(Placed target,BranchAnchor anchor)=>new BezierAnchorBinding{target=target.data.uid,type="edge",keyId=KeyUid(target.data.bezierKeys[anchor.segment]),index=anchor.segment,t=anchor.t,side=anchor.side,edgeSlotSet=true,edgeSlot=anchor.slot,label=global::Seaside.LocalizedText.Get("1347e0a6ddabd3a0")+(anchor.side<0?global::Seaside.LocalizedText.Get("e2e0c454e5d53186"):global::Seaside.LocalizedText.Get("14ab1f2bce0a8777"))+global::Seaside.LocalizedText.Get("dd6ce26daa11ddc7")};
 bool ResolveDisplayedEdge(Placed target,BezierAnchorBinding reference,out BranchAnchor anchor){
  anchor=new BranchAnchor();var anchors=BezierBranchAnchors(target);if(anchors.Count==0)return false;
  if(!reference.edgeSlotSet){
   int segment=target.data.bezierKeys.FindIndex(k=>KeyUid(k)==reference.keyId);if(segment<0)segment=Mathf.Clamp(reference.index,0,target.data.bezierKeys.Count-2);
   var old=BezierEdgeAnchor(target,segment,reference.t,reference.side);float best=float.PositiveInfinity;
   foreach(var candidate in anchors)if(candidate.side==reference.side){float d=(candidate.surface-old.surface).sqrMagnitude;if(d<best){best=d;anchor=candidate;}}
   reference.edgeSlotSet=true;reference.edgeSlot=anchor.slot;
  }
  int slot=Mathf.Clamp(reference.edgeSlot,0,anchors.Count/2-1);reference.edgeSlot=slot;
  anchor=anchors[slot*2+(reference.side>0?1:0)];return true;
 }
 void UpgradeLegacyBranchBindings(){
  foreach(var path in objects)if(path.data.kind==4&&path.data.bezierKeys!=null&&path.data.bezierKeys.Count>=2){
   var keys=path.data.bezierKeys;
   if(!string.IsNullOrEmpty(path.data.branchParent)){
    var target=FindItem(path.data.branchParent);
    if(target!=null&&target.data.bezierKeys!=null&&target.data.bezierKeys.Count>=2){
     var reference=new BezierAnchorBinding{target=target.data.uid,type="edge",index=path.data.branchSegment,t=path.data.branchT,side=path.data.branchSide,keyId=KeyUid(target.data.bezierKeys[Mathf.Clamp(path.data.branchSegment,0,target.data.bezierKeys.Count-2)])};
     if(ResolveDisplayedEdge(target,reference,out var anchor)){keys[0].binding=EdgeReference(target,anchor);keys[0].binding.active=true;}
    }
    path.data.branchParent=null;
   }
   if(!string.IsNullOrEmpty(path.data.branchEndEntrance)){
    keys[keys.Count-1].binding=new BezierAnchorBinding{active=true,target=path.data.branchEndEntrance,type="entrance",label=global::Seaside.LocalizedText.Get("a2273d2283d59931")};path.data.branchEndEntrance=null;
   }
  }
 }
 void RemapEdgeBindings(Placed target,List<BranchAnchor> oldAnchors,List<BranchAnchor> newAnchors){
  var done=new HashSet<BezierAnchorBinding>();
  foreach(var path in objects)if(path.data.kind==4&&path.data.bezierKeys!=null)foreach(var key in path.data.bezierKeys)RemapEdgeBinding(key.binding,target,oldAnchors,newAnchors,done);
  foreach(var pending in pendingKeyAnchors.Values){RemapEdgeBinding(pending.x,target,oldAnchors,newAnchors,done);RemapEdgeBinding(pending.z,target,oldAnchors,newAnchors,done);RemapEdgeBinding(pending.follow,target,oldAnchors,newAnchors,done);}
 }
 void RemapEdgeBinding(BezierAnchorBinding reference,Placed target,List<BranchAnchor> oldAnchors,List<BranchAnchor> newAnchors,HashSet<BezierAnchorBinding> done){
  if(reference==null||reference.target!=target.data.uid||reference.type!="edge"||!reference.edgeSlotSet||!done.Add(reference)||oldAnchors.Count==0||newAnchors.Count==0)return;
  var old=oldAnchors[Mathf.Clamp(reference.edgeSlot,0,oldAnchors.Count/2-1)*2+(reference.side>0?1:0)];float best=float.PositiveInfinity;
  foreach(var next in newAnchors)if(next.side==reference.side){float d=(next.surface-old.surface).sqrMagnitude;if(d<best){best=d;reference.edgeSlot=next.slot;}}
 }
}
}
