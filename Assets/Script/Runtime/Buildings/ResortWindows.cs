using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool panoramicWindow,previewPanoramic,doorWindow,previewDoor;
 float windowWidth=2,windowHeight=1.4f,previewWidth=-1,previewHeight=-1;
 System.Collections.Generic.List<WindowOpening> housePlacementWindows;
 WindowHandle selectedWindow;
 Material windowPreviewMaterial;
 bool holdWallsAfterOpening;
 static System.Collections.Generic.List<WindowOpening> CloneOpenings(System.Collections.Generic.List<WindowOpening> source){
  var result=new System.Collections.Generic.List<WindowOpening>();if(source!=null)foreach(var o in source)result.Add(new WindowOpening{wall=o.wall,x=o.x,y=o.y,width=o.width,height=o.height,anchor=o.anchor,anchored=o.anchored,panoramic=o.panoramic,door=o.door,defaultEntranceDoor=o.defaultEntranceDoor});return result;
 }
 void BeginCopyOrMove(bool move){
  holdWallsAfterOpening=false;
  var source=selected;if(source==null)return;string exteriorOwner=ExteriorContextOwner()?.data.uid;var parent=ParentEditorLocation(NodeLocation(PlacedNode(source.data.uid)?.id));var definition=JsonUtility.FromJson<Item>(JsonUtility.ToJson(source.data));if(!move)definition.uid=System.Guid.NewGuid().ToString("N");var blocks=CloneBlocks(source.data.blocks);var openings=CloneOpenings(source.data.windows);int id=source.data.kind;float r=source.data.rotation,s=source.data.scale;
  if(parent!=null)NavigateToEditorLocation(parent);
  if(move){Remember();objects.Remove(source);if(room==source.go)ExitRoom();Destroy(source.go);}
  Choose(id);if(definition.generatedHouse||id==19&&definition.generatedStair.x>0){if(preview){preview.SetActive(false);Destroy(preview);}preview=CreatePlacedGeometry(id,definition);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(definition.assembly!=null&&id==ResortContentLibrary.PlayerAssemblyId){if(preview){preview.SetActive(false);Destroy(preview);}preview=AssemblyVisual.Create(definition.assembly);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(id==2&&definition.bezierKeys!=null&&definition.bezierKeys.Count>=2){if(preview)Destroy(preview);preview=BezierWaterSlide.Create(definition.bezierKeys,definition.pathWidth);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(id==4&&definition.bezierKeys!=null&&definition.bezierKeys.Count>=2){if(preview)Destroy(preview);preview=BezierBoardwalk.Create(definition.bezierKeys,definition.pathWidth);preview.AddComponent<PlacementPreview>();foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;}if(definition.preset==LagoonPalace.Key){if(preview)Destroy(preview);preview=LagoonPalace.Create();preview.AddComponent<PlacementPreview>();}rotation=r;scale=s;height=definition.position.y;housePlacementData=definition;exteriorPlacementOwner=exteriorOwner;
  if(id==0){housePlacementData=definition;housePlacementWindows=openings;housePlacementBlocks=blocks;if(blocks.Count>0)preview.AddComponent<ResortBuilding>().Initialize(blocks,openings,definition.interiorWalls);foreach(var wall in preview.GetComponentsInChildren<ResortWall>(true)){wall.openings=openings;wall.Rebuild();}foreach(var c in preview.GetComponentsInChildren<Collider>(true))c.enabled=false;}
 }
 void RebuildWindows(Placed house){foreach(var wall in house.go.GetComponentsInChildren<ResortWall>(true)){var id=wall.GetComponent<InteriorWallIdentity>();var partition=id?house.data.interiorWalls.Find(w=>w.uid==id.uid):null;if(id&&partition==null)continue;wall.openings=id?partition.openings:house.data.windows;wall.Rebuild();}}
 void ChooseWindow(bool panoramic=false,bool door=false){
  if(!room||CurrentHouse().data.kind!=0){message="先点击一栋水屋，再选择通透窗户";return;}
  Cancel();doorWindow=door;panoramicWindow=panoramic;if(door){windowWidth=1.3f;windowHeight=2.4f;}if(panoramic){windowWidth=3.4f;windowHeight=2.7f;}tool=12;selected=null;selectedWindow=null;
  if(!windowPreviewMaterial)windowPreviewMaterial=ResortGeometry.Mat("#57DAB7");
  RefreshWindowPreview();message="移到墙面预览 · 右键单击开窗 · 边缘自动限位，不跨拐角";
 }
 void RefreshWindowPreview(){
  if(preview&&previewDoor==doorWindow&&previewPanoramic==panoramicWindow&&Mathf.Approximately(previewWidth,windowWidth)&&Mathf.Approximately(previewHeight,windowHeight))return;
  if(preview)Destroy(preview);preview=ResortWall.Frame(windowWidth,windowHeight,windowPreviewMaterial,false,panoramicWindow,doorWindow);preview.name="通透窗户（墙面预览）";previewWidth=windowWidth;previewHeight=windowHeight;previewPanoramic=panoramicWindow;previewDoor=doorWindow;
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
  return hitWall.Fit(center.x,center.y,windowWidth,windowHeight,out center,null,doorWindow);
 }
 void ProcessWindowPointer(Vector2 pos,bool clicked){
  RefreshWindowPreview();bool valid=FindWindowPosition(cam.ScreenPointToRay(pos),out var wall,out var center)&&!OverUI(pos);
  foreach(var r in preview.GetComponentsInChildren<Renderer>())r.enabled=valid;
  if(!valid){if(clicked)message="无法开窗：请指向墙面空白处，避开已有窗户或减小尺寸";return;}
  preview.transform.SetPositionAndRotation(wall.transform.TransformPoint(new Vector3(center.x,center.y,0)),wall.transform.rotation);
  preview.transform.localScale=wall.transform.lossyScale;
  if(clicked){Remember();var opening=new WindowOpening{door=doorWindow,panoramic=panoramicWindow,wall=wall.index,x=center.x,y=center.y,width=windowWidth,height=windowHeight,anchored=room.GetComponent<ResortBuilding>()!=null&&!wall.GetComponent<InteriorWallIdentity>(),anchor=room.transform.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(center.x,center.y,0)))};wall.openings.Add(opening);wall.Rebuild();Cancel();holdWallsAfterOpening=true;foreach(var handle in wall.GetComponentsInChildren<WindowHandle>(true))if(handle.opening==opening)selectedWindow=handle;selectionDepth=SelectionDepth.Item;browseCatalog=true;sidebarTab=1;sidebarSelection=SidebarSelectionKey();RefreshCutaway();message="已放置门窗并保持完整墙面 · 可直接从左侧继续新增其他物品";}
 }
 void DeleteWindow(){if(!selectedWindow)return;Remember();var wall=selectedWindow.wall;wall.openings.Remove(selectedWindow.opening);selectedWindow=null;wall.Rebuild();if(room)SelectStorey(activeLevel);message="窗户已删除，墙面已补回";}
 void MoveWindow(){if(!selectedWindow)return;var wall=selectedWindow.wall;var opening=selectedWindow.opening;windowWidth=opening.width;windowHeight=opening.height;if(!room)EnterRoom(wall.transform.parent.gameObject);Remember();wall.openings.Remove(opening);selectedWindow=null;wall.Rebuild();ChooseWindow(opening.panoramic,opening.door);windowWidth=opening.width;windowHeight=opening.height;}
 bool DrawWindowUI(float x){
  if(tool!=12&&!selectedWindow)return false;
  if(tool==12){
   GUI.Label(new Rect(x,240,190,24),"窗宽  "+windowWidth.ToString("F2")+" m",small);
   windowWidth=FineSlider(new Rect(x,272,185,20),windowWidth,.6f,panoramicWindow?10:3.8f);
   GUI.Label(new Rect(x,305,190,24),"窗高  "+windowHeight.ToString("F2")+" m",small);
   windowHeight=FineSlider(new Rect(x,337,185,20),windowHeight,.6f,panoramicWindow?3.1f:2.8f);
   GUI.Label(new Rect(x,378,190,100),"窗框自动贴墙\n边缘自动限位，不跨拐角\n与已有窗户保持间距\n开窗时显示完整墙面",small);
  }else{
   GUI.Label(new Rect(x,245,190,60),"已选中通透窗户\n"+selectedWindow.opening.width.ToString("F2")+" × "+selectedWindow.opening.height.ToString("F2")+" m",small);
   if(GUI.Button(new Rect(x,325,190,36),"移动窗户",button))MoveWindow();
   if(GUI.Button(new Rect(x,373,190,36),"删除窗户 / 补回墙面",button))DeleteWindow();
  }
  return true;
 }
}
}
