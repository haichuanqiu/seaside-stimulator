using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool floorPreview,parameterGesture;FloorMembership selectedFloor;[NonSerialized] RoomBlock selectedBlock;
 [NonSerialized] Item housePlacementData;Vector2 layerScroll,inspectorScroll;float itemInspectorHeight=1550;
 static readonly Color[] layerColors={new Color(.3f,.78f,.7f),new Color(.96f,.65f,.27f),new Color(.54f,.6f,.95f),new Color(.9f,.43f,.59f),new Color(.69f,.83f,.3f),new Color(.32f,.72f,.94f)};
 static Color LayerColor(int id)=>id>0&&id<=layerColors.Length?layerColors[id-1]:Color.HSVToRGB(Mathf.Repeat(id*.6180339f,1),.55f,.92f);
 Placed FindItem(string id){if(string.IsNullOrEmpty(id))return null;foreach(var p in objects)if(p.data.uid==id)return p;return null;}

 void EnsureHouse(Placed house){
  house.data.Building.EnsureStoreys(house.go.transform.lossyScale.y);
 }
 int AutoStorey(Placed house,float localHeight){
  return house.data.Building.ResolveStorey(localHeight,house.go.transform.lossyScale.y);
 }
 int ClosestStorey(Placed house,float h)=>house.data.Building.ClosestStorey(h);
 Placed FloorOwner(Placed floor){
  var owner=FindItem(floor.data.owner);if(owner!=null&&IsContainer(owner.data))return owner;
  var node=PlacedNode(floor.data.uid);for(var parent=GraphNode(node?.parent);parent!=null;parent=GraphNode(parent.parent)){owner=FindItem(parent.placedUid);if(owner!=null&&IsContainer(owner.data))return owner;}
  if(node!=null)return null;
  if(!restoringLayout&&room){owner=CurrentHouse();if(owner!=null)return owner;}
  return null;
 }
 void InitializeFloors(Placed p){if(p.data.kind==MarinaKind){EnsureHouse(p);p.data.storeys[0].height=1.14f;SyncMarinaBerth();return;}if(p.data.kind==BoardwalkGroupKind){EnsureHouse(p);return;}if(p.data.kind==4){InitializeBoardwalk(p);return;}
  if(IsBuilding(p.data)){EnsureHouse(p);ApplyLayerGeometryOffsets(p);ApplyExteriorStructure(p);}
  if(!IsBuilding(p.data)&&p.data.kind!=14&&p.data.kind!=4){InitializeItemStorey(p);return;}
  var house=IsBuilding(p.data)?p:FloorOwner(p);if(house==null)return;EnsureHouse(house);
  if(!IsBuilding(p.data)){p.data.owner=house.data.uid;if(p.data.storey==0)p.data.storey=ViewingRoof(house)?RoofStoreyId:AutoStorey(house,house.go.transform.InverseTransformPoint(p.go.transform.position).y);}
  foreach(var solid in p.go.GetComponentsInChildren<CuttableSolid>(true)){
   if(solid.axis!=CutAxis.Y||!solid.gameObject.activeSelf)continue;
   var tag=solid.GetComponent<FloorMembership>();if(!tag)tag=solid.gameObject.AddComponent<FloorMembership>();
   var surface=solid.GetComponent<BuildingSurface>();var exterior=solid.GetComponent<HouseExteriorPart>();tag.owner=house.data.uid;tag.item=p.data.uid;tag.itemMember=!IsBuilding(p.data);tag.roof=surface&&surface.axis==1&&surface.sign>0;tag.exterior=IsBuilding(p.data)&&exterior&&exterior.kind!=HouseExteriorPartKind.Support;tag.seam=exterior&&exterior.kind==HouseExteriorPartKind.Seam;
   var mesh=solid.GetComponent<MeshFilter>().sharedMesh;var point=solid.transform.TransformPoint(new Vector3(0,mesh.bounds.max.y,0));tag.localHeight=house.go.transform.InverseTransformPoint(point).y;
   tag.key=IsBuilding(p.data)?(surface?surface.GeometryKey(house.go.transform):"base"):"item";
   tag.storey=IsBuilding(p.data)?(tag.exterior?house.data.baseStorey:ClosestStorey(house,tag.localHeight)):p.data.storey;
   foreach(var block in house.data.blocks)if(Mathf.Abs(block.origin.y-tag.localHeight)<.03f){tag.storey=block.storey;break;}
   if(tag.roof&&Mathf.Abs(tag.localHeight-RoofHeight(house.data))<.03f)tag.storey=RoofStoreyId;
   foreach(var change in house.data.floorOverrides)if(change.key==tag.key){tag.storey=change.storey;break;}
  }
  if(IsBuilding(p.data)){InitializeWallStoreys(p);var building=HouseBuilding(p);if(building)building.RemoveUnhostedOpenings();else p.data.windows.Clear();}
 }
 void RefreshFloorVisuals(){
  var owner=CurrentHouse();var layers=owner==null?null:Layers(owner.data);int shown=layers==null?0:Mathf.Clamp(activeLevel,0,layers.Count-1);
  foreach(var p in objects)foreach(var tag in p.go.GetComponentsInChildren<FloorMembership>(true)){
   bool previewing=interior&&floorPreview&&owner!=null&&tag.owner==owner.data.uid&&!HouseExteriorSurface(tag)&&!IsHouseExteriorMember(p,owner);int index=layers==null?0:layers.FindIndex(l=>l.id==tag.storey);index=Mathf.Max(0,index);
   bool visible=(!previewing||index<=shown)&&!(IsRoof(p.data.kind)&&interior&&floorPreview&&selectionDepth!=SelectionDepth.House&&owner!=null&&p.data.owner==owner.data.uid&&!IsHouseExteriorMember(p,owner)&&!ViewingRoof(owner));tag.Visual(visible,previewing&&!tag.wall&&!tag.itemMember&&index!=shown,LayerColor(tag.storey));if(tag.wall&&!visible){var wall=tag.GetComponent<ResortWall>();if(wall)wall.ShowFootprint(false);}
  }
 }
 void SelectStorey(int index){var owner=CurrentHouse();if(owner==null)return;var layers=Layers(owner.data);NavigateToEditorLocation(new EditorLocation{node=PlacedNode(owner.data.uid).id,scope=EditorScope.Storey,storey=layers[Mathf.Clamp(index,0,layers.Count-1)].id});}
 void SetStoreyEditorView(int index){houseExteriorView=false;interior=true;outdoorArea=false;parentRoomBlock=null;Cancel();selected=null;selectionDepth=SelectionDepth.Floor;browseCatalog=false;childrenScroll=Vector2.zero;selectedFloor=null;selectedBlock=null;floorPreview=true;SetLevel(index);}
 void AddStorey(){var house=CurrentHouse();if(house==null||house.data.kind==BoardwalkGroupKind)return;Remember();var layers=ActualLayers(house.data);int id=1;foreach(var l in layers)id=Mathf.Max(id,l.id+1);house.data.storeys.Add(new Storey{id=id,height=RoofHeight(house.data)});SelectStorey(layers.Count);}
 void RemoveTopStorey(Placed house){if(house.data.kind==BoardwalkGroupKind||house.data.storeys.Count<=1)return;Remember();var layers=ActualLayers(house.data);int removed=layers[layers.Count-1].id,replacement=layers[layers.Count-2].id;house.data.storeys.RemoveAll(l=>l.id==removed);if(house.data.baseStorey==removed)house.data.baseStorey=replacement;foreach(var b in house.data.blocks)if(b.storey==removed)b.storey=replacement;foreach(var wall in house.data.interiorWalls)if(wall.storey==removed)wall.storey=replacement;if(house.data.roomPlanLoosePoints!=null)foreach(var point in house.data.roomPlanLoosePoints)if(point.storey==removed)point.storey=replacement;foreach(var change in house.data.floorOverrides)if(change.storey==removed)change.storey=replacement;foreach(var p in objects)if(p.data.owner==house.data.uid&&p.data.storey==removed)p.data.storey=replacement;foreach(var p in objects)InitializeFloors(p);activeLevel=Mathf.Min(activeLevel,house.data.storeys.Count-1);}
 void AssignFloor(FloorMembership tag,int id){
  var house=FindItem(tag.owner);var item=FindItem(tag.item);if(house==null||item==null)return;Remember();
  if(!IsBuilding(item.data))item.data.storey=id;else {var change=house.data.floorOverrides.Find(v=>v.key==tag.key);if(change==null){change=new FloorOverride{key=tag.key};house.data.floorOverrides.Add(change);}change.storey=id;}
  InitializeFloors(item);message=tag.wall?global::Seaside.LocalizedText.Get("e00c3a86c2191bbb"):global::Seaside.LocalizedText.Get("0ffba45edfb955e6");
 }
 void BeginParameterChange(){if(!parameterGesture){Remember();parameterGesture=true;}}
 bool CanContinuePlacement(Placed p)=>p!=null&&housePlacementData==null&&!IsContainer(p.data)&&p.data.kind!=2&&p.data.kind!=4&&p.data.generator!=BezierStairs.Generator;
 void FinishPlacement(Placed p){
  if(!string.IsNullOrEmpty(pendingCompositeRoot)){
   string groupId=pendingCompositeRoot;pendingCompositeRoot=null;Cancel();hierarchyPlacementParent=null;NavigateToSceneNode(groupId);message=global::Seaside.LocalizedText.Get("dcb642c5f573b23b");return;
  }
  var exteriorOwner=ExteriorContextOwner();bool repeat=CanContinuePlacement(p);string parent=hierarchyPlacementParent;
  if(!repeat)Cancel();FinishGraphPlacement(p);
  if(exteriorOwner!=null)AssignHouseExterior(p,exteriorOwner,!repeat);else if(!repeat)NavigateToPlacedItem(p);
  if(repeat){hierarchyPlacementParent=parent;selected=null;selectedFloor=null;selectedBlock=null;selectedWindow=null;message=global::Seaside.LocalizedText.Get("796fb5692883f286")+ResortGeometry.Names[p.data.kind]+global::Seaside.LocalizedText.Get("d6549605f0120a38");}
  else message=global::Seaside.LocalizedText.Get("d24eda3719820bf8");
 }
 bool DrawSelectedInspector(float x){
  if(selected==null||preview||selectedWindow)return false;
  selectedInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(160,Screen.height/UIScale-300)),selectedInspectorScroll,new Rect(0,235,185,itemInspectorHeight));
  bool drawn=DrawSelectedInspectorContent(0);GUI.EndScrollView();return drawn;
 }
 bool DrawSelectedInspectorContent(float x){
  if(selected==null||preview||selectedWindow)return false;
  var item=selected;bool block=selectedBlock!=null;
  bool editable=!(selectedFloor&&IsBuilding(item.data));if(editable){float h=block?room.transform.TransformPoint(selectedBlock.origin).y:item.data.position.y;
  GUI.Label(new Rect(x,240,190,24),global::Seaside.LocalizedText.Get("fff40f9009295081")+h.ToString("F2")+" m",small);float nextHeight=FineSlider(new Rect(x,272,185,20),h,-.1f,100,!block);
  GUI.Label(new Rect(x,314,190,24),block?global::Seaside.LocalizedText.Get("3894f49be7c5d3f4"):global::Seaside.LocalizedText.Get("5e98582cce8f23b2")+item.data.rotation.ToString("F0")+"°",small);float currentAngle=block?selectedBlock.size.x:Mathf.Repeat(item.data.rotation,360);float nextAngle=FineSlider(new Rect(x,346,185,20),currentAngle,block?2:0,block?10:360);
  GUI.Label(new Rect(x,382,190,24),block?global::Seaside.LocalizedText.Get("b026270a1714db60"):global::Seaside.LocalizedText.Get("00c615f15684ad44")+item.data.scale.ToString("F2"),small);float nextScale=FineSlider(new Rect(x,414,185,20),block?selectedBlock.size.z:item.data.scale,block?2:.4f,block?10:2);
  if(Mathf.Abs(nextHeight-h)>.0001f||Mathf.Abs(nextAngle-currentAngle)>.0001f||Mathf.Abs(nextScale-(block?selectedBlock.size.z:item.data.scale))>.0001f){
   BeginParameterChange();if(block){var p=selectedBlock.origin;p.y=room.transform.InverseTransformPoint(new Vector3(room.transform.position.x,nextHeight,room.transform.position.z)).y;selectedBlock.origin=p;selectedBlock.size=new Vector3(nextAngle,selectedBlock.size.y,nextScale);HouseBuilding(item,true).Rebuild();InitializeFloors(item);}
   else{item.data.position=new Vector3(item.data.position.x,nextHeight,item.data.position.z);item.data.rotation=nextAngle;item.data.scale=nextScale;item.go.transform.SetPositionAndRotation(item.data.position,Quaternion.Euler(0,nextAngle,0));item.go.transform.localScale=ItemScale(item.data);InitializeFloors(item);}
  }
  }else GUI.Label(new Rect(x,250,190,80),selectedFloor.wall?global::Seaside.LocalizedText.Get("feb37a6358d10a2b"):global::Seaside.LocalizedText.Get("1726496fb34099a8"),small);
  if(block){GUI.Label(new Rect(x,454,190,24),global::Seaside.LocalizedText.Get("dced2450f2943486")+selectedBlock.size.y.ToString("F2")+" m",small);float blockY=FineSlider(new Rect(x,486,185,20),selectedBlock.size.y,2,6.6f);if(Mathf.Abs(blockY-selectedBlock.size.y)>.0001f){BeginParameterChange();selectedBlock.size=new Vector3(selectedBlock.size.x,blockY,selectedBlock.size.z);HouseBuilding(item,true).Rebuild();InitializeFloors(item);}}
  var owner=selectedFloor?FindItem(selectedFloor.owner):IsBuilding(item.data)?item:FindItem(item.data.owner);
  if(owner!=null){EnsureHouse(owner);var layers=Layers(owner.data);
   bool allowExterior=IsBuilding(owner.data)&&!selectedFloor&&!block&&!IsBuilding(item.data);int ownerTop=block?530:460;bool memberMode=selectedFloor||block||!IsBuilding(item.data);GUI.Label(new Rect(x,ownerTop,190,24),memberMode?(selectedFloor&&selectedFloor.wall?global::Seaside.LocalizedText.Get("62c8613d2a883640"):!IsBuilding(item.data)&&item.data.kind!=14&&item.data.kind!=4?global::Seaside.LocalizedText.Get("0d565a45e3047d91"):global::Seaside.LocalizedText.Get("a98fdb1a7bc6dcb0"))+(allowExterior&&IsHouseExteriorMember(item,owner)?global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7"):AssignedLayerName(layers,selectedFloor?selectedFloor.storey:block?selectedBlock.storey:item.data.storey)):global::Seaside.LocalizedText.Get("f14c85c54f241872")+(layers.Count-1)+global::Seaside.LocalizedText.Get("f7e3b6eaf41bf9fb"),small);
   if(!memberMode)GUI.Label(new Rect(x,491,190,44),global::Seaside.LocalizedText.Get("5e791c84fff3d453"),small);
   int choiceOffset=allowExterior?1:0;int top=memberMode?ownerTop+33:532;inspectorScroll=GUI.BeginScrollView(new Rect(x,top,196,95),inspectorScroll,new Rect(0,0,175,Mathf.Ceil((layers.Count+choiceOffset)/2f)*34));
   if(allowExterior&&GUI.Button(new Rect(0,0,83,30),global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7"),button)){Remember();AssignHouseExterior(item,owner);}
   if(memberMode)for(int i=0;i<layers.Count;i++){int cell=i+choiceOffset;GUI.backgroundColor=LayerColor(layers[i].id);if(GUI.Button(new Rect(cell%2*88,cell/2*34,83,30),LayerName(layers[i],i),button)){if(selectedFloor)AssignFloor(selectedFloor,layers[i].id);else if(block){Remember();selectedBlock.storey=layers[i].id==RoofStoreyId?AutoStorey(owner,selectedBlock.origin.y):layers[i].id;InitializeFloors(owner);SelectRoomBlock(selectedBlock);}else if(!IsBuilding(item.data)){Remember();AssignItemStorey(item,owner,layers[i].id);}else{if(room!=owner.go)EnterRoom(owner.go);SelectStorey(i);selected=owner;}}}GUI.backgroundColor=Color.white;GUI.EndScrollView();
  }
  if(!block&&item.data.kind==2){if(GUI.Button(new Rect(x,593,190,34),global::Seaside.LocalizedText.Get("72d15d81335d6c3b"),button)){EndPositionEdit();slideCurveEditor=item.data.uid;bezierSelection=null;}}
  else if(!block&&!IsBuilding(item.data)&&GUI.Button(new Rect(x,593,190,34),global::Seaside.LocalizedText.Get("8c2ac16e6dbd80f4"),button))SnapSelectedDown();
  if(!selectedFloor&&!block){if(GUI.Button(new Rect(x,642,90,34),global::Seaside.LocalizedText.Get("b3fa06b3b464a867"),button))BeginCopyOrMove(true);DrawPositionEditButton(new Rect(x+100,642,90,34));if(GUI.Button(new Rect(x,684,90,34),global::Seaside.LocalizedText.Get("63d90d977348ab1f"),button))BeginCopyOrMove(false);if(GUI.Button(new Rect(x+100,684,90,34),global::Seaside.LocalizedText.Get("2f9daa828907b93f"),button))Delete();}
  else if(selectedFloor){if(IsBuilding(item.data)){if(selectedFloor.wall&&!selectedFloor.GetComponent<InteriorWallIdentity>()){if(GUI.Button(new Rect(x,642,190,34),global::Seaside.LocalizedText.Get("b24cc97819427389"),button))Delete();}else GUI.Label(new Rect(x,642,190,34),global::Seaside.LocalizedText.Get("e6fac0bd6ac2dc2a"),small);}if(item.data.kind==14||item.data.kind==4){if(GUI.Button(new Rect(x,642,90,34),global::Seaside.LocalizedText.Get("b3fa06b3b464a867"),button))BeginCopyOrMove(true);DrawPositionEditButton(new Rect(x+100,642,90,34));}GUI.Label(new Rect(x,690,190,55),global::Seaside.LocalizedText.Get("9a258a89c701e079"),small);}
  if(item.data.assembly!=null&&GUI.Button(new Rect(x,735,190,34),global::Seaside.LocalizedText.Get("04e0e4ce2e2bc706"),button))OpenPresetWorkshop(item.data.assembly);
  var itemEditor=new ItemEditorContext(x,920,small,(rect,value,min,max)=>FineSlider(rect,value,min,max),BeginParameterChange);ItemSystem.DrawEditor(item.go,itemEditor);
  itemInspectorHeight=Mathf.Max(1550,itemEditor.Y+275);
  if(!block&&!selectedFloor&&IsRoof(item.data.kind)){float top=itemEditor.Y>920?itemEditor.Y+35:920;var planar=item.data.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;var size=new Vector3(planar.x,item.data.heightScale>0?item.data.heightScale:1,planar.y);var next=size;for(int axis=0;axis<3;axis++){GUI.Label(new Rect(x,top+axis*65,190,24),(axis==0?global::Seaside.LocalizedText.Get("3b730da0ad1ab52f"):axis==1?global::Seaside.LocalizedText.Get("968dd036cbb1eb2b"):global::Seaside.LocalizedText.Get("1e16e3a94ff66510"))+global::Seaside.LocalizedText.Get("47097e090d7d8667")+size[axis].ToString("F2"),small);next[axis]=FineSlider(new Rect(x,top+axis*65+30,185,20),size[axis],.05f,20);}if((next-size).sqrMagnitude>.0000001f){BeginParameterChange();item.data.planarScale=new Vector2(next.x,next.z);item.data.heightScale=next.y;item.go.transform.localScale=ItemScale(item.data);InitializeFloors(item);RefreshPositionCuts();}}
  DrawItemHorizontalPosition(item,x);
  return true;
 }
}
}
