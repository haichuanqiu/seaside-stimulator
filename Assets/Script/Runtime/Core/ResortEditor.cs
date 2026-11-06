using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Seaside {
public partial class ResortEditor:MonoBehaviour,ISerializationCallbackReceiver {
 [SerializeField,HideInInspector] List<Placed> objects=new List<Placed>(); readonly Stack<string> history=new Stack<string>();
 Vector2 pendingOrbit;float pendingZoom; Vector2 pointerPosition;bool pointerAvailable,placementClick; Camera cam;GameObject preview;[NonSerialized] Placed selected;int tool=-1,category;float yaw,pitch,distance,rotation,scale=1,height;Vector3 target;bool snap=true,interior;string message="欢迎来到你的私人海岛", savePath;GUIStyle title,small,button;Font font;
 void Start(){Application.runInBackground=true;savePath=Path.Combine(Application.persistentDataPath,"seaside-layout.json");cam=Camera.main;if(!cam){cam=new GameObject("Resort Camera").AddComponent<Camera>();cam.tag="MainCamera";}font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Arial"},18);LoadInitialContent();UpdateCamera();}


 void Choose(int id){stairStart=stairHover=null;exteriorPlacementOwner=ExteriorContextOwner()?.data.uid;if(BrowsingHouseExterior&&(id==13||id==12||id==20||id==29||id==43||id==45)){message="房间体块和门窗请进入具体楼层后编辑";return;}if(!room){ReconcileSceneHierarchy();var scope=GraphNode(hierarchyFocus);var definition=ItemSystem.Preset(id);var kind=definition.presetKind!=ResortPresetKind.Item||IsContainer(id)?SceneNodeKind.Layer:SceneNodeKind.Item;if(scope!=null&&!SceneHierarchy.Accepts(scope.type,kind)){message="请进入区或合适的上层节点；物品内部不能放入特殊层级";return;}hierarchyPlacementParent=scope?.id;}boardwalkDown=boardwalkUp=false;if(room&&CurrentHouse().data.kind==BoardwalkGroupKind&&IsRoof(id)){message="请先进入一栋房屋的屋顶层，再放置屋顶";return;}selectedFloor=null;selectedBlock=null;housePlacementData=null;housePlacementBlocks=null;housePlacementWindows=null;if(id==13){ChooseBlock();return;}if(id==12||id==20||id==29||id==43||id==45){ChooseWindow(id==20,id==29||id==43||id==45,id==43,id==45);return;}selectedWindow=null;if(room!=null&&IsRoof(id)){var house=CurrentHouse();if(house!=null)SelectStorey(Layers(house.data).Count-1);height=FurnitureHeight;}if(room!=null&&(id==5||id==6||id==7||id==11||id==14||id==31))height=FurnitureHeight;if(ItemSystem.Has(id,ItemFeatures.WaterSurface))height=WaterPropPlacement.SurfaceY;tool=id;selected=null;if(preview)Destroy(preview);preview=CreatePlacementPreview(id);preview.AddComponent<PlacementPreview>();preview.name=ResortGeometry.Names[id]+"（摆放预览）";ApplyRoof(preview);foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;rotation=0;scale=1;if(id==44){holdWallsAfterOpening=true;RefreshCutaway();message="指向墙面摆放壁灯 · 自动贴墙并保留鼠标高度 · 右键放下";return;}message=id==4?"左键放置贝塞尔栈道 · 点击 Key 编辑位置 / 控制柄":"移动预览，右键单击放下 · 右键拖动环绕 · Esc 取消";}
 void Cancel(){stairStart=stairHover=null;movingWindow=null;if(roomPlanMode)ExitRoomPlan();exteriorPlacementOwner=null;EndPositionEdit();slideCurveEditor=null;EndHierarchyReposition();boardwalkDown=boardwalkUp=false;selectedFloor=null;selectedBlock=null;housePlacementData=null;housePlacementBlocks=null;housePlacementWindows=null;pendingHouseCopy=null;selectedWindow=null;tool=-1;placementClick=false;rightPointerHeld=false;rightPointerDragged=false;if(preview)Destroy(preview);preview=null;}
 void ApplyZoom(float delta){distance=Mathf.Clamp(distance*Mathf.Exp(delta*.07f),8,1000);}
 void UpdateCamera(){AnimateCamera();RefreshCutaway();RefreshFloorVisuals();}
 float UIScale=>Mathf.Min(Screen.width/1440f,Screen.height/900f); bool OverUI(Vector2 p){if(houseAiOpen||presetLibrary)return true;if(presetWorkshop){p/=UIScale;return p.y>Screen.height/UIScale-100||p.y<54||p.x<274||p.x>Screen.width/UIScale-290;}p/=UIScale;return (room&&p.y>Screen.height/UIScale-145&&p.y<Screen.height/UIScale-92)||p.y>Screen.height/UIScale-88||p.y<42||p.x<274||p.x>Screen.width/UIScale-250;}
 void LateUpdate(){ApplyShadowProfile();if(roomPlanMode||presetWorkshop)return;WaterPropFloat.SetViewer(walkMode&&walkBody?walkBody.transform:null,walkMode&&(walkPaused||walkInventory));SyncOwnedTransforms();SyncGraphTransforms();if(positionHandle<0){RefreshBezierBranches();RefreshBezierAnchorBindings();RefreshRoomClipping();NegativeSpaceSystem.Refresh();}ApplyHierarchyPrimitives();RefreshSelectionVisual();}
 void Update(){if(roomPlanMode){TickRoomPlan();return;}if(presetWorkshop){TickPresetWorkshop();return;}if(presetLibrary||houseAiOpen)return;UpdateDistanceFog();TickYacht();if(walkMode){UpdateWalk();return;}if(Mouse.current==null||Keyboard.current==null)return;var m=Mouse.current;var k=Keyboard.current;Vector2 pos=pointerAvailable?pointerPosition:m.position.ReadValue();bool clicked=placementClick;placementClick=false;bool over=OverUI(pos);
 yaw+=pendingOrbit.x*.25f;pitch=Mathf.Clamp(pitch+pendingOrbit.y*.2f,15,82);pendingOrbit=Vector2.zero;ApplyZoom(pendingZoom);pendingZoom=0;
 Vector3 move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));target+=Quaternion.Euler(0,yaw,0)*move*Time.deltaTime*distance*.28f;UpdateCamera();
 if(k.escapeKey.wasPressedThisFrame)HierarchyBack();if(k.rKey.wasPressedThisFrame&&selectedBlock!=null)RotateRoomBlock(selectedBlock.rotation + 15);else if(k.rKey.wasPressedThisFrame){rotation+=15;if(selectionDepth==SelectionDepth.Item&&selected!=null&&selectedBlock==null&&!(selectedFloor&&IsBuilding(selected.data))){Remember();selected.data.rotation+=15;selected.go.transform.rotation=Quaternion.Euler(0,selected.data.rotation,0);}}
 if(k.deleteKey.wasPressedThisFrame){if(!room&&!hierarchyLegacy&&GraphNode(hierarchySelection)!=null)DeleteGraphNode(GraphNode(hierarchySelection));else if(selectionDepth==SelectionDepth.Item)Delete();}if(k.zKey.wasPressedThisFrame&&k.ctrlKey.isPressed)UndoHierarchy();
 ProcessPointer(pos,clicked);
 }
 // GUI and world picking share the same Game-view coordinates, including editor scaling.
 void ProcessPointer(Vector2 pos,bool clicked){

 if(hierarchyReposition){TickHierarchyReposition(pos);return;}
 if(tool==4){ProcessBoardwalkPointer(pos);return;}
 bool over=OverUI(pos);
 if(tool==12){ProcessWindowPointer(pos,clicked);return;}if(tool==13){ProcessBlockPointer(pos,clicked);return;}
 if(preview){
 if(CrossFloorStairTool){ProcessCrossFloorStair(pos,clicked);return;}
 if(tool==44){ProcessWallLampPointer(pos,clicked);return;}
 var plane=new Plane(Vector3.up,new Vector3(0,height,0));
 bool valid=plane.Raycast(cam.ScreenPointToRay(pos),out float d)&&!over;
 // Keep the preview root active: hiding its renderers cannot strand an inactive object.
 preview.SetActive(true);
 foreach(var renderer in preview.GetComponentsInChildren<Renderer>(true))renderer.enabled=valid;
 if(!valid)return;
 var p=cam.ScreenPointToRay(pos).GetPoint(d);
 if(tool==30){var hits=Physics.RaycastAll(cam.ScreenPointToRay(pos),400,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));bool found=false;foreach(var hit in hits){if(hit.collider.GetComponentInParent<PlacementPreview>()||hit.normal.y<.6f)continue;var solid=hit.collider.GetComponent<CuttableSolid>();if(!solid||solid.axis!=CutAxis.Y)continue;p=hit.point;found=true;break;}if(!found){foreach(var renderer in preview.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;return;}}
 if(snap){p.x=Mathf.Round(p.x*2)/2;p.z=Mathf.Round(p.z*2)/2;}
 preview.transform.SetPositionAndRotation(p,Quaternion.Euler(0,rotation,0));
 preview.transform.localScale=Vector3.one*scale;
 if(clicked){Remember();if(pendingHouseCopy!=null){float factor=scale/Mathf.Max(.0001f,pendingHouseCopyScale);float delta=rotation-pendingHouseCopyRotation;var offset=p-Quaternion.Euler(0,delta,0)*(pendingHouseCopyOrigin*factor);InstantiateCompositePreset(tool,offset,delta,factor,pendingHouseCopy,true);}else Add(tool,p,rotation,scale,IsBuilding(tool)?CloneOpenings(housePlacementWindows):null,IsBuilding(tool)?CloneBlocks(housePlacementBlocks):null,housePlacementData);FinishPlacement(objects[objects.Count-1]);}
}else if(!over&&clicked){PickHierarchy(pos);} } void Delete(){if(SelectedInteriorWall!=null){DeleteInteriorWall();return;}if(DeleteGeneratedWall())return;if(!StructureScope&&selected!=null&&selectedBlock==null&&!selectedWindow&&!selectedFloor){ReconcileSceneHierarchy();var node=PlacedNode(selected.data.uid);if(node!=null){DeleteGraphNode(node);return;}}if(StructureScope){message="请进入结构层级后选择具体墙体、地板或物品";return;}if(selectedWindow){DeleteWindow();return;}if(selected==null)return;if(selectedBlock!=null){Remember();var house=selected;house.data.blocks.Remove(selectedBlock);selectedBlock=null;parentRoomBlock=null;RebuildHouseEnvelope(house);InitializeFloors(house);if(houseBuildMode)SelectBuildStorey(house,Mathf.Clamp(activeLevel,0,ActualLayers(house.data).Count-1));else SelectStorey(activeLevel);message="已删除选中房间体块";return;}if(selectedFloor&&IsBuilding(selected.data)){message="此地板由房间体块生成，请编辑对应房间体块";return;}Remember();var removed=selected;objects.Remove(removed);if(IsContainer(removed.data)){foreach(var child in new List<Placed>(objects))if(child.data.owner==removed.data.uid){objects.Remove(child);child.go.SetActive(false);Destroy(child.go);}}if(room==removed.go)ExitRoom();Destroy(removed.go);selected=null;if(room)SelectStorey(activeLevel);message="物品已删除";}
 void OnGUI(){if(font==null)return;if(walkMode){DrawWalkGUI();return;}var previousMatrix=GUI.matrix;GUI.matrix=Matrix4x4.identity;var ev=Event.current;if(ev.type==EventType.MouseDown||ev.type==EventType.MouseUp)parameterGesture=false;pointerPosition=new Vector2(ev.mousePosition.x,Screen.height-ev.mousePosition.y);pointerAvailable=true;if(roomPlanMode)HandleRoomPlanPointer(ev);else if(presetWorkshop)HandlePresetPointer(ev.type,ev.button,pointerPosition,ev.delta);else if(!presetLibrary&&!houseAiOpen)HandlePointerEvent(ev.type,ev.button,pointerPosition,ev.delta);if(!roomPlanMode&&ev.type==EventType.MouseDrag&&ev.button==1&&!OverUI(pointerPosition))ev.Use();if(!roomPlanMode&&!presetWorkshop&&ev.type==EventType.ScrollWheel&&!OverUI(pointerPosition)){pendingZoom+=ev.delta.y;ev.Use();}GUI.matrix=Matrix4x4.Scale(Vector3.one*UIScale);float viewWidth=Screen.width/UIScale,viewHeight=Screen.height/UIScale;if(title==null){title=new GUIStyle(GUI.skin.label){font=font,fontSize=25,normal={textColor=new Color(.93f,.91f,.82f)}};small=new GUIStyle(GUI.skin.label){font=font,fontSize=13,wordWrap=true,normal={textColor=new Color(.67f,.8f,.77f)}};button=new GUIStyle(GUI.skin.button){font=font,fontSize=14,fixedHeight=36};}GUI.skin.font=font;GUI.color=Color.white;if(roomPlanMode){DrawRoomPlan(viewWidth,viewHeight);GUI.matrix=previousMatrix;return;}if(houseAiOpen){DrawHouseAi(viewWidth,viewHeight);GUI.matrix=previousMatrix;return;}if(presetWorkshop){DrawPresetWorkshop(viewWidth,viewHeight);GUI.matrix=previousMatrix;return;}if(presetLibrary){DrawPlayerPresetLibrary(viewWidth,viewHeight);GUI.matrix=previousMatrix;return;}DrawBezierWorldKeys();DrawCrossFloorStair();DrawYachtKeys();DrawEntrancePlacementAnchor();DrawPositionHandles();
 DrawHierarchyPath();Panel(new Rect(0,0,viewWidth,88));GUI.Label(new Rect(24,13,450,35),"珊瑚湾  /  CORAL ATELIER",title);GUI.Label(new Rect(25,51,600,25),"海岛度假村设计工坊    ·    私享一片蔚蓝",small);
 if(StudioMode)DrawPresetStudioToolbar(viewWidth);else{
  if(GUI.Button(new Rect(viewWidth-560,24,113,36),"我的预设",button)){Cancel();presetLibrary=true;}
  if(GUI.Button(new Rect(viewWidth-435,24,113,36),"Walk In 漫游",button))EnterWalk();
  if(GUI.Button(new Rect(viewWidth-310,24,88,36),"保存布局",button))SaveLayout("已保存至 "+savePath);
  if(GUI.Button(new Rect(viewWidth-210,24,88,36),"读取布局",button))LoadSavedLayout();
  if(GUI.Button(new Rect(viewWidth-110,24,88,36),"撤销",button)){UndoHierarchy();}
 }
 Panel(new Rect(12,100,250,viewHeight-154));DrawSidebar();
 if(!houseBuildMode)GUI.Label(new Rect(28,viewHeight-119,220,65),"右键拖动  环绕视角\nW A S D  平移 · 滚轮缩放\nR 旋转 · Delete 删除\nCtrl+Z 撤销 · Esc 取消",small);
 Panel(new Rect(viewWidth-238,100,226,viewHeight-154));float x=viewWidth-220;DrawEditableHierarchyTitle(x);
 snap=GUI.Toggle(new Rect(x,163,200,26),snap,"  半米网格吸附");GUI.Label(new Rect(x,196,195,26),"当前选择 · 参数与操作",small);

 if(!DrawSceneGraphInspector(x)&&!DrawYachtInspector(x)&&!DrawBezierInspector(x)&&!DrawInteriorWallInspector(x)&&!DrawRoomBlockInspector(x)&&!DrawStructureInspector(x)&&!DrawHierarchyInspector(x)&&!DrawWindowUI(x)&&!DrawBlockUI(x)&&!DrawSelectedInspector(x)){GUI.Label(new Rect(x,240,195,25),"摆放高度  "+height.ToString("F2")+" m",small);height=FineSlider(new Rect(x,272,185,20),height,-.1f,45,true);
 GUI.Label(new Rect(x,320,195,25),"预览尺寸  "+scale.ToString("F2"),small);scale=FineSlider(new Rect(x,354,185,20),scale,.4f,2);}
 GUI.Label(new Rect(x,viewHeight-105,190,45),"左侧选择对象与层级"+"\n右侧调整当前对象参数",small);
 Panel(new Rect(0,viewHeight-40,viewWidth,40));GUI.Label(new Rect(22,viewHeight-31,viewWidth-40,30),message+"     /     "+HierarchyItemCount+" 件物品",small);GUI.matrix=previousMatrix;
 }
 static Texture2D panel;void Panel(Rect r){if(!panel){panel=new Texture2D(1,1);panel.SetPixel(0,0,new Color(.035f,.13f,.14f,.95f));panel.Apply();}GUI.DrawTexture(r,panel);}
}
}
