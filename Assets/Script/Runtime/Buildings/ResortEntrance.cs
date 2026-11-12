using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector3 EntranceAnchor(Placed entry)=>entry.go.transform.TransformPoint(new Vector3(0,.025f,-1.2f));
 void DrawEntrancePlacementAnchor(){
  if(walkMode){if(!walkEmptyHand&&WalkKind==31&&walkGhost&&walkGhost.activeInHierarchy)DrawBezierDot(walkGhost.transform.TransformPoint(new Vector3(0,.025f,-1.2f)),new Color(.4f,1,.65f),7,global::Seaside.LocalizedText.Get("3956da52c63daec1"));return;}
  if(preview&&tool==31&&preview.activeInHierarchy)DrawBezierDot(preview.transform.TransformPoint(new Vector3(0,.025f,-1.2f)),new Color(.4f,1,.65f),7,global::Seaside.LocalizedText.Get("3956da52c63daec1"));
  else if(selected!=null&&selected.data.kind==31)DrawBezierDot(EntranceAnchor(selected),new Color(.4f,1,.65f),7,global::Seaside.LocalizedText.Get("3956da52c63daec1"));
 }
}
}
