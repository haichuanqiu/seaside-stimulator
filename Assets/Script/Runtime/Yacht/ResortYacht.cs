using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [Serializable] public class YachtRoute {public List<Vector3> points=new List<Vector3>();public float speed=6;}
 YachtRoute draftYachtRoute=new YachtRoute();GameObject yacht;LineRenderer yachtLine;bool draftYachtSailing;int draftYachtLeg=1;Vector2 yachtScroll;
 ItemYachtController ActiveYacht=>yacht?yacht.GetComponent<ItemYachtController>():null;
 YachtRoute yachtRoute {get=>ActiveYacht?ActiveYacht.route:draftYachtRoute;set{if(ActiveYacht)ActiveYacht.route=value;else draftYachtRoute=value;}}
 bool yachtSailing {get=>ActiveYacht?ActiveYacht.sailing:draftYachtSailing;set{if(ActiveYacht)ActiveYacht.sailing=value;else draftYachtSailing=value;}}
 int yachtLeg {get=>ActiveYacht?ActiveYacht.leg:draftYachtLeg;set{if(ActiveYacht)ActiveYacht.leg=value;else draftYachtLeg=value;}}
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
  yachtLine=new GameObject(global::Seaside.LocalizedText.Get("bd47f4900d080ad2")).AddComponent<LineRenderer>();yachtLine.sharedMaterial=new Material(Shader.Find("Sprites/Default"));yachtLine.startColor=yachtLine.endColor=new Color(1,.72f,.24f);yachtLine.widthMultiplier=.12f;RefreshYachtLine();
 }
 void SetOffshoreRoute(){yachtSailing=false;yachtLeg=1;yachtKey=0;yachtRoute=YachtConfiguration.Copy(YachtConfiguration.Current.routePreset);SyncMarinaBerth();RefreshYachtLine();}
 void EnsureYachtItem(){foreach(var p in objects)if(p.data.kind==YachtKind&&p.go){BindYachtItem(p);return;}var data=YachtConfiguration.Copy(YachtConfiguration.Current.vesselDefinition);data.uid=null;data.kind=YachtKind;data.owner=Marina()?.data.uid;data.position=yachtHome;data.rotation=Marina().data.rotation+YachtConfiguration.Current.vesselDefinition.rotation;Add(YachtKind,data.position,data.rotation,data.scale,null,null,data);}
 void BindYachtItem(Placed placed,bool initialize=false){yacht=placed.go;yachtHelmLabel=null;var controller=ActiveYacht;if(initialize&&controller&&!ItemControllers.HasData(placed.data.controllerData,controller.ControllerId)){if(draftYachtRoute?.points!=null&&draftYachtRoute.points.Count>=2)controller.route=YachtConfiguration.Copy(draftYachtRoute);controller.leg=Mathf.Clamp(placed.data.routeLeg,0,Mathf.Max(0,controller.route.points.Count-1));controller.sailing=placed.data.sailing;}RefreshYachtLine();}
 void SyncYachtItem(){foreach(var p in objects)if(p.data.kind==YachtKind&&p.go){p.data.position=p.go.transform.position;p.data.rotation=p.go.transform.eulerAngles.y;var controller=p.go.GetComponent<ItemYachtController>();if(controller){p.data.routeLeg=controller.leg;p.data.sailing=controller.sailing;}}}
 void RefreshYachtLine(){if(!yachtLine)return;int count=yachtRoute?.points?.Count??0;if(count==0){yachtLine.positionCount=0;yachtLine.enabled=false;return;}yachtLine.positionCount=count+1;for(int i=0;i<=count;i++)yachtLine.SetPosition(i,yachtRoute.points[i%count]+Vector3.up*.12f);yachtLine.enabled=false;}
 void TickYacht(){
  if(!yacht){float step=Mathf.Min(Time.deltaTime,.05f);foreach(var placed in objects)if(placed.data.kind==YachtKind&&placed.go){var vessel=placed.go.GetComponent<ItemYachtController>();if(vessel)vessel.Tick(step,walkMode&&(walkPaused||walkInventory));}return;}if(walkMode&&(walkPaused||walkInventory||!WalkInputFocused))yachtHelmDwell=0;UpdateYachtHelmLabel();var old=yacht.transform.position;var rot=yacht.transform.rotation;float dt=Mathf.Min(Time.deltaTime,.05f);
  foreach(var placed in objects)if(placed.data.kind==YachtKind&&placed.go){var controller=placed.go.GetComponent<ItemYachtController>();if(controller&&controller.Tick(dt,walkMode&&(walkPaused||walkInventory))&&placed.go==yacht)message=global::Seaside.LocalizedText.Get("d9ae7ffdab39a4a2");}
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
 void BoardYacht(){if(!yacht){message=global::Seaside.LocalizedText.Get("2d09b932a0130525");return;}if(!EnterWalk())return;ReturnToYacht();walkYaw=yacht.transform.eulerAngles.y;UpdateWalkCamera();message=global::Seaside.LocalizedText.Get("94641f53ec80ff7d");}
}
}
