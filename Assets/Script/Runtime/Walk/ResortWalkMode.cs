using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Seaside {
public partial class ResortEditor {
 bool walkMode,walkInventory,walkPaused,walkEmptyHand,walkSwimming;GameObject walkBody;CharacterController walkController;
 float walkYaw,walkPitch,walkVertical,walkIgnoreInputUntil;Vector3 walkHome;
 float walkSwimMotion,walkCameraBob,walkCameraBobVelocity,walkCameraRoll,walkCameraRollVelocity;
 const float WalkEye=1.6f,WalkHeight=1.75f,WalkReach=6f,WalkDeleteDuration=1.1f;
 const float WalkWaterSurface=-.05f,WalkSwimHeight=-1.25f,WalkSwimSpeed=2.45f,WalkSwimVerticalSpeed=1.65f;
 int[] walkHotbar=new int[9];int walkSlot,walkInventoryCategory=(int)CatalogSection.Furniture;Vector2 walkInventoryScroll;
 class WalkReturn {public string room,selected;public int level;public bool interior,preview;public SelectionDepth depth;public Vector3 target;public float yaw,pitch,distance,fov;}
 [NonSerialized] WalkReturn walkReturn;
 Placed WalkScope(){var scope=CurrentHouse();if(scope!=null)return scope;if(selected!=null){scope=IsContainer(selected.data)?selected:FindItem(selected.data.owner);if(scope!=null)return scope;}foreach(var p in objects)if(IsBuilding(p.data))return p;return null;}
 bool EnterWalk(){
  if(walkMode)return true;var scope=WalkScope();if(scope==null){message=global::Seaside.LocalizedText.Get("3f90aee21afe2e2d");return false;}
  walkReturn=new WalkReturn{room=room?CurrentHouse()?.data.uid:null,selected=selected?.data.uid,level=activeLevel,interior=interior,preview=floorPreview,depth=selectionDepth,target=target,yaw=yaw,pitch=pitch,distance=distance,fov=cam.fieldOfView};
  Cancel();pendingOrbit=Vector2.zero;pendingZoom=0;selected=null;room=scope.go;interior=false;floorPreview=false;RefreshCutaway();RefreshFloorVisuals();NegativeSpaceSystem.Refresh();Physics.SyncTransforms();
  walkBody=new GameObject(global::Seaside.LocalizedText.Get("db4cb90619bc8ecb"));walkBody.layer=2;walkController=walkBody.AddComponent<CharacterController>();walkController.enabled=false;walkController.height=WalkHeight;walkController.radius=.28f;walkController.center=Vector3.up*(WalkHeight/2);walkController.skinWidth=.025f;walkController.stepOffset=.34f;walkController.slopeLimit=50;
  walkMode=true;EnableWalkMouseEvents();walkInventory=false;walkPaused=false;walkSwimming=false;walkSwimMotion=walkCameraBob=walkCameraBobVelocity=walkCameraRoll=walkCameraRollVelocity=0;walkSlot=0;walkEmptyHand=true;walkHotbar[0]=-1;walkYaw=scope.go.transform.eulerAngles.y;walkRotation=walkYaw;walkPitch=10;walkVertical=0;walkHome=FindWalkSpawn(scope);walkBody.transform.position=walkHome;walkController.enabled=true;cam.fieldOfView=ResortContentLibrary.Current.Scene.settings.walkFieldOfView;cam.nearClipPlane=ResortContentLibrary.Current.Scene.settings.walkNearClip;walkIgnoreInputUntil=Time.unscaledTime+.25f;ResetWalkDeletion();SetWalkCursor();UpdateWalkCamera();message=global::Seaside.LocalizedText.Get("436c4714bd035e5e");return true;
 }
 Vector3 FindWalkSpawn(Placed scope){
  var candidates=new List<Vector3>();float localFloor=.26f;var layers=ActualLayers(scope.data);if(layers.Count>0)localFloor=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)].height;
  if(scope.data.kind==BoardwalkGroupKind){foreach(var p in objects)if(p.data.owner==scope.data.uid&&p.data.kind==4)candidates.Add(p.go.transform.TransformPoint(new Vector3(0,.3f,0)));}
  else{foreach(var block in scope.data.blocks)if(Mathf.Abs(block.origin.y-localFloor)<.1f){candidates.Add(scope.go.transform.TransformPoint(block.origin+new Vector3(0,0,-block.size.z*.3f)));candidates.Add(scope.go.transform.TransformPoint(block.origin+new Vector3(block.size.x*.25f,0,-block.size.z*.2f)));}
   foreach(var offset in new[]{new Vector3(0,0,-1.8f),new Vector3(1.7f,0,-1.6f),new Vector3(-1.7f,0,-1.6f),new Vector3(0,0,-3.3f),Vector3.zero})candidates.Add(scope.go.transform.TransformPoint(new Vector3(offset.x+scope.data.baseFloorOffset.x,localFloor,offset.z+scope.data.baseFloorOffset.z)));
  }
  foreach(var candidate in candidates){var hits=Physics.RaycastAll(candidate+Vector3.up*1.3f,Vector3.down,5,Physics.DefaultRaycastLayers);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));foreach(var hit in hits){if(hit.normal.y<.6f||hit.collider.GetComponentInParent<PlacementPreview>())continue;var p=WalkPlaced(hit.transform);if(p==null||!IsBuilding(p.data)&&p.data.kind!=4&&p.data.kind!=14&&p.data.kind!=16&&p.data.kind!=26)continue;var foot=hit.point+Vector3.up*.04f;if(WalkCapsuleClear(foot))return foot;}}
  return scope.go.transform.TransformPoint(new Vector3(0,localFloor+.1f,-3.4f));
 }
 bool WalkCapsuleClear(Vector3 foot)=>!Physics.CheckCapsule(foot+Vector3.up*.31f,foot+Vector3.up*(WalkHeight-.28f),.26f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
 Placed WalkPlaced(Transform hit){foreach(var p in objects)if(hit.IsChildOf(p.go.transform))return p;return null;}
 void SetWalkCursor(){bool locked=walkMode&&!walkInventory&&!walkPaused&&WalkInputFocused;var state=locked?CursorLockMode.Locked:CursorLockMode.None;if(Cursor.lockState!=state)Cursor.lockState=state;if(Cursor.visible==locked)Cursor.visible=!locked;}
 void ExitWalk(){
  if(!walkMode)return;walkMode=false;walkInventory=false;walkPaused=false;StopWalkResources();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;cam.nearClipPlane=ResortContentLibrary.Current.Scene.settings.nearClip;
  if(walkReturn!=null){cam.fieldOfView=walkReturn.fov;room=FindItem(walkReturn.room)?.go;activeLevel=walkReturn.level;interior=walkReturn.interior&&room;floorPreview=walkReturn.preview;selectionDepth=room?walkReturn.depth:SelectionDepth.World;selected=FindItem(walkReturn.selected);selectedFloor=null;selectedWindow=null;selectedBlock=null;target=walkReturn.target;yaw=walkReturn.yaw;pitch=walkReturn.pitch;distance=walkReturn.distance;}
  cameraReady=false;UpdateCamera();message=global::Seaside.LocalizedText.Get("1a074871c9b93b0b");
 }
 void StopWalkResources(){walkSwimming=false;yachtRespawn=false;yachtHelmDwell=0;yachtHelmArmed=true;WaterPropFloat.SetViewer(null);ResortAutoDoor.SetViewer(null);StopWalkSlide();boardwalkDown=boardwalkUp=false;DisableWalkMouseEvents();if(walkGhost){Destroy(walkGhost);walkGhost=null;}if(walkBody){walkBody.SetActive(false);Destroy(walkBody);walkBody=null;}if(walkGhostMaterial){Destroy(walkGhostMaterial);walkGhostMaterial=null;}ResetWalkDeletion();}
 void UpdateWalkCamera(){
  if(!walkBody)return;ResortAutoDoor.SetViewer(walkBody.transform);walkBody.transform.rotation=Quaternion.Euler(0,walkYaw,0);
  float bobTarget=0,rollTarget=0,pitchBob=0,sideBob=0;
  if(walkSwimming){
   float t=Time.time;float activity=Mathf.Clamp01(walkSwimMotion);
   bobTarget=Mathf.Sin(t*1.35f)*.045f+Mathf.Sin(t*.63f+1.2f)*.025f+Mathf.Sin(t*3.8f)*.028f*activity;
   var waterNormal=OceanWaves.Normal(walkBody.transform.position,t);float waveRoll=-Mathf.Atan2(waterNormal.x,waterNormal.y)*Mathf.Rad2Deg;
   rollTarget=waveRoll*.32f+Mathf.Sin(t*.82f)*.7f+Mathf.Sin(t*3.1f)*1.05f*activity;
   pitchBob=Mathf.Cos(t*.71f)*.45f+Mathf.Sin(t*3.8f+1.4f)*.65f*activity;
   sideBob=Mathf.Sin(t*3.1f+2.1f)*.018f*activity;
  }
  walkCameraBob=Mathf.SmoothDamp(walkCameraBob,bobTarget,ref walkCameraBobVelocity,walkSwimming?.22f:.12f);
  walkCameraRoll=Mathf.SmoothDampAngle(walkCameraRoll,rollTarget,ref walkCameraRollVelocity,walkSwimming?.3f:.12f);
  var rotation=Quaternion.Euler(walkPitch+pitchBob,walkYaw,walkCameraRoll);var position=walkBody.transform.position+Vector3.up*(WalkEye+walkCameraBob)+rotation*Vector3.right*sideBob;
  cam.transform.SetPositionAndRotation(position,rotation);
 }
 void SetWalkInventory(bool open){walkInventory=open;walkPaused=false;walkGuiLook=Vector2.zero;walkRawLook=Vector2.zero;ResetWalkDeletion();walkIgnoreInputUntil=Time.unscaledTime+.2f;SetWalkCursor();if(walkGhost)walkGhost.SetActive(false);}
 void SelectWalkSlot(int slot){boardwalkDown=boardwalkUp=false;walkSlot=(slot+9)%9;walkEmptyHand=walkSlot==0;walkGhostKind=-1;ResetWalkDeletion();}
 void AssignWalkSlot(int kind){if(walkSlot==0){message=global::Seaside.LocalizedText.Get("fcfb546daf49af31");return;}if(!WalkAllowedKind(kind))return;walkHotbar[walkSlot]=kind;walkEmptyHand=false;walkGhostKind=-1;message=global::Seaside.LocalizedText.Get("42f9752202c8419e")+(walkSlot+1)+"："+ResortGeometry.Names[kind];}
 static bool WalkAllowedKind(int kind)=>ItemSystem.WalkAllowed(kind);
 float WalkJumpSpeed(){
  // A small sphere covers the gaps between net strands without catching remote surfaces.
  var hits=Physics.SphereCastAll(walkBody.transform.position+Vector3.up*.28f,.18f,Vector3.down,.35f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
  Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){if(hit.normal.y<.5f||hit.collider.GetComponentInParent<PlacementPreview>()||hit.transform.IsChildOf(walkBody.transform))continue;var support=WalkPlaced(hit.transform);return support!=null&&support.data.kind==3?7.1f:6.3f;}
  return 6.3f;
 }
 void MoveWalk(Vector3 input,bool run,bool rise,bool dive,float dt){
  float localSurface=PoolWater.Surface(walkBody.transform.position,out float poolSurface)?poolSurface:OceanWaves.Height(walkBody.transform.position,Time.time);bool inWater=walkBody.transform.position.y<localSurface-.12f;
  if(inWater){
   if(!walkSwimming){walkSwimming=true;walkVertical=0;message=global::Seaside.LocalizedText.Get("7d05d3a9f5e80425");}
   walkSwimMotion=Mathf.MoveTowards(walkSwimMotion,input.magnitude,dt*2.6f);
   float swimTarget=localSurface+(WalkSwimHeight-WalkWaterSurface);float vertical=rise?WalkSwimVerticalSpeed:dive?-WalkSwimVerticalSpeed:Mathf.Clamp((swimTarget-walkBody.transform.position.y)*2.2f,-1.1f,1.1f);
   walkController.Move((input*WalkSwimSpeed+Vector3.up*vertical)*dt);
   return;
  }
  walkSwimMotion=Mathf.MoveTowards(walkSwimMotion,0,dt*4);
  if(walkSwimming){walkSwimming=false;walkVertical=-2;message=global::Seaside.LocalizedText.Get("095157631532f46d");}
  if(walkController.isGrounded){walkVertical=-2;if(rise)walkVertical=WalkJumpSpeed();}walkVertical-=22*dt;walkController.Move((input*(run?5.5f:3.2f)+Vector3.up*walkVertical)*dt);
 }
 void LoadWalkHotbar(Layout layout){if(walkHotbar==null||walkHotbar.Length!=9)walkHotbar=new int[9];if(layout.hotbar!=null&&layout.hotbar.Count==9){for(int i=0;i<9;i++)if(WalkAllowedKind(layout.hotbar[i]))walkHotbar[i]=layout.hotbar[i];walkSlot=Mathf.Clamp(layout.hotbarSlot,0,8);walkHotbar[0]=-1;walkEmptyHand=walkSlot==0;}}
 void UpdateWalk(){
  var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
  if(k.escapeKey.wasPressedThisFrame){if(walkInventory)SetWalkInventory(false);else{walkPaused=!walkPaused;ResetWalkDeletion();walkIgnoreInputUntil=Time.unscaledTime+.2f;SetWalkCursor();}}
  if(k.eKey.wasPressedThisFrame&&!walkPaused)SetWalkInventory(!walkInventory);
  if(walkInventory||walkPaused){if(walkGhost)walkGhost.SetActive(false);return;}
  if(!WalkInputFocused){walkGuiLook=Vector2.zero;walkRawLook=Vector2.zero;ResetWalkDeletion();if(walkGhost)walkGhost.SetActive(false);return;}SetWalkCursor();
  if(k.qKey.wasPressedThisFrame){SelectWalkSlot(0);ResetWalkDeletion();}
  for(int i=0;i<9;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)SelectWalkSlot(i);
  float scroll=m.scroll.ReadValue().y;if(Mathf.Abs(scroll)>.1f)SelectWalkSlot(walkSlot+(scroll>0?-1:1));
  if(k.rKey.wasPressedThisFrame)walkRotation+=15;
  if(k.zKey.wasPressedThisFrame&&k.ctrlKey.isPressed){WalkUndo();return;}
  ApplyWalkLook(m.delta.ReadValue());
  if(TickWalkSlide(Mathf.Min(Time.deltaTime,.05f),k.fKey.wasPressedThisFrame))return;
  Vector3 input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));input=Quaternion.Euler(0,walkYaw,0)*Vector3.ClampMagnitude(input,1);float dt=Mathf.Min(Time.deltaTime,.05f);
  MoveWalk(input,k.leftShiftKey.isPressed,k.spaceKey.isPressed,k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed,dt);
  TickYachtHelm(dt);
  UpdateWalkCamera();UpdateWalkLocation();UpdateWalkAim();
  if(Time.unscaledTime<walkIgnoreInputUntil)return;
  if(m.middleButton.wasPressedThisFrame&&walkAimItem!=null&&!IsContainer(walkAimItem.data))AssignWalkSlot(walkAimItem.data.kind);
  TickWalkDeletion(m.leftButton.isPressed,Time.deltaTime);
  if(!m.leftButton.isPressed&&!walkEmptyHand&&m.rightButton.wasPressedThisFrame)PlaceWalkItem();
 }
 void UpdateWalkLocation(){
  if(!Physics.Raycast(walkBody.transform.position+Vector3.up*.25f,Vector3.down,out var hit,1,Physics.DefaultRaycastLayers))return;var p=WalkPlaced(hit.transform);if(p==null)return;var owner=IsContainer(p.data)?p:FindItem(p.data.owner);if(owner==null)return;room=owner.go;var layers=ActualLayers(owner.data);int id=IsBuilding(p.data)?ClosestStorey(owner,owner.go.transform.InverseTransformPoint(hit.point).y):p.data.storey;var tag=hit.transform.GetComponentInParent<FloorMembership>();if(tag)id=tag.storey;activeLevel=Mathf.Max(0,layers.FindIndex(l=>l.id==id));
 }
 void WalkUndo(){if(history.Count==0)return;var position=walkBody.transform.position;float y=walkYaw,p=walkPitch;string scopeId=CurrentHouse()?.data.uid;var returnContext=walkReturn;ExitWalk();Restore(history.Pop());room=FindItem(scopeId)?.go;EnterWalk();walkReturn=returnContext;walkController.enabled=false;walkBody.transform.position=position;walkController.enabled=true;walkYaw=y;walkPitch=p;UpdateWalkCamera();}
}
}
