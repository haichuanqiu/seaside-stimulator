using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 enum SelectionDepth {World,House,Floor,Item,Area,Structure}
 SelectionDepth selectionDepth;Vector2 childrenScroll;bool browseCatalog;
 class ChildEntry {public string label;public Placed item;public FloorMembership surface;public WindowHandle window;public RoomBlock block;public int area=-1;public bool structure;}
 readonly Dictionary<string,Matrix4x4> houseMatrices=new Dictionary<string,Matrix4x4>();
 readonly Dictionary<string,Quaternion> houseRotations=new Dictionary<string,Quaternion>();
 string HierarchyTitle=>StructureScope?AreaName+(selectionDepth==SelectionDepth.Structure?" · 结构":""):selectedWindow?(selectedWindow.opening.door?"自动开关木门":selectedWindow.opening.panoramic?"落地排窗":"通透窗户"):preview&&tool>=0?ResortGeometry.Names[tool]:selectionDepth==SelectionDepth.Floor?CurrentLayerName:selectedFloor?(selectedFloor.wall?"墙体参数":"地板参数"):selectedBlock!=null?BlockName(selectedBlock):selected!=null?ResortGeometry.Names[selected.data.preset==LagoonPalace.Key?17:selected.data.kind]:"设计设置";
 void DrawHierarchyPath(){
  if(!room)return;float x=285;if(GUI.Button(new Rect(x,103,73,30),"全岛",button)){ExitRoom();return;}x+=79;
  if(GUI.Button(new Rect(x,103,94,30),ContainerName,button)){SelectHouseNode(CurrentHouse());return;}x+=100;
  if(selectionDepth>=SelectionDepth.Floor){if(GUI.Button(new Rect(x,103,104,30),CurrentLayerName,button)){SelectStorey(activeLevel);return;}x+=110;}
  if(StructureScope){if(GUI.Button(new Rect(x,103,85,30),AreaName,button))SelectArea(outdoorArea);x+=91;if(selectionDepth==SelectionDepth.Structure)GUI.Label(new Rect(x,106,100,30),"› 结构",small);}
  var blockNode=selectedBlock??(selectedFloor?ParentRoomBlock():null);
  if(selectionDepth==SelectionDepth.Item&&blockNode!=null){if(GUI.Button(new Rect(x,103,70,30),"室内",button))SelectArea(false);x+=76;if(GUI.Button(new Rect(x,103,70,30),"结构",button))SelectArea(false,true);x+=76;if(GUI.Button(new Rect(x,103,125,30),BlockName(blockNode),button))SelectRoomBlock(blockNode);x+=131;}
  if(selectionDepth==SelectionDepth.Item&&selectedBlock==null)GUI.Label(new Rect(x,106,270,30),"› "+HierarchyTitle+" · Esc 返回上一级",small);
 }
 void RegisterHouseFurniture(Placed house){
  var candidates=new List<Transform>();foreach(var t in house.go.GetComponentsInChildren<Transform>(true))if(t!=house.go.transform)foreach(int kind in new[]{5,6,7,8,10,11,25})if(t.name==ResortGeometry.Names[kind]){candidates.Add(t);break;}
  int insert=objects.IndexOf(house);
  foreach(var t in candidates){if(house.data.contentsDetached){t.gameObject.SetActive(false);Destroy(t.gameObject);continue;}int kind=Array.IndexOf(ResortGeometry.Names,t.name);var world=t.position;float angle=t.eulerAngles.y,size=t.lossyScale.x;int storey=ClosestStorey(house,house.go.transform.InverseTransformPoint(world).y);t.SetParent(null,true);
   var child=new Placed{go=t.gameObject,data=new Item{uid=Guid.NewGuid().ToString("N"),owner=house.data.uid,storey=storey,kind=kind,position=world,rotation=angle,scale=size}};objects.Insert(insert++,child);InitializeItemStorey(child);
  }
  house.data.contentsDetached=true;houseMatrices[house.data.uid]=house.go.transform.localToWorldMatrix;houseRotations[house.data.uid]=house.go.transform.rotation;
 }
 void SyncOwnedTransforms(){
  SyncMarinaBerth();
  foreach(var h in objects)if(IsContainer(h.data.kind)){var matrix=h.go.transform.localToWorldMatrix;var angle=h.go.transform.rotation;if(houseMatrices.TryGetValue(h.data.uid,out var previous)&&matrix!=previous){var delta=matrix*previous.inverse;var turn=angle*Quaternion.Inverse(houseRotations[h.data.uid]);float ratio=matrix.GetColumn(0).magnitude/Mathf.Max(.0001f,previous.GetColumn(0).magnitude);foreach(var p in objects)if(p.data.owner==h.data.uid&&p.data.kind!=YachtKind){p.data.position=delta.MultiplyPoint3x4(p.data.position);p.data.rotation=(turn*Quaternion.Euler(0,p.data.rotation,0)).eulerAngles.y;if(StructuralItem(p)||IsRoof(p.data.kind)||p.data.kind==4)p.data.scale*=ratio;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));p.go.transform.localScale=ItemScale(p.data);}}
   houseMatrices[h.data.uid]=matrix;houseRotations[h.data.uid]=angle;
  }
 }
 void SelectHouseNode(Placed house){if(house.data.kind==MarinaKind){SelectMarina(house);return;}parentRoomBlock=null;EnterRoom(house.go);selected=house;selectionDepth=SelectionDepth.House;childrenScroll=Vector2.zero;browseCatalog=false;message="已选中 "+ContainerName+" · 选择楼层查看其物品";}
 void SelectItemNode(Placed p){Cancel();selected=p;selectedFloor=null;selectedBlock=null;selectionDepth=SelectionDepth.Item;browseCatalog=false;catalogScroll=Vector2.zero;message="已选中 "+ResortGeometry.Names[p.data.kind]+" · 左侧可同位置替换，右侧可移动或调整";}
 void HierarchyBack(){
  if(positionEditing){EndPositionEdit();return;}
  if(hierarchyReposition){EndHierarchyReposition(true);return;}
  if(preview){Cancel();return;}if(selectionDepth==SelectionDepth.Structure){SelectArea(outdoorArea);return;}if(selectionDepth==SelectionDepth.Area){SelectStorey(activeLevel);return;}
  if(selectionDepth==SelectionDepth.Item&&room&&selectedBlock!=null){SelectArea(false,true);return;}
  if(selectionDepth==SelectionDepth.Item&&room&&(selectedFloor||selected!=null&&StructuralItem(selected))&&ParentRoomBlock()!=null){SelectRoomBlock(ParentRoomBlock());return;}
  if(selectionDepth==SelectionDepth.Item&&room){var owner=CurrentHouse();if(owner!=null&&owner.data.kind==0){bool hard=selectedFloor||selectedBlock!=null||selected!=null&&StructuralItem(selected);bool outside=selectedFloor?OutdoorSurface(selectedFloor):selected!=null&&selected.data.kind!=0?OutdoorItem(selected,owner):false;SelectArea(outside,hard);}else{SelectStorey(activeLevel);selected=null;}return;}
  if(selectionDepth==SelectionDepth.Floor&&room){var house=CurrentHouse();Cancel();selected=house;selectionDepth=SelectionDepth.House;floorPreview=false;childrenScroll=Vector2.zero;return;}
  ExitRoom();
 }
 void UndoHierarchy(){
  if(history.Count==0)return;string itemId=selected==null?null:selected.data.uid;var house=CurrentHouse();string houseId=house==null?null:house.data.uid;int layerId=house==null?0:Layers(house.data)[Mathf.Clamp(activeLevel,0,Layers(house.data).Count-1)].id;var previous=selectionDepth;
  Cancel();Restore(history.Pop());house=FindItem(houseId);if(house!=null){SelectHouseNode(house);if(previous>=SelectionDepth.Floor){var layers=Layers(house.data);SelectStorey(Mathf.Max(0,layers.FindIndex(l=>l.id==layerId)));}var item=FindItem(itemId);if(previous==SelectionDepth.Item&&item!=null&&item.data.kind!=0)SelectItemNode(item);}message="已撤销";
 }
 void PickHierarchy(Vector2 point){if(PickBezierKey(point))return;
  var hits=Physics.RaycastAll(cam.ScreenPointToRay(point),400);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits){var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;Placed item=null;foreach(var p in objects)if(hit.transform.IsChildOf(p.go.transform)){item=p;break;}if(item==null)continue;
   if(item.data.kind==MarinaKind){SelectMarina(item);return;}var surface=hit.transform.GetComponentInParent<FloorMembership>();var window=hit.transform.GetComponentInParent<WindowHandle>();var owner=IsContainer(item.data.kind)?item:FindItem(item.data.owner);if(owner==null){SelectItemNode(item);return;}
   if(room!=owner.go||selectionDepth==SelectionDepth.World){SelectHouseNode(owner);return;}
   int id=surface?surface.storey:item.data.kind!=0?item.data.storey:ClosestStorey(owner,owner.go.transform.InverseTransformPoint(hit.point).y);
   if(window){var tag=window.wall.GetComponent<FloorMembership>();if(tag)id=tag.storey;}
   if(item.data.kind==0&&hit.transform.name=="Roof")id=RoofStoreyId;
   var layers=Layers(owner.data);int level=Mathf.Max(0,layers.FindIndex(l=>l.id==id));
   if(selectionDepth==SelectionDepth.House||level!=activeLevel){SelectStorey(level);selected=null;message="已进入 "+CurrentLayerName+" · 再点击具体物品进行编辑";return;}
   if(owner.data.kind==0&&RouteAreaSelection(item,owner,surface,window))return;
   if(window){Cancel();selected=null;selectedWindow=window;selectionDepth=SelectionDepth.Item;browseCatalog=false;return;}
   if(!IsContainer(item.data.kind)){SelectItemNode(item);return;}
   if(surface&&!surface.itemMember&&owner.data.kind==0){var parent=ParentRoomBlock();if(parent==null||!BlockOwnsSurface(parent,surface)){parent=owner.data.blocks.Find(block=>block.storey==id&&BlockOwnsSurface(block,surface));if(parent!=null){SelectRoomBlock(parent);return;}parentRoomBlock=null;}}
   if(surface&&!surface.itemMember){Cancel();selected=owner;selectedFloor=surface;selectionDepth=SelectionDepth.Item;return;}
   return;
  }
  if(room&&(selectionDepth==SelectionDepth.Item||StructureScope))HierarchyBack();
 }
 List<ChildEntry> RawFloorChildren(){
  var result=new List<ChildEntry>();var house=CurrentHouse();if(house==null)return result;int id=Layers(house.data)[Mathf.Clamp(activeLevel,0,Layers(house.data).Count-1)].id;
  foreach(var p in objects)if(p.data.owner==house.data.uid&&p.data.storey==id)result.Add(new ChildEntry{item=p,label=ResortGeometry.Names[p.data.kind]});
  foreach(var tag in house.go.GetComponentsInChildren<FloorMembership>(true))if(tag.storey==id&&!tag.itemMember&&!tag.name.Contains("seam"))result.Add(new ChildEntry{surface=tag,label=tag.wall?"墙体":"地板 / 屋面"});
  foreach(var handle in house.go.GetComponentsInChildren<WindowHandle>(true)){var tag=handle.wall.GetComponent<FloorMembership>();if(tag&&tag.storey==id)result.Add(new ChildEntry{window=handle,label=handle.opening.door?"自动开关木门":handle.opening.panoramic?"落地排窗":"通透窗户"});}
  foreach(var b in house.data.blocks)if(b.storey==id)result.Add(new ChildEntry{block=b,label="房间体块"});return result;
 }
 void SelectChild(ChildEntry entry){
  if(entry.block!=null){SelectRoomBlock(entry.block);return;}if(entry.area>=0){SelectArea(entry.area==1,entry.structure);return;}if(entry.item!=null){SelectItemNode(entry.item);return;}Cancel();selected=CurrentHouse();selectedFloor=entry.surface;selectedBlock=entry.block;selectedWindow=entry.window;if(entry.window)selected=null;selectionDepth=SelectionDepth.Item;browseCatalog=false;
 }
 bool DrawHierarchyInspector(float x){
  if(preview||selectedWindow||selectionDepth==SelectionDepth.Item||!room)return false;var house=CurrentHouse();if(house==null)return false;
  hierarchyInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),hierarchyInspectorScroll,new Rect(0,0,185,475));
  GUI.Label(new Rect(0,0,185,62),selectionDepth==SelectionDepth.House?"整栋房屋参数\n层级和物品在左侧“场景”选择":"当前楼层参数\n移动会带动本层物品",small);
  DrawGroupPositionSliders(house,0,78);DrawHierarchyRepositionButton(new Rect(0,325,185,34));
  GUI.Label(new Rect(0,382,185,65),"重新拖动：跟随鼠标，右键放下\n编辑位置：拖中心点移动、角点缩放",small);
  GUI.EndScrollView();return true;
 }
}
}
