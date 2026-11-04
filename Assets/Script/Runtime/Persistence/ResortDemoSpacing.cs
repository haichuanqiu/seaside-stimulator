using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static float DemoRowZ(int row)=>-1-row*17;
 void UpgradeDemoSpacing(){
  var main=FindItem("demo-boardwalk-main");if(main==null||main.data.bezierKeys==null||main.data.bezierKeys.Count!=2)return;
  if((main.data.position-new Vector3(0,1.1f,0)).sqrMagnitude>.00001f||Mathf.Abs(main.data.rotation)>.001f||Mathf.Abs(main.data.scale-1)>.001f)return;
  var original=BezierBoardwalk.Default(36);for(int i=0;i<2;i++)if((main.data.bezierKeys[i].position-original[i].position).sqrMagnitude>.00001f||(main.data.bezierKeys[i].inTangent-original[i].inTangent).sqrMagnitude>.00001f||(main.data.bezierKeys[i].outTangent-original[i].outTangent).sqrMagnitude>.00001f||main.data.bezierKeys[i].binding!=null&&main.data.bezierKeys[i].binding.active)return;
  var houses=new List<Placed>();var entries=new List<Placed>();var branches=new List<Placed>();
  for(int row=0;row<3;row++)for(int side=-1;side<=1;side+=2){
   var old=new Vector3(side*11,1.1f,7-row*11);
   var house=objects.Find(p=>p.data.kind==0&&string.IsNullOrEmpty(p.data.preset)&&(p.data.position-old).sqrMagnitude<.00001f&&Mathf.Abs(Mathf.DeltaAngle(p.data.rotation,side*15))<.001f);
   if(house==null)return;var entry=objects.Find(p=>p.data.kind==31&&p.data.owner==house.data.uid);if(entry==null)return;
   var branch=objects.Find(p=>p.data.kind==4&&p.data.bezierKeys!=null&&p.data.bezierKeys.Count==2&&(p.data.branchEndEntrance==entry.data.uid||p.data.bezierKeys[1].binding!=null&&p.data.bezierKeys[1].binding.active&&p.data.bezierKeys[1].binding.target==entry.data.uid));
   if(branch==null)return;houses.Add(house);entries.Add(entry);branches.Add(branch);
  }
  SyncOwnedTransforms();var oldAnchors=BezierBranchAnchors(main);var wide=BezierBoardwalk.Default(62);
  for(int i=0;i<2;i++){var key=main.data.bezierKeys[i];key.position=wide[i].position;key.inTangent=wide[i].inTangent;key.outTangent=wide[i].outTangent;}
  main.data.position=new Vector3(0,1.1f,-13);main.go.transform.position=main.data.position;RebuildBezier(main);RemapEdgeBindings(main,oldAnchors,BezierBranchAnchors(main));
  for(int i=0;i<houses.Count;i++){
   var house=houses[i];int row=i/2,side=i%2==0?-1:1;float oldZ=house.data.position.z;var delta=Vector3.forward*(DemoRowZ(row)-oldZ);
   house.data.position+=delta;house.go.transform.position=house.data.position;SyncOwnedTransforms();
   // The earliest demo stored its pool/net independently; migrate only their stock poses.
   foreach(var p in objects)if(string.IsNullOrEmpty(p.data.owner)&&((p.data.kind==1&&(p.data.position-new Vector3(side*17,1.35f,oldZ)).sqrMagnitude<.00001f)||(p.data.kind==3&&(p.data.position-new Vector3(side*11,1.5f,oldZ-5.5f)).sqrMagnitude<.00001f))){p.data.position+=delta;p.go.transform.position=p.data.position;}
   var branch=branches[i];var entry=entries[i];var target=EntranceAnchor(entry);BranchAnchor chosen=new BranchAnchor();float best=float.PositiveInfinity;
   foreach(var a in BezierBranchAnchors(main))if(a.side==side){float d=(a.surface-target).sqrMagnitude;if(d<best){chosen=a;best=d;}}
   var first=branch.data.bezierKeys[0];var last=branch.data.bezierKeys[1];first.position=branch.go.transform.InverseTransformPoint(chosen.surface)-Vector3.up*.27f;last.position=branch.go.transform.InverseTransformPoint(target)-Vector3.up*.27f;
   float length=Vector3.Distance(chosen.surface,target)/3;first.outTangent=branch.go.transform.InverseTransformVector(chosen.direction*length);last.inTangent=branch.go.transform.InverseTransformVector(-entry.go.transform.forward*length);
   first.binding=EdgeReference(main,chosen);first.binding.active=true;last.binding=new BezierAnchorBinding{active=true,target=entry.data.uid,type="entrance",label="房屋入口"};branch.data.branchParent=null;branch.data.branchEndEntrance=null;RebuildBezier(branch);
  }
  RefreshBezierAnchorBindings();
 }
}
}
