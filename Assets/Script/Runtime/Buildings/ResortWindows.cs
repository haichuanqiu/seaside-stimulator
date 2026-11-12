using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool panoramicWindow,previewPanoramic,doorWindow,previewDoor;
 WindowHandle movingWindow;bool glassDoorWindow,slidingDoorWindow;
 float windowWidth=2,windowHeight=1.4f,previewWidth=-1,previewHeight=-1;
 System.Collections.Generic.List<WindowOpening> housePlacementWindows;
 WindowHandle selectedWindow;
 Material windowPreviewMaterial;
 bool holdWallsAfterOpening;
 bool TryWallLampPose(Ray ray,float reach,out RaycastHit surface,out Vector3 position,out float yaw){
  surface=default;position=Vector3.zero;yaw=0;
  var hits=Physics.RaycastAll(ray,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
  System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){
   if(hit.transform.GetComponentInParent<PlacementPreview>())continue;
   if(!hit.transform.GetComponentInParent<ResortWall>()||hit.transform.GetComponentInParent<WindowHandle>()||Mathf.Abs(hit.normal.y)>.15f)return false;
   surface=hit;var normal=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
   position=hit.point+normal*.005f;yaw=Mathf.Atan2(normal.x,normal.z)*Mathf.Rad2Deg;return true;
  }
  return false;
 }
 void ProcessWallLampPointer(Vector2 pointer,bool clicked){
  bool valid=TryWallLampPose(cam.ScreenPointToRay(pointer),400,out var hit,out var point,out var yaw)&&!OverUI(pointer);
  preview.SetActive(true);foreach(var r in preview.GetComponentsInChildren<Renderer>(true))r.enabled=valid;
  if(!valid)return;
  rotation=yaw;preview.transform.SetPositionAndRotation(point,Quaternion.Euler(0,yaw,0));preview.transform.localScale=Vector3.one*scale;
  if(!clicked)return;
  var owner=WalkPlaced(hit.transform);if(owner!=null&&!IsContainer(owner.data))owner=FindItem(owner.data.owner);
  Remember();var definition=housePlacementData??new Item{kind=44};definition.owner=owner?.data.uid??"";
  var floor=hit.transform.GetComponentInParent<FloorMembership>();if(floor)definition.storey=floor.storey;
  Add(44,point,yaw,scale,null,null,definition);FinishPlacement(objects[objects.Count-1]);
 }
 static System.Collections.Generic.List<WindowOpening> CloneOpenings(System.Collections.Generic.List<WindowOpening> source){
  var result=new System.Collections.Generic.List<WindowOpening>();if(source!=null)foreach(var o in source)result.Add(new WindowOpening{wall=o.wall,x=o.x,y=o.y,width=o.width,height=o.height,anchor=o.anchor,anchored=o.anchored,panoramic=o.panoramic,door=o.door,glassDoor=o.glassDoor,slidingDoor=o.slidingDoor,defaultEntranceDoor=o.defaultEntranceDoor});return result;
 }
 void BeginCopyOrMove(bool move){
  holdWallsAfterOpening=false;
  var copiedHouse=!move&&selected!=null&&IsBuilding(selected.data)?CaptureHouseCopy(selected):null;
  var copyOrigin=selected?.data.position??Vector3.zero;float copyRotation=selected?.data.rotation??0,copyScale=selected?.data.scale??1;
  var source=selected;if(source==null)return;ItemSystem.Capture(source.go,source.data);string exteriorOwner=ExteriorContextOwner()?.data.uid;var parent=ParentEditorLocation(NodeLocation(PlacedNode(source.data.uid)?.id));var definition=JsonUtility.FromJson<Item>(JsonUtility.ToJson(source.data));definition.buildingGroup=source.data.buildingGroup;if(IsBuilding(source.data))definition.Building=JsonUtility.FromJson<BuildingData>(JsonUtility.ToJson(source.data.Building));if(!move)definition.uid=System.Guid.NewGuid().ToString("N");var blocks=CloneBlocks(source.data.blocks);var openings=CloneOpenings(source.data.windows);int id=source.data.kind;float r=source.data.rotation,s=source.data.scale;
  if(parent!=null)NavigateToEditorLocation(parent);
  if(move){Remember();objects.Remove(source);if(room==source.go)ExitRoom();Destroy(source.go);}
  Choose(id);if(definition.generatedHouse||id==19&&definition.generatedStair.x>0){if(preview){preview.SetActive(false);Destroy(preview);}preview=CreatePlacedGeometry(id,definition);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(definition.assembly!=null&&id==ResortContentLibrary.PlayerAssemblyId){if(preview){preview.SetActive(false);Destroy(preview);}preview=AssemblyVisual.Create(definition.assembly);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(id==2&&definition.bezierKeys!=null&&definition.bezierKeys.Count>=2){if(preview)Destroy(preview);preview=BezierWaterSlide.Create(definition.bezierKeys,definition.pathWidth);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(id==4&&definition.bezierKeys!=null&&definition.bezierKeys.Count>=2){if(preview)Destroy(preview);preview=BezierBoardwalk.Create(definition.bezierKeys,definition.pathWidth);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(definition.preset==LagoonPalace.Key){if(preview)Destroy(preview);preview=LagoonPalace.Create();preview.AddComponent<PlacementPreview>();}rotation=r;scale=s;height=definition.position.y;housePlacementData=definition;exteriorPlacementOwner=exteriorOwner;
  if(IsBuilding(definition)){housePlacementData=definition;housePlacementWindows=openings;housePlacementBlocks=blocks;if(blocks.Count>0){var building=preview.GetComponentInChildren<ResortBuilding>(true);if(!building)building=preview.AddComponent<ResortBuilding>();building.Initialize(blocks,openings,definition.interiorWalls,definition.storeys);}foreach(var wall in preview.GetComponentsInChildren<ResortWall>(true)){wall.openings=openings;wall.Rebuild();}foreach(var c in preview.GetComponentsInChildren<Collider>(true))c.enabled=false;}
  pendingHouseCopy=copiedHouse;pendingHouseCopyOrigin=copyOrigin;pendingHouseCopyRotation=copyRotation;pendingHouseCopyScale=copyScale;
 }
 void RebuildWindows(Placed house){foreach(var wall in house.go.GetComponentsInChildren<ResortWall>(true)){var id=wall.GetComponent<InteriorWallIdentity>();var partition=id?house.data.interiorWalls.Find(w=>w.uid==id.uid):null;if(id&&partition==null)continue;wall.openings=id?partition.openings:house.data.windows;wall.Rebuild();}}
 void ChooseWindow(bool panoramic=false,bool door=false,bool glassDoor=false,bool slidingDoor=false){
  if(!room||!IsBuilding(CurrentHouse().data)){message=global::Seaside.LocalizedText.Get("60373c6b23af0d9c");return;}
  Cancel();doorWindow=door;panoramicWindow=panoramic;glassDoorWindow=glassDoor;slidingDoorWindow=slidingDoor;var definition=ItemSystem.Get(slidingDoor?45:door?29:panoramic?20:12);windowWidth=definition.OpeningWidth;windowHeight=definition.OpeningHeight;tool=12;selected=null;selectedWindow=null;
  if(!windowPreviewMaterial)windowPreviewMaterial=ResortGeometry.Mat("#57DAB7");
  RefreshWindowPreview();message=global::Seaside.LocalizedText.Get("831bb6351a2622f6");
 }
 void RefreshWindowPreview(){
  if(preview&&previewDoor==doorWindow&&previewPanoramic==panoramicWindow&&Mathf.Approximately(previewWidth,windowWidth)&&Mathf.Approximately(previewHeight,windowHeight))return;
  if(preview){preview.SetActive(false);Destroy(preview);}preview=ResortWall.Frame(windowWidth,windowHeight,windowPreviewMaterial,false,panoramicWindow,doorWindow,false,glassDoorWindow,slidingDoorWindow);preview.name=global::Seaside.LocalizedText.Get("038a6d1f520e0e24");previewWidth=windowWidth;previewHeight=windowHeight;previewPanoramic=panoramicWindow;previewDoor=doorWindow;
 }
 bool FindWindowPosition(Ray ray,out ResortWall hitWall,out Vector2 center){
  hitWall=null;center=Vector2.zero;if(!room)return false;float nearest=float.PositiveInfinity;
  foreach(var wall in room.GetComponentsInChildren<ResortWall>(true)){if(!wall.gameObject.activeInHierarchy)continue;
   var local=new Ray(wall.transform.InverseTransformPoint(ray.origin),wall.transform.InverseTransformVector(ray.direction));
   if(Mathf.Abs(local.direction.z)<.00001f)continue;float d=-local.origin.z/local.direction.z;if(d<0||d>nearest)continue;
   var p=local.GetPoint(d);if(Mathf.Abs(p.x)>wall.width/2+.02f||Mathf.Abs(p.y)>wall.height/2+.02f)continue;
   // Pick the nearest wall first; an invalid overlap must never place through it on another wall.
   nearest=d;hitWall=wall;center=new Vector2(p.x,p.y);
  }
  if(!hitWall)return false;
  return hitWall.Fit(center.x,center.y,windowWidth,windowHeight,out center,movingWindow?movingWindow.opening:null,doorWindow);
 }
 void ProcessWindowPointer(Vector2 pos,bool clicked){
  RefreshWindowPreview();bool valid=FindWindowPosition(cam.ScreenPointToRay(pos),out var wall,out var center)&&!OverUI(pos);
  foreach(var r in preview.GetComponentsInChildren<Renderer>())r.enabled=valid;
  if(!valid){if(clicked)message=global::Seaside.LocalizedText.Get("dde0542640075cfe");return;}
  preview.transform.SetPositionAndRotation(wall.transform.TransformPoint(new Vector3(center.x,center.y,0)),wall.transform.rotation);
  preview.transform.localScale=wall.transform.lossyScale;
  if(clicked){Remember();var opening=new WindowOpening{door=doorWindow,glassDoor=glassDoorWindow,slidingDoor=slidingDoorWindow,panoramic=panoramicWindow,wall=wall.index,x=center.x,y=center.y,width=windowWidth,height=windowHeight,anchored=room.GetComponentInChildren<ResortBuilding>(true)!=null&&!wall.GetComponent<InteriorWallIdentity>(),anchor=room.transform.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(center.x,center.y,0)))};if(movingWindow){var previous=movingWindow.wall;previous.openings.Remove(movingWindow.opening);if(previous!=wall)previous.RebuildOpeningSegments();}wall.openings.Add(opening);wall.RebuildOpeningSegments();Cancel();holdWallsAfterOpening=true;foreach(var handle in wall.GetComponentsInChildren<WindowHandle>(true))if(handle.opening==opening)selectedWindow=handle;selectionDepth=SelectionDepth.Item;browseCatalog=true;sidebarTab=1;sidebarSelection=SidebarSelectionKey();RefreshCutaway();message=global::Seaside.LocalizedText.Get("cc73a2a84ecc50a8");}
 }
 void DeleteWindow(){if(!selectedWindow)return;Remember();var wall=selectedWindow.wall;wall.openings.Remove(selectedWindow.opening);selectedWindow=null;wall.RebuildOpeningSegments();if(room)SelectStorey(activeLevel);message=global::Seaside.LocalizedText.Get("0685f5ffb763a07f");}
 void MoveWindow(){if(!selectedWindow)return;var wall=selectedWindow.wall;var opening=selectedWindow.opening;var handle=selectedWindow;if(!room)EnterRoom(wall.transform.parent.gameObject);ChooseWindow(opening.panoramic,opening.door,opening.glassDoor,opening.slidingDoor);movingWindow=handle;windowWidth=opening.width;windowHeight=opening.height;}
 bool DrawWindowUI(float x){
  if(tool!=12&&!selectedWindow)return false;
  if(tool==12){
   GUI.Label(new Rect(x,240,190,24),global::Seaside.LocalizedText.Get("25c523ebdb4745ca")+windowWidth.ToString("F2")+" m",small);
   windowWidth=FineSlider(new Rect(x,272,185,20),windowWidth,.6f,Mathf.Max(movingWindow?movingWindow.opening.width:0,(panoramicWindow||slidingDoorWindow)?10:3.8f));
   GUI.Label(new Rect(x,305,190,24),global::Seaside.LocalizedText.Get("0ebcf84b55613681")+windowHeight.ToString("F2")+" m",small);
   windowHeight=FineSlider(new Rect(x,337,185,20),windowHeight,.6f,Mathf.Max(movingWindow?movingWindow.opening.height:0,doorWindow?3.8f:panoramicWindow?3.5f:2.8f));
   GUI.Label(new Rect(x,378,190,100),global::Seaside.LocalizedText.Get("b26952035bd1743d"),small);
  }else{
   GUI.Label(new Rect(x,245,190,60),global::Seaside.LocalizedText.Get("0319f828aac95486")+selectedWindow.opening.width.ToString("F2")+" × "+selectedWindow.opening.height.ToString("F2")+" m",small);
   if(GUI.Button(new Rect(x,325,190,36),global::Seaside.LocalizedText.Get("5aaeb665f0c2d860"),button))MoveWindow();
   if(GUI.Button(new Rect(x,373,190,36),global::Seaside.LocalizedText.Get("627996345f91d332"),button))DeleteWindow();
  }
  return true;
 }
}
}
