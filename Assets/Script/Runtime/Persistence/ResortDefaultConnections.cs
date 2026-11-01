using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static float DefaultEntranceRotation(Item house)=>ResortContentLibrary.Current.Get(ResortContentLibrary.Current.PresetFor(house)).entranceRotation;
 void UpgradeDefaultEntrance(Placed house){
  Vector3 oldPosition=(house.data.preset==LagoonPalace.Key?new Vector3(0,.235f,-12.2f):new Vector3(3.2f,.235f,-5.2f))+house.data.baseFloorOffset;
  foreach(var entry in objects)if(entry.data.kind==31&&entry.data.owner==house.data.uid){
   var local=house.go.transform.InverseTransformPoint(entry.data.position);
   if((local-oldPosition).sqrMagnitude<.00001f&&Mathf.Abs(Mathf.DeltaAngle(entry.data.rotation,house.data.rotation))<.01f)SetEntrancePose(house,entry,DefaultEntrancePosition(house.data),DefaultEntranceRotation(house.data));
  }
 }
 void SetEntrancePose(Placed house,Placed entry,Vector3 local,float angle){entry.data.position=house.go.transform.TransformPoint(local);entry.data.rotation=house.data.rotation+angle;entry.go.transform.SetPositionAndRotation(entry.data.position,Quaternion.Euler(0,entry.data.rotation,0));}
 void ConfigureDefaultConnections(){
  var trunk=FindItem("demo-boardwalk-main");bool wideTrunk=trunk!=null&&Mathf.Abs(trunk.data.position.z+9)<.001f;
  foreach(var house in new List<Placed>(objects)){
   if(house.data.kind!=0||house.data.demoEntranceConnected||!string.IsNullOrEmpty(house.data.preset))continue;
   int side=house.data.position.x<0?-1:1;
   if(Mathf.Abs(house.data.position.x-side*11)>.001f||Mathf.Abs(house.data.position.y-1.1f)>.001f||Mathf.Abs(Mathf.DeltaAngle(house.data.rotation,side*15))>.001f)continue;
   int row=Mathf.RoundToInt((7-house.data.position.z)/17);bool wide=wideTrunk&&row>=0&&row<3&&Mathf.Abs(house.data.position.z-DemoRowZ(row))<.001f;if(!wide){row=Mathf.RoundToInt((7-house.data.position.z)/11);if(row<0||row>2||Mathf.Abs(house.data.position.z-(7-row*11))>.001f)continue;}
   Placed entry=null,branch=null;
   foreach(var p in objects){
    if(p.data.kind==31&&p.data.owner==house.data.uid)entry=p;
    if(p.data.kind==4&&!string.IsNullOrEmpty(p.data.branchParent)&&p.data.branchSide==side&&Mathf.Abs(p.data.branchT-(house.data.position.z+(wide?36:18))/(wide?54:36))<.001f)branch=p;
   }
   if(entry==null||branch==null)continue;var main=FindItem(branch.data.branchParent);if(main==null)continue;
   // Only relocate the generated entrance, leaving hand-placed entrances alone.
   var localEntry=house.go.transform.InverseTransformPoint(entry.data.position);
   if((localEntry-DefaultEntrancePosition(house.data)).sqrMagnitude>.0001f)continue;
   int localSide=house.go.transform.InverseTransformDirection(Vector3.right*-side).x>=0?1:-1;
   SetEntrancePose(house,entry,new Vector3(localSide*5.7f,.235f,0)+house.data.baseFloorOffset,-localSide*90);
   var target=EntranceAnchor(entry);bool found=false;BranchAnchor chosen=new BranchAnchor();float best=float.PositiveInfinity;
   foreach(var anchor in BezierBranchAnchors(main))if(anchor.side==side){float d=(anchor.surface-target).sqrMagnitude;if(d<best){best=d;chosen=anchor;found=true;}}
   if(!found)continue;
   branch.data.branchSegment=chosen.segment;branch.data.branchT=chosen.t;branch.data.branchSide=chosen.side;branch.data.branchEndEntrance=entry.data.uid;
   var start=branch.go.transform.InverseTransformPoint(chosen.surface)-Vector3.up*.27f;
   var end=branch.go.transform.InverseTransformPoint(target)-Vector3.up*.27f;float length=Vector3.Distance(chosen.surface,target)/3;
   var outgoing=branch.go.transform.InverseTransformVector(chosen.direction*length);
   var incoming=branch.go.transform.InverseTransformVector(-entry.go.transform.forward*length);
   branch.data.bezierKeys=new List<BezierKey>{new BezierKey(start,outgoing),new BezierKey(end,-incoming){inTangent=incoming}};
   RebuildBezier(branch);house.data.demoEntranceConnected=true;
  }
  RefreshBezierBranches();
 }
}
}
