using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Seaside {
public partial class ResortEditor:MonoBehaviour {
 [SerializeField,HideInInspector] List<Placed> objects=new List<Placed>(); readonly Stack<string> history=new Stack<string>();
 Vector2 pendingOrbit;float pendingZoom; Vector2 pointerPosition;bool pointerAvailable,placementClick; Camera cam;GameObject preview;[NonSerialized] Placed selected;int tool=-1,category;float yaw=35,pitch=47,distance=86,rotation,scale=1,height=1.1f;Vector3 target=new Vector3(0,0,5);bool snap=true,interior;string message="欢迎来到你的私人海岛", savePath;GUIStyle title,small,button;Font font;
 void Start(){Application.runInBackground=true;savePath=Path.Combine(Application.persistentDataPath,"seaside-layout.json");cam=Camera.main; if(!cam){cam=new GameObject("Resort Camera").AddComponent<Camera>();cam.tag="MainCamera";}cam.fieldOfView=48;cam.nearClipPlane=.1f;cam.farClipPlane=600;cam.backgroundColor=new Color(.63f,.83f,.85f);cam.clearFlags=CameraClearFlags.SolidColor;
 font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Arial"},18);BuildWorld();Demo();foreach(var p in objects)InitializeFloors(p);UpdateCamera();}
 void BuildWorld(){var env=new GameObject("Lagoon environment").transform;var sand=ResortGeometry.Mat("#E8D8AF");var sea=ResortGeometry.Mat("#147D89",.8f);var shallows=new Material(Shader.Find("Seaside/Lagoon"));
 ResortGeometry.Part(env,"Deep ocean",new Vector3(0,-1.7f,0),new Vector3(450,.1f,450),sea);ResortGeometry.Part(env,"Lagoon",new Vector3(0,-.18f,0),new Vector3(115,.25f,110),shallows,PrimitiveType.Sphere);
 ResortGeometry.Part(env,"Beach island",new Vector3(0,-1.1f,25),new Vector3(49,5,36),sand,PrimitiveType.Sphere);
 var grass=ResortGeometry.Mat("#82A876");ResortGeometry.Part(env,"Island garden",new Vector3(-3,.1f,29),new Vector3(35,3,23),grass,PrimitiveType.Sphere);
 UnityEngine.Random.InitState(248);for(int i=0;i<19;i++){var tree=ResortGeometry.Create(9);tree.transform.SetParent(env);tree.transform.position=new Vector3(UnityEngine.Random.Range(-18f,18f),1.5f,UnityEngine.Random.Range(23f,36f));tree.transform.localScale=Vector3.one*UnityEngine.Random.Range(.7f,1.3f);}
 var rock=ResortGeometry.Mat("#83958B");for(int i=0;i<14;i++)ResortGeometry.Part(env,"Shore rock",new Vector3(UnityEngine.Random.Range(-24f,24f),.3f,UnityEngine.Random.Range(35f,42f)),new Vector3(3,3,4)*UnityEngine.Random.Range(.6f,1.5f),rock,PrimitiveType.Sphere);
 for(int i=0;i<50;i++){var ripple=ResortGeometry.Part(env,"Lagoon glint",new Vector3(UnityEngine.Random.Range(-49f,49f),.015f,UnityEngine.Random.Range(-39f,39f)),new Vector3(UnityEngine.Random.Range(.3f,1.2f),.012f,.025f),ResortGeometry.Mat("#A0E7D8",.7f));Destroy(ripple.GetComponent<Collider>());}
 var sun=FindFirstObjectByType<Light>();if(!sun)sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(48,-32,0);sun.intensity=1.15f;sun.color=new Color(1,.94f,.82f);sun.shadows=LightShadows.Soft;RenderSettings.ambientLight=new Color(.63f,.76f,.76f);RenderSettings.fog=true;RenderSettings.fogColor=cam.backgroundColor;RenderSettings.fogDensity=.0022f;}
 void Demo(){CreateDemoBoardwalks();for(int i=0;i<3;i++){float z=DemoRowZ(i);for(int s=-1;s<=1;s+=2){Add(0,new Vector3(s*11,1.1f,z),s*15,1);Add(1,new Vector3(s*17,1.35f,z),0,.8f);Add(3,new Vector3(s*11,1.5f,z-5.5f),0,1);}}Add(2,new Vector3(-17,1.1f,4),-60,1);for(int i=0;i<4;i++){Add(8,new Vector3(7+i*2,1.35f,20),180,1);if(i%2==0)Add(10,new Vector3(7+i*2,1.4f,22),0,1);}ConfigureDefaultConnections();foreach(var house in new List<Placed>(objects))if(house.data.kind==0)AlignDefaultHouseDoor(house); }
 void Choose(int id){boardwalkDown=boardwalkUp=false;if(room&&CurrentHouse().data.kind==BoardwalkGroupKind&&IsRoof(id)){message="请先进入一栋房屋的屋顶层，再放置屋顶";return;}selectedFloor=null;selectedBlock=null;housePlacementData=null;housePlacementBlocks=null;housePlacementWindows=null;if(id==13){ChooseBlock();return;}if(id==12||id==20||id==29){ChooseWindow(id==20,id==29);return;}selectedWindow=null;if(room!=null&&IsRoof(id)){var house=CurrentHouse();if(house!=null)SelectStorey(Layers(house.data).Count-1);height=FurnitureHeight;}if(room!=null&&(id==5||id==6||id==7||id==11||id==14||id==31))height=FurnitureHeight;tool=id;selected=null;if(preview)Destroy(preview);preview=ResortGeometry.Create(id);preview.AddComponent<PlacementPreview>();preview.name=ResortGeometry.Names[id]+"（摆放预览）";ApplyRoof(preview);foreach(var c in preview.GetComponentsInChildren<Collider>())c.enabled=false;rotation=0;scale=1;message=id==4?"左键放置贝塞尔栈道 · 点击 Key 编辑位置 / 控制柄":"移动预览，右键单击放下 · 右键拖动环绕 · Esc 取消";}
 void Cancel(){EndPositionEdit();slideCurveEditor=null;EndHierarchyReposition();boardwalkDown=boardwalkUp=false;selectedFloor=null;selectedBlock=null;housePlacementData=null;housePlacementBlocks=null;housePlacementWindows=null;selectedWindow=null;tool=-1;placementClick=false;rightPointerHeld=false;rightPointerDragged=false;if(preview)Destroy(preview);preview=null;}
 void ApplyZoom(float delta){distance=Mathf.Clamp(distance*Mathf.Exp(delta*.07f),8,130);}
 void UpdateCamera(){AnimateCamera();RefreshCutaway();RefreshFloorVisuals();}
 float UIScale=>Mathf.Min(Screen.width/1440f,Screen.height/900f); bool OverUI(Vector2 p){p/=UIScale;return (room&&p.y>Screen.height/UIScale-145&&p.y<Screen.height/UIScale-92)||p.y>Screen.height/UIScale-88||p.y<42||p.x<274||p.x>Screen.width/UIScale-250;}
 void LateUpdate(){SyncOwnedTransforms();RefreshBezierBranches();RefreshBezierAnchorBindings();RefreshRoomClipping();NegativeSpaceSystem.Refresh();RefreshSelectionVisual();}
 void Update(){if(walkMode){UpdateWalk();return;}if(Mouse.current==null||Keyboard.current==null)return;var m=Mouse.current;var k=Keyboard.current;Vector2 pos=pointerAvailable?pointerPosition:m.position.ReadValue();bool clicked=placementClick;placementClick=false;bool over=OverUI(pos);
 yaw+=pendingOrbit.x*.25f;pitch=Mathf.Clamp(pitch+pendingOrbit.y*.2f,15,82);pendingOrbit=Vector2.zero;ApplyZoom(pendingZoom);pendingZoom=0;
 Vector3 move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));target+=Quaternion.Euler(0,yaw,0)*move*Time.deltaTime*distance*.28f;UpdateCamera();
 if(k.escapeKey.wasPressedThisFrame)HierarchyBack();if(k.rKey.wasPressedThisFrame){rotation+=15;if(selectionDepth==SelectionDepth.Item&&selected!=null&&selectedBlock==null&&!(selectedFloor&&selected.data.kind==0)){Remember();selected.data.rotation+=15;selected.go.transform.rotation=Quaternion.Euler(0,selected.data.rotation,0);}}
 if(k.deleteKey.wasPressedThisFrame&&selectionDepth==SelectionDepth.Item)Delete();if(k.zKey.wasPressedThisFrame&&k.ctrlKey.isPressed)UndoHierarchy();
 ProcessPointer(pos,clicked);
 }
 // GUI and world picking share the same Game-view coordinates, including editor scaling.
 void ProcessPointer(Vector2 pos,bool clicked){
 if(hierarchyReposition){TickHierarchyReposition(pos);return;}
 if(tool==4){ProcessBoardwalkPointer(pos);return;}
 bool over=OverUI(pos);
 if(tool==12){ProcessWindowPointer(pos,clicked);return;}if(tool==13){ProcessBlockPointer(pos,clicked);return;}
 if(preview){
 var plane=new Plane(Vector3.up,new Vector3(0,height,0));
 bool valid=plane.Raycast(cam.ScreenPointToRay(pos),out float d)&&!over;
 // Keep the preview root active: hiding its renderers cannot strand an inactive object.
 preview.SetActive(true);
 foreach(var renderer in preview.GetComponentsInChildren<Renderer>(true))renderer.enabled=valid;
 if(!valid)return;
 var p=cam.ScreenPointToRay(pos).GetPoint(d);
 if(tool==30){var hits=Physics.RaycastAll(cam.ScreenPointToRay(pos),400,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));bool found=false;foreach(var hit in hits){if(hit.collider.GetComponentInParent<PlacementPreview>()||hit.normal.y<.6f)continue;var solid=hit.collider.GetComponent<CuttableSolid>();if(!solid||solid.axis!=CutAxis.Y)continue;p=hit.point;found=true;break;}if(!found){foreach(var renderer in preview.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;return;}}
 if(snap){p.x=Mathf.Round(p.x*2)/2;p.z=Mathf.Round(p.z*2)/2;}
 if(room!=null&&(tool==5||tool==6||tool==7||tool==11)){var local=room.transform.InverseTransformPoint(p);if(!RoomContains(local)){foreach(var r in preview.GetComponentsInChildren<Renderer>(true))r.enabled=false;return;}}preview.transform.SetPositionAndRotation(p,Quaternion.Euler(0,rotation,0));
 preview.transform.localScale=Vector3.one*scale;
 if(clicked){Remember();Add(tool,p,rotation,scale,tool==0?CloneOpenings(housePlacementWindows):null,tool==0?CloneBlocks(housePlacementBlocks):null,housePlacementData);FinishPlacement(objects[objects.Count-1]);}
}else if(!over&&clicked){PickHierarchy(pos);} } void Delete(){if(StructureScope){message="请进入结构层级后选择具体墙体、地板或物品";return;}if(selectedWindow){DeleteWindow();return;}if(selected==null)return;if(selectedBlock!=null){Remember();selected.data.blocks.Remove(selectedBlock);selectedBlock=null;selected.go.GetComponent<ResortBuilding>().Rebuild();InitializeFloors(selected);SelectStorey(activeLevel);message="已删除选中房间体块";return;}if(selectedFloor&&selected.data.kind==0){message="此地板由房间体块生成，请编辑对应房间体块";return;}Remember();var removed=selected;objects.Remove(removed);if(IsContainer(removed.data.kind)){foreach(var child in new List<Placed>(objects))if(child.data.owner==removed.data.uid){objects.Remove(child);child.go.SetActive(false);Destroy(child.go);}}if(room==removed.go)ExitRoom();Destroy(removed.go);selected=null;if(room)SelectStorey(activeLevel);message="物品已删除";}
 void OnGUI(){if(font==null)return;if(walkMode){DrawWalkGUI();return;}var previousMatrix=GUI.matrix;GUI.matrix=Matrix4x4.identity;var ev=Event.current;if(ev.type==EventType.MouseDown||ev.type==EventType.MouseUp)parameterGesture=false;pointerPosition=new Vector2(ev.mousePosition.x,Screen.height-ev.mousePosition.y);pointerAvailable=true;HandlePointerEvent(ev.type,ev.button,pointerPosition,ev.delta);if(ev.type==EventType.MouseDrag&&ev.button==1&&!OverUI(pointerPosition))ev.Use();if(ev.type==EventType.ScrollWheel&&!OverUI(pointerPosition)){pendingZoom+=ev.delta.y;ev.Use();}GUI.matrix=Matrix4x4.Scale(Vector3.one*UIScale);float viewWidth=Screen.width/UIScale,viewHeight=Screen.height/UIScale;if(title==null){title=new GUIStyle(GUI.skin.label){font=font,fontSize=25,normal={textColor=new Color(.93f,.91f,.82f)}};small=new GUIStyle(GUI.skin.label){font=font,fontSize=13,wordWrap=true,normal={textColor=new Color(.67f,.8f,.77f)}};button=new GUIStyle(GUI.skin.button){font=font,fontSize=14,fixedHeight=36};}GUI.skin.font=font;GUI.color=Color.white;DrawBezierWorldKeys();DrawEntrancePlacementAnchor();DrawPositionHandles();
 DrawHierarchyPath();Panel(new Rect(0,0,viewWidth,88));GUI.Label(new Rect(24,13,450,35),"珊瑚湾  /  CORAL ATELIER",title);GUI.Label(new Rect(25,51,600,25),"海岛度假村设计工坊    ·    私享一片蔚蓝",small);
 if(GUI.Button(new Rect(viewWidth-435,24,113,36),"Walk In 漫游",button))EnterWalk();
 if(GUI.Button(new Rect(viewWidth-310,24,88,36),"保存布局",button))SaveLayout("已保存至 "+savePath);
 if(GUI.Button(new Rect(viewWidth-210,24,88,36),"读取布局",button))LoadSavedLayout();
 if(GUI.Button(new Rect(viewWidth-110,24,88,36),"撤销",button))UndoHierarchy();
 Panel(new Rect(12,100,250,viewHeight-154));DrawSidebar();
 GUI.Label(new Rect(28,viewHeight-119,220,65),"右键拖动  环绕视角\nW A S D  平移 · 滚轮缩放\nR 旋转 · Delete 删除\nCtrl+Z 撤销 · Esc 取消",small);
 Panel(new Rect(viewWidth-238,100,226,viewHeight-154));float x=viewWidth-220;GUI.Label(new Rect(x,118,195,30),HierarchyTitle,title);
 snap=GUI.Toggle(new Rect(x,163,200,26),snap,"  半米网格吸附");GUI.Label(new Rect(x,196,195,26),"当前选择 · 参数与操作",small);

 if(!DrawBezierInspector(x)&&!DrawRoomBlockInspector(x)&&!DrawStructureInspector(x)&&!DrawHierarchyInspector(x)&&!DrawWindowUI(x)&&!DrawBlockUI(x)&&!DrawSelectedInspector(x)){GUI.Label(new Rect(x,240,195,25),"摆放高度  "+height.ToString("F2")+" m",small);height=FineSlider(new Rect(x,272,185,20),height,-.1f,45,true);
 GUI.Label(new Rect(x,320,195,25),"预览尺寸  "+scale.ToString("F2"),small);scale=FineSlider(new Rect(x,354,185,20),scale,.4f,2);}
 GUI.Label(new Rect(x,viewHeight-105,190,45),"左侧选择对象与层级"+"\n右侧调整当前对象参数",small);
 Panel(new Rect(0,viewHeight-40,viewWidth,40));GUI.Label(new Rect(22,viewHeight-31,viewWidth-40,30),message+"     /     "+objects.Count+" 件物品",small);GUI.matrix=previousMatrix;
 }
 static Texture2D panel;void Panel(Rect r){if(!panel){panel=new Texture2D(1,1);panel.SetPixel(0,0,new Color(.035f,.13f,.14f,.95f));panel.Apply();}GUI.DrawTexture(r,panel);}
}
}


















