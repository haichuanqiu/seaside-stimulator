using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 int sidebarTab;string sidebarSelection;Vector2 sceneSidebarScroll;
 string SidebarSelectionKey(){var house=CurrentHouse();return (house?.data.uid??"world")+":"+selectionDepth+":"+activeLevel+":"+outdoorArea+":"+(selected?.data.uid??"")+":"+(selectedBlock!=null?BlockUid(selectedBlock):parentRoomBlock)+":"+(selectedFloor?selectedFloor.key:"")+":"+(selectedWindow?selectedWindow.GetInstanceID():0)+":"+(preview?tool:-1)+":"+(CanPlaceHouseAtEndpoint?bezierKey:-1);}
 void DrawSidebar(){
  string key=SidebarSelectionKey();if(sidebarSelection!=key){sidebarSelection=key;sidebarTab=preview||CanPlaceHouseAtEndpoint?1:0;sceneSidebarScroll=Vector2.zero;if(CanPlaceHouseAtEndpoint)category=(int)CatalogSection.Presets;}
  var old=GUI.backgroundColor;
  for(int i=0;i<3;i++){
   GUI.enabled=i!=2||CanReplaceSelection;GUI.backgroundColor=sidebarTab==i?new Color(.25f,.65f,.58f):old;
   if(GUI.Button(new Rect(25+i*77,114,71,34),new[]{"场景","新增","替换"}[i],button)){sidebarTab=i;if(i==0&&preview)Cancel();}
  }
  GUI.enabled=true;GUI.backgroundColor=old;
  if(sidebarTab==0)DrawSceneSidebar();else if(sidebarTab==1)DrawObjectLibrary();else DrawSidebarReplacement();
 }
 bool SidebarOutdoor(Placed house)=>selectedWindow?false:selectedFloor?OutdoorSurface(selectedFloor):selectedBlock!=null?false:selected!=null&&selected!=house?OutdoorItem(selected,house):outdoorArea;
 bool SidebarStructure=>selectedFloor||selectedBlock!=null||selected!=null&&StructuralItem(selected);
 List<ChildEntry> SidebarChildren(Placed house){
  if(selectionDepth==SelectionDepth.House)return null;
  if(selectedBlock!=null)return RoomBlockChildren(selectedBlock);if((selectedFloor||selected!=null&&StructuralItem(selected))&&ParentRoomBlock()!=null)return RoomBlockChildren(ParentRoomBlock());
  if(house.data.kind==BoardwalkGroupKind)return RawFloorChildren();
  if(selectionDepth!=SelectionDepth.Item)return AreaChildren();
  return AreaChildren(SidebarStructure?SelectionDepth.Structure:SelectionDepth.Area,SidebarOutdoor(house));
 }
 bool SidebarChildSelected(ChildEntry child)=>child.item!=null?child.item==selected:child.surface?child.surface==selectedFloor:child.window?child.window==selectedWindow:child.block!=null?child.block==selectedBlock:false;
 void DrawSceneSidebar(){
  float h=Screen.height/UIScale;if(DrawMarinaSidebar(h))return;var house=CurrentHouse();
  string scope=house==null?"全岛 · 选择房屋或物品":ContainerName+(selectionDepth==SelectionDepth.House?" · 选择楼层":" / "+CurrentLayerName+(house.data.kind==0&&selectionDepth!=SelectionDepth.Floor?" / "+(SidebarOutdoor(house)?"室外":"室内"):""));
  if(selectedBlock!=null||selectedFloor&&ParentRoomBlock()!=null)scope+=" / 结构 / "+BlockName(selectedBlock??ParentRoomBlock());
  GUI.Label(new Rect(27,164,220,45),scope,small);
  if(GUI.Button(new Rect(26,211,106,33),house==null?"全岛视角":"返回上一级",button)){if(house==null)ExitRoom();else HierarchyBack();}
  if(GUI.Button(new Rect(139,211,106,33),"在此新增",button)){sidebarTab=1;browseCatalog=true;}
  var children=house==null?new List<ChildEntry>():SidebarChildren(house);var layers=house!=null?Layers(house.data):null;
  if(house==null)foreach(var item in objects)if(string.IsNullOrEmpty(item.data.owner))children.Add(new ChildEntry{item=item,label=item.go?item.go.name:ResortGeometry.Names[item.data.kind]});
  int count=children==null?layers.Count:children.Count;float listHeight=Mathf.Max(120,h-550);
  sceneSidebarScroll=GUI.BeginScrollView(new Rect(26,257,225,listHeight),sceneSidebarScroll,new Rect(0,0,204,Mathf.Max(listHeight,count*42)));
  for(int i=0;i<count;i++){
   string text=children==null?LayerName(layers[i],i)+"  ·  "+house.go.transform.TransformPoint(Vector3.up*layers[i].height).y.ToString("F2")+" m":(house==null?(i+1)+". ":"")+children[i].label;
   var color=GUI.backgroundColor;bool active=children==null?false:SidebarChildSelected(children[i]);GUI.backgroundColor=active?new Color(.25f,.65f,.58f):children==null?LayerColor(layers[i].id):color;
   if(GUI.Button(new Rect(0,i*42,201,36),(active?"● ":"")+text,button)){
    if(children==null)SelectStorey(i);
    else if(house==null&&IsContainer(children[i].item.data.kind))SelectHouseNode(children[i].item);
    else if(house==null)SelectItemNode(children[i].item);else SelectChild(children[i]);
   }
   GUI.backgroundColor=color;
  }GUI.EndScrollView();
  if(count==0)GUI.Label(new Rect(30,275,204,65),"这里还没有物品\n点击“新增”添加",small);
  if(house==null){GUI.Label(new Rect(28,h-235,215,65),"从列表或场景选择对象\n进入后在这里逐级选择\n参数统一在右侧调整",small);return;}
  bool cut=GUI.Toggle(new Rect(28,h-282,221,26),interior,"  室内编辑 / 自动剖切");if(cut!=interior){if(!cut)ExitRoom();else EnterRoom(house.go);}
  floorPreview=GUI.Toggle(new Rect(28,h-247,221,26),floorPreview,"  楼层配色 / 隐藏上层");
  if(house.data.kind!=0)return;
  if(GUI.Button(new Rect(26,h-212,106,32),"增加楼层",button))AddStorey();
  if(GUI.Button(new Rect(139,h-212,106,32),"减少顶层",button))RemoveTopStorey(house);
  if(GUI.Button(new Rect(26,h-173,106,32),"本层扩建",button)){blockOffset=0;ChooseBlock();}
  if(GUI.Button(new Rect(139,h-173,106,32),"加层并扩建",button)){AddStorey();blockOffset=0;ChooseBlock();}
 }
 void DrawObjectLibrary(){
  float h=Screen.height/UIScale;GUI.Label(new Rect(28,164,218,43),CanPlaceHouseAtEndpoint?"从曲线端点接入新房屋":"新增物品 · 放置到当前场景",small);
  int next=GUI.SelectionGrid(new Rect(25,214,224,99),category,ResortItemCatalog.SectionNames,3,button);if(next!=category){category=next;catalogScroll=Vector2.zero;}
  var ids=catalog[Mathf.Clamp(category,0,catalog.Length-1)];float listHeight=Mathf.Max(120,h-490);
  catalogScroll=GUI.BeginScrollView(new Rect(26,326,225,listHeight),catalogScroll,new Rect(0,0,204,Mathf.Max(listHeight,ids.Length*43)));
  for(int i=0;i<ids.Length;i++){int id=ids[i];var old=GUI.backgroundColor;GUI.backgroundColor=(tool==12?id==(doorWindow?29:panoramicWindow?20:12):tool==id)?new Color(.23f,.72f,.64f):old;if(GUI.Button(new Rect(0,i*43,201,37),ResortGeometry.Names[id],button)){if(CanPlaceHouseAtEndpoint&&IsHousePreset(id))PlaceHouseAtEndpoint(id);else Choose(id);}GUI.backgroundColor=old;}
  GUI.EndScrollView();
 }
 void DrawSidebarReplacement(){
  if(!CanReplaceSelection){GUI.Label(new Rect(28,170,216,70),"先在场景中选择一个具体物品\n再来这里替换同类款式",small);return;}
  int kind=selectedWindow?(selectedWindow.opening.door?29:selectedWindow.opening.panoramic?20:12):selected.data.kind;
  GUI.Label(new Rect(28,164,216,65),"原位替换 · "+HierarchyTitle+"\n保留位置、旋转、尺寸与楼层",small);
  var ids=SimilarKinds(kind);float listHeight=Mathf.Max(120,Screen.height/UIScale-395);
  catalogScroll=GUI.BeginScrollView(new Rect(26,236,225,listHeight),catalogScroll,new Rect(0,0,204,Mathf.Max(listHeight,ids.Length*43)));
  for(int i=0;i<ids.Length;i++){var old=GUI.backgroundColor;GUI.backgroundColor=ids[i]==kind?new Color(.25f,.65f,.58f):old;if(GUI.Button(new Rect(0,i*43,201,37),ResortGeometry.Names[ids[i]]+(ids[i]==kind?" ✓":""),button)){ReplaceSelected(ids[i]);sidebarTab=2;sidebarSelection=SidebarSelectionKey();}GUI.backgroundColor=old;}GUI.EndScrollView();
 }
}
}
