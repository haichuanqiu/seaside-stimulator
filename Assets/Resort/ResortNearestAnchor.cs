using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static readonly Color NearestAnchorColor=new Color(.76f,.3f,1);
 string nearestBezierAnchor;
 static string KeyAnchorId(Placed p,int index)=>p.data.uid+":key:"+index;
 static string EdgeAnchorId(Placed p,BranchAnchor a)=>p.data.uid+":edgeSlot:"+a.slot+":"+a.side;
 static string EntranceAnchorId(Placed p)=>p.data.uid+":entrance";
 void RefreshNearestBezierAnchor(){
  nearestBezierAnchor=null;
  if(selected==null||!IsBezierKind(selected.data.kind)||selected.data.bezierKeys==null)return;
  var keys=selected.data.bezierKeys;if(keys.Count<2||(bezierKey!=0&&bezierKey!=keys.Count-1))return;
  Vector3 origin=selected.go.transform.TransformPoint(keys[bezierKey].position+Vector3.up*.27f);float best=float.PositiveInfinity;
  foreach(var p in objects){
   if(p.data.kind==31)ConsiderBezierAnchor(EntranceAnchorId(p),EntranceAnchor(p),origin,ref best);
   if(p==selected||p.data.kind!=4||p.data.bezierKeys==null)continue;
   for(int i=0;i<p.data.bezierKeys.Count;i++)ConsiderBezierAnchor(KeyAnchorId(p,i),p.go.transform.TransformPoint(p.data.bezierKeys[i].position+Vector3.up*.27f),origin,ref best);
   foreach(var edge in BezierBranchAnchors(p))ConsiderBezierAnchor(EdgeAnchorId(p,edge),edge.surface,origin,ref best);
  }
 }
 void ConsiderBezierAnchor(string id,Vector3 position,Vector3 origin,ref float best){float distance=(position-origin).sqrMagnitude;if(distance<best){best=distance;nearestBezierAnchor=id;}}
}
}
