using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 int sidebarTab;string sidebarSelection;Vector2 sceneSidebarScroll;
 string SidebarSelectionKey(){var house=CurrentHouse();return (house?.data.uid??"world")+":"+selectionDepth+":"+activeLevel+":"+outdoorArea+":"+(selected?.data.uid??"")+":"+(selectedBlock!=null?BlockUid(selectedBlock):parentRoomBlock)+":"+(selectedFloor?selectedFloor.key:"")+":"+(selectedWindow?selectedWindow.GetInstanceID():0)+":"+(preview?tool:-1)+":"+(CanPlaceHouseAtEndpoint?bezierKey:-1);}
 void DrawSidebar(){
  if(houseBuildMode){DrawHouseBuildSidebar();return;}
  string key=SidebarSelectionKey();if(sidebarSelection!=key){sidebarSelection=key;if(sidebarTab!=3)sidebarTab=preview||CanPlaceHouseAtEndpoint?1:0;sceneSidebarScroll=Vector2.zero;if(CanPlaceHouseAtEndpoint)category=(int)CatalogSection.Presets;}
  var old=GUI.backgroundColor;
  for(int i=0;i<4;i++){
   GUI.enabled=i!=2||CanReplaceSelection;GUI.backgroundColor=sidebarTab==i?new Color(.25f,.65f,.58f):old;
   if(GUI.Button(new Rect(25+i*57,114,54,34),new[]{"场景","新增","替换","层级"}[i],button)){sidebarTab=i;if(i==0&&preview)Cancel();}
  }
  GUI.enabled=true;GUI.backgroundColor=old;
  if(sidebarTab==3)DrawHierarchyTree();else if(sidebarTab==0)DrawSceneSidebar();else if(sidebarTab==1)DrawObjectLibrary();else DrawSidebarReplacement();
 }
 bool SidebarOutdoor(Placed house)=>selectedWindow?false:selectedFloor?OutdoorSurface(selectedFloor):selectedBlock!=null?false:selected!=null&&selected!=house?OutdoorItem(selected,house):outdoorArea;
 bool SidebarStructure=>selectedFloor||selectedBlock!=null||selected!=null&&StructuralItem(selected);
 List<ChildEntry> SidebarChildren(Placed house){
  if(BrowsingHouseExterior)return HouseExteriorChildren(house);
  if(ShowContainerRootContents(house))return null;
  if(selectedBlock!=null)return RoomBlockChildren(selectedBlock);if((selectedFloor||selected!=null&&StructuralItem(selected))&&ParentRoomBlock()!=null)return RoomBlockChildren(ParentRoomBlock());
  if(house.data.kind==BoardwalkGroupKind)return RawFloorChildren();
  if(selectionDepth!=SelectionDepth.Item)return AreaChildren();
  return AreaChildren(SidebarStructure?SelectionDepth.Structure:SelectionDepth.Area,SidebarOutdoor(house));
 }
 bool SidebarChildSelected(ChildEntry child)=>child.node!=null?child.node.id==hierarchySelection:child.item!=null?child.item==selected:child.surface?child.surface==selectedFloor:child.window?child.window==selectedWindow:child.block!=null?child.block==selectedBlock:false;
 void DrawSceneSidebar(){
  float h=Screen.height/UIScale;if(!room){DrawSceneGraphSidebar();return;}if(DrawMarinaSidebar(h))return;var house=CurrentHouse();
  string scope=house==null?"全岛 · 选择房屋或物品":ContainerName+(BrowsingHouseExterior?" / 室外":ShowContainerRootContents(house)?" · 选择室外或楼层":" / "+CurrentLayerName);
  if(selectedBlock!=null||selectedFloor&&ParentRoomBlock()!=null)scope+=" / 结构 / "+BlockName(selectedBlock??ParentRoomBlock());
  GUI.Label(new Rect(27,164,220,45),scope,small);
  if(GUI.Button(new Rect(26,211,106,33),house==null?"全岛视角":"返回上一级",button)){NavigateEditorParent();}
  if(GUI.Button(new Rect(139,211,106,33),"在此新增",button)){sidebarTab=1;browseCatalog=true;}
  float aiHeight=0;
  if(IsBuilding(house.data)){
   if(GUI.Button(new Rect(26,257,219,34),"进入建房模式",button))EnterHouseBuildMode();
   aiHeight=42;
  }
  if(HouseAiEntryAvailable(HouseAiStage.Shell)){
   if(GUI.Button(new Rect(26,257+aiHeight,219,34),"体块与屋顶 AI 编辑",button))OpenHouseAi(HouseAiStage.Shell);
   aiHeight+=42;
  }
  if(RoomPlanEntryAvailable){if(GUI.Button(new Rect(26,257+aiHeight,219,34),"划分房间 · 点与墙线",button))OpenRoomPlan();aiHeight+=42;}
  var children=house==null?new List<ChildEntry>():SidebarChildren(house);var layers=house!=null?Layers(house.data):null;var sceneChildren=children==null&&house!=null?ContainerSceneChildren(house):null;
  if(house==null)foreach(var item in objects)if(string.IsNullOrEmpty(item.data.owner))children.Add(new ChildEntry{item=item,label=item.go?item.go.name:ResortGeometry.Names[item.data.kind]});
  int exteriorOffset=children==null&&IsBuilding(house.data)?1:0;int count=children==null?exteriorOffset+layers.Count+sceneChildren.Count:children.Count;float listHeight=Mathf.Max(80,h-550-aiHeight);
  sceneSidebarScroll=GUI.BeginScrollView(new Rect(26,257+aiHeight,225,listHeight),sceneSidebarScroll,new Rect(0,0,204,Mathf.Max(listHeight,count*42)));
  for(int i=0;i<count;i++){
   if(children==null&&exteriorOffset==1&&i==0){if(GUI.Button(new Rect(0,0,201,36),"室外",button))NavigateToEditorLocation(new EditorLocation{node=PlacedNode(house.data.uid).id,scope=EditorScope.HouseExterior});continue;}
   int layerIndex=children==null?i-exteriorOffset:i;
   if(children==null&&layerIndex>=layers.Count){var node=sceneChildren[layerIndex-layers.Count];if(GUI.Button(new Rect(0,i*42,201,36),(hierarchySelection==node.id?"● ":"")+node.name,button))NavigateToSceneNode(node.id);continue;}
   string text=children==null?LayerName(layers[layerIndex],layerIndex)+"  ·  "+house.go.transform.TransformPoint(Vector3.up*layers[layerIndex].height).y.ToString("F2")+" m":(house==null?(i+1)+". ":"")+children[i].label;
   var color=GUI.backgroundColor;bool active=children==null?false:SidebarChildSelected(children[i]);GUI.backgroundColor=active?new Color(.25f,.65f,.58f):children==null?LayerColor(layers[layerIndex].id):color;
   if(GUI.Button(new Rect(0,i*42,201,36),(active?"● ":"")+text,button)){
    if(children==null)NavigateToEditorLocation(new EditorLocation{node=PlacedNode(house.data.uid).id,scope=EditorScope.Storey,storey=layers[layerIndex].id});
    else if(house==null&&IsContainer(children[i].item.data))SelectHouseNode(children[i].item);
    else if(house==null)SelectItemNode(children[i].item);else SelectChild(children[i]);
   }
   GUI.backgroundColor=color;
  }GUI.EndScrollView();
  if(count==0)GUI.Label(new Rect(30,275+aiHeight,204,65),"这里还没有物品\n点击“新增”添加",small);
  if(house==null){GUI.Label(new Rect(28,h-235,215,65),"从列表或场景选择对象\n进入后在这里逐级选择\n参数统一在右侧调整",small);return;}
  bool cut=GUI.Toggle(new Rect(28,h-282,221,26),interior,"  自动剖切房屋");if(cut!=interior){interior=cut;RefreshCutaway();}
  GUI.enabled=!BrowsingHouseExterior;floorPreview=GUI.Toggle(new Rect(28,h-247,221,26),BrowsingHouseExterior?false:floorPreview,"  楼层配色 / 隐藏上层");GUI.enabled=true;
  if(!IsBuilding(house.data)||BrowsingHouseExterior)return;
  if(GUI.Button(new Rect(26,h-212,106,32),"增加楼层",button))AddStorey();
  if(GUI.Button(new Rect(139,h-212,106,32),"减少顶层",button))RemoveTopStorey(house);
  if(GUI.Button(new Rect(26,h-173,106,32),"本层扩建",button)){blockOffset=0;ChooseBlock();}
  if(GUI.Button(new Rect(139,h-173,106,32),"加层并扩建",button)){AddStorey();blockOffset=0;ChooseBlock();}
 }
 void DrawObjectLibrary(){
  float h=Screen.height/UIScale;GUI.Label(new Rect(28,164,218,43),CanPlaceHouseAtEndpoint?"从曲线端点接入新房屋":"新增物品 · 放置到当前场景",small);
  int next=GUI.SelectionGrid(new Rect(25,214,224,99),category,ItemSystem.SectionNames,3,button);if(next!=category){category=next;catalogScroll=Vector2.zero;}
  var ids=catalog[Mathf.Clamp(category,0,catalog.Length-1)];float listHeight=Mathf.Max(120,h-490);
  catalogScroll=GUI.BeginScrollView(new Rect(26,326,225,listHeight),catalogScroll,new Rect(0,0,204,Mathf.Max(listHeight,ids.Length*43)));
  for(int i=0;i<ids.Length;i++){int id=ids[i];var old=GUI.backgroundColor;GUI.backgroundColor=(tool==12?id==(doorWindow?29:panoramicWindow?20:12):tool==id)?new Color(.23f,.72f,.64f):old;if(GUI.Button(new Rect(0,i*43,201,37),ResortGeometry.Names[id],button)){holdWallsAfterOpening=false;if(CanPlaceHouseAtEndpoint&&IsHousePreset(id))PlaceHouseAtEndpoint(id);else Choose(id);}GUI.backgroundColor=old;}
  GUI.EndScrollView();
  if(GUI.Button(new Rect(26,h-145,219,34),"我的预设 / 制作预设",button)){Cancel();presetLibrary=true;}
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
