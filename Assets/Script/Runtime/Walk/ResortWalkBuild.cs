using System;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 GameObject walkGhost;Material walkGhostMaterial;int walkGhostKind=-1;float walkRotation,walkGhostBottom;
 RaycastHit walkHit;bool walkHasHit,walkPlacementValid;Vector3 walkPlacePosition;[NonSerialized] Placed walkAimItem,walkPlaceOwner;WindowHandle walkAimWindow;ResortWall walkPlaceWall;Vector2 walkWindowCenter;
 string walkDeleteKey,walkAimName="";float walkDeleteProgress;
 int WalkKind=>walkHotbar[Mathf.Clamp(walkSlot,0,8)];
 void EnsureWalkGhost(){
  int kind=WalkKind;if(walkGhost&&walkGhostKind==kind)return;if(walkGhost)Destroy(walkGhost);walkGhostKind=kind;
  if(!walkGhostMaterial)walkGhostMaterial=new Material(Shader.Find("Seaside/PlacementGhost"));
  if(ItemSystem.Has(kind,ItemFeatures.WallOpening))walkGhost=ResortWall.Frame(ItemSystem.Get(kind).OpeningWidth,ItemSystem.Get(kind).OpeningHeight,walkGhostMaterial,false,kind==20,kind==29||kind==43||kind==45,false,kind==43,kind==45);
  else if(kind==13){walkGhost=new GameObject(global::Seaside.LocalizedText.Get("c26d0523b7f0695e"));ResortGeometry.Part(walkGhost.transform,"Room volume ghost",Vector3.up*1.65f,new Vector3(3,3.3f,3),walkGhostMaterial);}
  else walkGhost=ResortGeometry.Create(kind);
  walkGhost.name=global::Seaside.LocalizedText.Get("9d7c3d230d4ef269");walkGhost.AddComponent<PlacementPreview>();foreach(var collider in walkGhost.GetComponentsInChildren<Collider>(true))collider.enabled=false;
  foreach(var renderer in walkGhost.GetComponentsInChildren<Renderer>(true)){var materials=renderer.sharedMaterials;for(int i=0;i<materials.Length;i++)materials[i]=walkGhostMaterial;renderer.sharedMaterials=materials;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
  walkGhost.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);walkGhostBottom=0;bool any=false;foreach(var filter in walkGhost.GetComponentsInChildren<MeshFilter>())foreach(var v in filter.sharedMesh.vertices){float y=filter.transform.TransformPoint(v).y;if(!any||y<walkGhostBottom){any=true;walkGhostBottom=y;}}
 }
 bool WalkGroundAnchored(int kind)=>ItemSystem.Has(kind,ItemFeatures.GroundAnchored);
 void UpdateWalkAim(){
  walkAimItem=null;walkAimWindow=null;walkHasHit=false;walkAimName="";walkPlaceWall=null;walkPlacementValid=false;selected=null;selectedFloor=null;selectedWindow=null;selectedBlock=null;selectionDepth=SelectionDepth.Item;
  var ray=new Ray(cam.transform.position,cam.transform.forward);var hits=Physics.RaycastAll(ray,WalkReach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){if(hit.collider.GetComponentInParent<PlacementPreview>())continue;walkHit=hit;walkHasHit=true;walkAimItem=WalkPlaced(hit.transform);walkAimWindow=hit.transform.GetComponentInParent<WindowHandle>();break;}
  if(WaterPropFloat.TryPick(ray,walkHasHit?Mathf.Min(WalkReach,walkHit.distance):WalkReach,out var floatingProp,out float floatingDistance)){
   walkAimItem=WalkPlaced(floatingProp.transform);walkAimWindow=null;walkHit=new RaycastHit{point=ray.GetPoint(floatingDistance),normal=Vector3.up,distance=floatingDistance};walkHasHit=true;
  }
  if(walkAimWindow){walkAimName=walkAimWindow.opening.slidingDoor?global::Seaside.LocalizedText.Get("8a3f361cb3c94afe"):walkAimWindow.opening.door?global::Seaside.LocalizedText.Get("b22dc052b9beb6d1"):walkAimWindow.opening.panoramic?global::Seaside.LocalizedText.Get("ec04dae8491e96cd"):global::Seaside.LocalizedText.Get("6d1c96283e0cdb25");selectedWindow=walkAimWindow;}
  else if(walkAimItem!=null){walkAimName=IsContainer(walkAimItem.data)?global::Seaside.LocalizedText.Get("31578389c2cfb627"):ResortGeometry.Names[walkAimItem.data.kind];if(!IsContainer(walkAimItem.data))selected=walkAimItem;}
  if(walkEmptyHand){if(walkGhost)walkGhost.SetActive(false);return;}
  if(ItemSystem.Has(WalkKind,ItemFeatures.WaterSurface)&&WaterPropPlacement.TryPoint(ray,WalkReach,out var waterPoint,out float waterDistance)&&(!walkHasHit||waterDistance<walkHit.distance)){
   walkHit=new RaycastHit{point=waterPoint,normal=Vector3.up,distance=waterDistance};walkHasHit=true;walkAimItem=null;walkAimWindow=null;walkAimName=global::Seaside.LocalizedText.Get("6ebdfb798f35e2a5");selected=null;selectedWindow=null;
  }
  EnsureWalkGhost();walkGhost.SetActive(false);if(!walkHasHit)return;
  walkPlaceOwner=walkAimItem==null?CurrentHouse():IsContainer(walkAimItem.data)?walkAimItem:FindItem(walkAimItem.data.owner);
  int kind=WalkKind;
  if(ItemSystem.Has(kind,ItemFeatures.WallOpening)){walkPlaceWall=walkHit.transform.GetComponentInParent<ResortWall>();if(walkPlaceWall){var local=walkPlaceWall.transform.InverseTransformPoint(walkHit.point);walkPlacementValid=walkPlaceWall.Fit(local.x,local.y,ItemSystem.Get(kind).OpeningWidth,ItemSystem.Get(kind).OpeningHeight,out walkWindowCenter,null,kind==29||kind==43||kind==45);walkGhost.transform.SetPositionAndRotation(walkPlaceWall.transform.TransformPoint(new Vector3(walkWindowCenter.x,walkWindowCenter.y,0)),walkPlaceWall.transform.rotation);walkGhost.transform.localScale=walkPlaceWall.transform.lossyScale;}}
  else if(kind==44){
   walkPlacementValid=TryWallLampPose(ray,WalkReach,out var lampHit,out walkPlacePosition,out walkRotation);
   if(walkPlacementValid){walkHit=lampHit;walkGhost.transform.SetPositionAndRotation(walkPlacePosition,Quaternion.Euler(0,walkRotation,0));walkGhost.transform.localScale=Vector3.one;}
  }
  else{
   walkPlacePosition=walkHit.point+Vector3.up*(WalkGroundAnchored(kind)?.01f:-walkGhostBottom+.01f);if(IsRoof(kind)&&walkPlaceOwner!=null&&IsBuilding(walkPlaceOwner.data))walkPlacePosition.y=walkPlaceOwner.go.transform.TransformPoint(Vector3.up*RoofHeight(walkPlaceOwner.data)).y;
   if(snap){walkPlacePosition.x=Mathf.Round(walkPlacePosition.x*2)/2;walkPlacePosition.z=Mathf.Round(walkPlacePosition.z*2)/2;}
   walkGhost.transform.SetPositionAndRotation(walkPlacePosition,Quaternion.Euler(0,walkRotation,0));walkGhost.transform.localScale=Vector3.one;walkPlacementValid=walkHit.normal.y>.55f;
   if((kind==13||IsRoof(kind))&&(walkPlaceOwner==null||!IsBuilding(walkPlaceOwner.data)))walkPlacementValid=false;
   if(walkPlacementValid){bool any=false;var bounds=new Bounds();foreach(var r in walkGhost.GetComponentsInChildren<Renderer>()){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}var foot=walkBody.transform.position;if(any&&bounds.min.y<foot.y+WalkHeight&&bounds.max.y>foot.y+.3f&&foot.x>bounds.min.x-.28f&&foot.x<bounds.max.x+.28f&&foot.z>bounds.min.z-.28f&&foot.z<bounds.max.z+.28f)walkPlacementValid=false;}
  }
  if(ItemSystem.Has(kind,ItemFeatures.WallOpening)){if(!walkPlaceWall)return;}
  walkGhost.SetActive(!walkInventory&&!walkPaused);walkGhostMaterial.SetColor("_BaseColor",walkPlacementValid?new Color(.18f,1,.72f,.35f):new Color(1,.25f,.16f,.3f));
 }
 bool PlaceWalkItem(){
  if(!walkMode||!walkPlacementValid||walkInventory||walkPaused||walkEmptyHand)return false;int kind=WalkKind;
  if(ItemSystem.Has(kind,ItemFeatures.WallOpening)){var wall=walkPlaceWall;if(!wall)return false;Remember();var opening=new WindowOpening{wall=wall.index,door=kind==29||kind==43||kind==45,glassDoor=kind==43,slidingDoor=kind==45,panoramic=kind==20,x=walkWindowCenter.x,y=walkWindowCenter.y,width=ItemSystem.Get(kind).OpeningWidth,height=ItemSystem.Get(kind).OpeningHeight,anchored=wall.transform.parent.GetComponent<ResortBuilding>()!=null,anchor=wall.transform.parent.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(walkWindowCenter.x,walkWindowCenter.y,0)))};wall.openings.Add(opening);wall.RebuildOpeningSegments();message=global::Seaside.LocalizedText.Get("b5f562dde6ef98d9");}
  else if(kind==13){if(walkPlaceOwner==null||!IsBuilding(walkPlaceOwner.data))return false;room=walkPlaceOwner.go;var block=new RoomBlock{origin=room.transform.InverseTransformPoint(walkPlacePosition),size=new Vector3(3,3.3f,3)};if(!CommitBlock(block))return false;}
  else{Remember();var definition=new Item{kind=kind,owner=walkPlaceOwner?.data.uid};if(kind==4)definition.bezierKeys=BezierBoardwalk.Default();if(walkPlaceOwner!=null){var tag=walkHit.transform?walkHit.transform.GetComponentInParent<FloorMembership>():null;definition.storey=IsRoof(kind)?RoofStoreyId:tag?tag.storey:ClosestStorey(walkPlaceOwner,walkPlaceOwner.go.transform.InverseTransformPoint(walkHit.point).y);}Add(kind,walkPlacePosition,walkRotation,1,null,null,definition);message=global::Seaside.LocalizedText.Get("796fb5692883f286")+ResortGeometry.Names[kind];}
  interior=false;floorPreview=false;Physics.SyncTransforms();walkIgnoreInputUntil=Time.unscaledTime+.15f;ResetWalkDeletion();return true;
 }
 string WalkRemovalKey(){if(walkAimWindow)return "window:"+walkAimWindow.opening.GetHashCode();return walkAimItem!=null&&walkAimItem.data.kind!=YachtKind&&!IsContainer(walkAimItem.data)?walkAimItem.data.uid:null;}
 void ResetWalkDeletion(){walkDeleteKey=null;walkDeleteProgress=0;}
 bool TickWalkDeletion(bool held,float delta){
  string key=WalkRemovalKey();if(!held||key==null||walkInventory||walkPaused){ResetWalkDeletion();return false;}if(key!=walkDeleteKey){walkDeleteKey=key;walkDeleteProgress=0;}walkDeleteProgress+=Mathf.Max(0,delta);if(walkGhost)walkGhost.SetActive(false);
  if(walkDeleteProgress<WalkDeleteDuration)return false;Remember();
  if(walkAimWindow){var wall=walkAimWindow.wall;wall.openings.Remove(walkAimWindow.opening);wall.RebuildOpeningSegments();selectedWindow=null;walkAimWindow=null;message=global::Seaside.LocalizedText.Get("9b9c5bbea3785a1e");}
  else{var p=walkAimItem;objects.Remove(p);p.go.SetActive(false);Destroy(p.go);selected=null;walkAimItem=null;message=global::Seaside.LocalizedText.Get("8fd3bc2b74ee7ea9");}
  ResetWalkDeletion();Physics.SyncTransforms();return true;
 }
}
}
