using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void CreateDemoBoardwalks(){
  var main=new Item{kind=4,uid="demo-boardwalk-main",bezierKeys=BezierBoardwalk.Default(54)};
  Add(4,new Vector3(0,1.1f,-9),0,1,null,null,main);
  for(int i=0;i<3;i++)for(int side=-1;side<=1;side+=2){
   float z=DemoRowZ(i);var branch=DemoBranchDefinition(main.uid,z,side);branch.branchT=(z+36)/54;
   Add(4,new Vector3(side*1.42f,1.1f,z),side*90,1,null,null,branch);
  }
 }
 Item DemoBranchDefinition(string main,float z,int side)=>new Item{kind=4,branchParent=main,branchSegment=0,branchT=(z+18)/36,branchSide=side,bezierKeys=new List<BezierKey>{new BezierKey(Vector3.zero,Vector3.forward*(6.08f/3)),new BezierKey(Vector3.forward*6.08f,Vector3.forward*(6.08f/3))}};
 bool OriginalDemoSegment(Placed p){
  if(p.data.kind!=4||Mathf.Abs(p.data.scale-1)>.001f||Mathf.Abs(p.data.pathWidth-3)>.001f||!string.IsNullOrEmpty(p.data.branchParent))return false;
  var keys=p.data.bezierKeys;if(keys==null||keys.Count==0)return p.data.boardwalkLength==0||Mathf.Abs(p.data.boardwalkLength-6)<.001f;
  if(keys.Count!=2)return false;var expected=BezierBoardwalk.Default();for(int i=0;i<2;i++)if((keys[i].position-expected[i].position).sqrMagnitude>.000001f||(keys[i].inTangent-expected[i].inTangent).sqrMagnitude>.000001f||(keys[i].outTangent-expected[i].outTangent).sqrMagnitude>.000001f)return false;
  return true;
 }
 void UpgradeDemoBoardwalks(){
  // Only migrate the untouched six stock trunk pieces; edited paths keep their geometry.
  var trunk=new List<Placed>();for(int i=0;i<6;i++){
   Placed match=null;var position=new Vector3(0,1.1f,15-i*6);
   foreach(var p in objects)if(OriginalDemoSegment(p)&&(p.data.position-position).sqrMagnitude<.000001f&&Mathf.Abs(Mathf.DeltaAngle(p.data.rotation,0))<.001f){match=p;break;}
   if(match==null)return;trunk.Add(match);
  }
  var main=trunk[0];string selectedId=selected?.data.uid;
  foreach(var p in objects){var old=trunk.Find(t=>t.data.uid==p.data.branchParent);if(old!=null){p.data.branchParent=main.data.uid;p.data.branchT=(old.data.position.z-3+6*p.data.branchT+18)/36;p.data.branchSegment=0;}}
  main.data.position=new Vector3(0,1.1f,0);main.data.bezierKeys=BezierBoardwalk.Default(36);main.data.boardwalkLength=0;main.go.transform.position=main.data.position;RebuildBezier(main);
  foreach(var p in trunk)if(p!=main){if(selectedId==p.data.uid)selected=main;objects.Remove(p);p.go.SetActive(false);Destroy(p.go);}
  for(int i=0;i<3;i++)for(int side=-1;side<=1;side+=2){
   float z=7-i*11;var position=new Vector3(side*4.5f,1.1f,z);
   foreach(var p in objects)if(OriginalDemoSegment(p)&&(p.data.position-position).sqrMagnitude<.000001f&&Mathf.Abs(Mathf.DeltaAngle(p.data.rotation,90))<.001f){
    var definition=DemoBranchDefinition(main.data.uid,z,side);p.data.bezierKeys=definition.bezierKeys;p.data.branchParent=definition.branchParent;p.data.branchSegment=0;p.data.branchT=definition.branchT;p.data.branchSide=side;p.data.position=new Vector3(side*1.42f,1.1f,z);p.data.rotation=side*90;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));RebuildBezier(p);break;
   }
  }
  ConfigureDefaultConnections();
 }
}
}
