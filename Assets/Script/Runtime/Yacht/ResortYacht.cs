using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [Serializable] public class YachtRoute {public List<Vector3> points=new List<Vector3>();public float speed=6;}
 YachtRoute yachtRoute=new YachtRoute();GameObject yacht;LineRenderer yachtLine;bool yachtSailing;int yachtLeg=1;Vector2 yachtScroll;
 bool yachtRider;
 const int MarinaKind=34,YachtKind=35;
 bool yachtEditing=true;
 bool MarinaSelected=>!walkMode&&selected!=null&&selected.data.kind==MarinaKind&&room==selected.go;
 bool yachtPanel=>MarinaSelected&&yachtEditing;
 Placed Marina(){foreach(var p in objects)if(p.data.kind==MarinaKind&&p.go)return p;return null;}
 Vector3 MarinaBerthLocal {get{var anchor=Marina()?.go.transform.Find("Berth");return anchor?anchor.localPosition:YachtConfiguration.Current.marinaPrefab.transform.Find("Berth").localPosition;}}
 Vector3 yachtHome=>Marina()!=null?Marina().go.transform.TransformPoint(MarinaBerthLocal):YachtConfiguration.Current.DefaultHome;
 void InitYacht(){
  yachtRoute=YachtConfiguration.Copy(YachtConfiguration.Current.routePreset);
  yachtLine=new GameObject("游艇航线").AddComponent<LineRenderer>();yachtLine.sharedMaterial=new Material(Shader.Find("Sprites/Default"));yachtLine.startColor=yachtLine.endColor=new Color(1,.72f,.24f);yachtLine.widthMultiplier=.12f;RefreshYachtLine();
 }
 void SetOffshoreRoute(){yachtSailing=false;yachtLeg=1;yachtKey=0;yachtRoute=YachtConfiguration.Copy(YachtConfiguration.Current.routePreset);SyncMarinaBerth();RefreshYachtLine();}
 void EnsureYachtItem(){foreach(var p in objects)if(p.data.kind==YachtKind&&p.go){BindYachtItem(p);return;}var data=YachtConfiguration.Copy(YachtConfiguration.Current.vesselDefinition);data.uid=null;data.kind=YachtKind;data.owner=Marina()?.data.uid;data.position=yachtHome;data.rotation=Marina().data.rotation+YachtConfiguration.Current.vesselDefinition.rotation;Add(YachtKind,data.position,data.rotation,data.scale,null,null,data);}
 void BindYachtItem(Placed placed){yacht=placed.go;yachtHelmLabel=null;yachtLeg=Mathf.Clamp(placed.data.routeLeg,0,Mathf.Max(0,yachtRoute.points.Count-1));yachtSailing=placed.data.sailing;}
 void SyncYachtItem(){if(!yacht)return;foreach(var p in objects)if(p.go==yacht){p.data.position=yacht.transform.position;p.data.rotation=yacht.transform.eulerAngles.y;p.data.routeLeg=yachtLeg;p.data.sailing=yachtSailing;break;}}
 void RefreshYachtLine(){if(!yachtLine)return;yachtLine.positionCount=yachtRoute.points.Count+1;for(int i=0;i<=yachtRoute.points.Count;i++)yachtLine.SetPosition(i,yachtRoute.points[i%yachtRoute.points.Count]+Vector3.up*.12f);yachtLine.enabled=false;}
 void TickYacht(){
  if(!yacht)return;if(walkMode&&(walkPaused||walkInventory||!WalkInputFocused))yachtHelmDwell=0;UpdateYachtHelmLabel();var old=yacht.transform.position;var rot=yacht.transform.rotation;var planarOld=new Vector3(old.x,0,old.z);float dt=Mathf.Min(Time.deltaTime,.05f);var heading=Quaternion.Euler(0,rot.eulerAngles.y,0);
  if(yachtSailing&&!(walkMode&&(walkPaused||walkInventory))){var goal=yachtRoute.points[yachtLeg];goal.y=0;var delta=goal-planarOld;if(delta.sqrMagnitude>.001f)heading=Quaternion.RotateTowards(heading,Quaternion.LookRotation(delta),35*dt);planarOld=Vector3.MoveTowards(planarOld,goal,yachtRoute.speed*dt);if(Vector3.Distance(planarOld,goal)<.02f){if(yachtLeg==0){yachtSailing=false;yachtLeg=1;message="游艇已返回港口";}else yachtLeg=yachtLeg+1<yachtRoute.points.Count?yachtLeg+1:0;}}
  float sea=OceanWaves.Height(planarOld,Time.time);var tilt=OceanWaves.Tilt(planarOld,Time.time,yachtSailing?.8f:.5f);yacht.transform.SetPositionAndRotation(new Vector3(planarOld.x,sea+.03f,planarOld.z),tilt*heading);
  Physics.SyncTransforms();
  if(walkMode&&walkBody&&walkController){
   // Carry the entire reference frame, including airborne passengers, before their own motion.
   if(yachtRider){var q=yacht.transform.rotation*Quaternion.Inverse(rot);var p=yacht.transform.position+q*(walkBody.transform.position-old);walkController.enabled=false;walkBody.transform.position=p;walkController.enabled=true;walkYaw+=Mathf.DeltaAngle(rot.eulerAngles.y,yacht.transform.eulerAngles.y);}
   var foot=walkBody.transform.position;bool supported=Physics.SphereCast(foot+Vector3.up*.3f,.16f,Vector3.down,out var hit,.48f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.transform.IsChildOf(yacht.transform);
   if(supported){yachtRider=true;yachtRespawn=true;}else{if(walkController.isGrounded||!YachtFootprint(foot))yachtRider=false;if(walkController.isGrounded&&hit.collider&&foot.y>.05f)yachtRespawn=false;}
   if(walkPaused||walkInventory)UpdateWalkCamera();
  }else yachtRider=false;
 }
 bool YachtFootprint(Vector3 p){var local=yacht.transform.InverseTransformPoint(p);return Mathf.Abs(local.x)<3.7f&&Mathf.Abs(local.z)<6.7f&&local.y>.5f&&local.y<9;}
 void BoardYacht(){if(!yacht){message="码头目前没有帆船";return;}if(!EnterWalk())return;ReturnToYacht();walkYaw=yacht.transform.eulerAngles.y;UpdateWalkCamera();message="已登船 · 船尾金色驾驶位站满 1 秒启航 / 停船";}
}
}
