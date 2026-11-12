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
   if(GUI.Button(new Rect(25+i*57,114,54,34),new[]{global::Seaside.LocalizedText.Get("7f72f06a88779b5a"),global::Seaside.LocalizedText.Get("0006d696d8e1ec28"),global::Seaside.LocalizedText.Get("131b13aa265996df"),global::Seaside.LocalizedText.Get("ab033612a2daa62e")}[i],button)){sidebarTab=i;if(i==0&&preview)Cancel();}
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
  string scope=house==null?global::Seaside.LocalizedText.Get("85b77e5eea52964c"):ContainerName+(BrowsingHouseExterior?global::Seaside.LocalizedText.Get("7e2340274be97744"):ShowContainerRootContents(house)?global::Seaside.LocalizedText.Get("ec7507d4ef5271cb"):" / "+CurrentLayerName);
  if(selectedBlock!=null||selectedFloor&&ParentRoomBlock()!=null)scope+=global::Seaside.LocalizedText.Get("d2b8c5999a6faa22")+BlockName(selectedBlock??ParentRoomBlock());
  GUI.Label(new Rect(27,164,220,45),scope,small);
  if(GUI.Button(new Rect(26,211,106,33),house==null?global::Seaside.LocalizedText.Get("045025f9ed68cad1"):global::Seaside.LocalizedText.Get("2bab713fde4ebc53"),button)){NavigateEditorParent();}
  if(GUI.Button(new Rect(139,211,106,33),global::Seaside.LocalizedText.Get("1e132597c054f417"),button)){sidebarTab=1;browseCatalog=true;}
  float aiHeight=0;
  if(IsBuilding(house.data)){
   if(GUI.Button(new Rect(26,257,219,34),global::Seaside.LocalizedText.Get("723b285524482c7c"),button))EnterHouseBuildMode();
   aiHeight=42;
  }
  if(HouseAiEntryAvailable(HouseAiStage.Shell)){
   if(GUI.Button(new Rect(26,257+aiHeight,219,34),global::Seaside.LocalizedText.Get("eac2159a756bc541"),button))OpenHouseAi(HouseAiStage.Shell);
   aiHeight+=42;
  }
  if(RoomPlanEntryAvailable){if(GUI.Button(new Rect(26,257+aiHeight,219,34),global::Seaside.LocalizedText.Get("c7a67b46639412d3"),button))OpenRoomPlan();aiHeight+=42;}
  var children=house==null?new List<ChildEntry>():SidebarChildren(house);var layers=house!=null?Layers(house.data):null;var sceneChildren=children==null&&house!=null?ContainerSceneChildren(house):null;
  if(house==null)foreach(var item in objects)if(string.IsNullOrEmpty(item.data.owner))children.Add(new ChildEntry{item=item,label=item.go?item.go.name:ResortGeometry.Names[item.data.kind]});
  int exteriorOffset=children==null&&IsBuilding(house.data)?1:0;int count=children==null?exteriorOffset+layers.Count+sceneChildren.Count:children.Count;float listHeight=Mathf.Max(80,h-550-aiHeight);
  sceneSidebarScroll=GUI.BeginScrollView(new Rect(26,257+aiHeight,225,listHeight),sceneSidebarScroll,new Rect(0,0,204,Mathf.Max(listHeight,count*42)));
  for(int i=0;i<count;i++){
   if(children==null&&exteriorOffset==1&&i==0){if(GUI.Button(new Rect(0,0,201,36),global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7"),button))NavigateToEditorLocation(new EditorLocation{node=PlacedNode(house.data.uid).id,scope=EditorScope.HouseExterior});continue;}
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
  if(count==0)GUI.Label(new Rect(30,275+aiHeight,204,65),global::Seaside.LocalizedText.Get("5a17ef4c450d8515"),small);
  if(house==null){GUI.Label(new Rect(28,h-235,215,65),global::Seaside.LocalizedText.Get("3046b98a725d801b"),small);return;}
  bool cut=GUI.Toggle(new Rect(28,h-282,221,26),interior,global::Seaside.LocalizedText.Get("a0306602825d28cd"));if(cut!=interior){interior=cut;RefreshCutaway();}
  GUI.enabled=!BrowsingHouseExterior;floorPreview=GUI.Toggle(new Rect(28,h-247,221,26),BrowsingHouseExterior?false:floorPreview,global::Seaside.LocalizedText.Get("02b31a254dc7a8c3"));GUI.enabled=true;
  if(!IsBuilding(house.data)||BrowsingHouseExterior)return;
  if(GUI.Button(new Rect(26,h-212,106,32),global::Seaside.LocalizedText.Get("a02333b2e4d67b5c"),button))AddStorey();
  if(GUI.Button(new Rect(139,h-212,106,32),global::Seaside.LocalizedText.Get("6e7e2f7b289006b2"),button))RemoveTopStorey(house);
  if(GUI.Button(new Rect(26,h-173,106,32),global::Seaside.LocalizedText.Get("4d607d6c2158122a"),button)){blockOffset=0;ChooseBlock();}
  if(GUI.Button(new Rect(139,h-173,106,32),global::Seaside.LocalizedText.Get("28e79c8e8a59f9ec"),button)){AddStorey();blockOffset=0;ChooseBlock();}
 }
 void DrawObjectLibrary(){
  float h=Screen.height/UIScale;GUI.Label(new Rect(28,164,218,43),CanPlaceHouseAtEndpoint?global::Seaside.LocalizedText.Get("0b5df175bcb181cb"):global::Seaside.LocalizedText.Get("82f5b556ccf19ca2"),small);
  int next=GUI.SelectionGrid(new Rect(25,214,224,99),category,ItemSystem.SectionNames,3,button);if(next!=category){category=next;catalogScroll=Vector2.zero;}
  var ids=catalog[Mathf.Clamp(category,0,catalog.Length-1)];float listHeight=Mathf.Max(120,h-490);
  catalogScroll=GUI.BeginScrollView(new Rect(26,326,225,listHeight),catalogScroll,new Rect(0,0,204,Mathf.Max(listHeight,ids.Length*43)));
  for(int i=0;i<ids.Length;i++){int id=ids[i];var old=GUI.backgroundColor;GUI.backgroundColor=(tool==12?id==(doorWindow?29:panoramicWindow?20:12):tool==id)?new Color(.23f,.72f,.64f):old;if(GUI.Button(new Rect(0,i*43,201,37),ResortGeometry.Names[id],button)){holdWallsAfterOpening=false;if(CanPlaceHouseAtEndpoint&&IsHousePreset(id))PlaceHouseAtEndpoint(id);else Choose(id);}GUI.backgroundColor=old;}
  GUI.EndScrollView();
  if(GUI.Button(new Rect(26,h-145,219,34),global::Seaside.LocalizedText.Get("9184b648452809c6"),button)){Cancel();presetLibrary=true;}
 }
 void DrawSidebarReplacement(){
  if(!CanReplaceSelection){GUI.Label(new Rect(28,170,216,70),global::Seaside.LocalizedText.Get("3611d870ac24f7c3"),small);return;}
  int kind=selectedWindow?(selectedWindow.opening.door?29:selectedWindow.opening.panoramic?20:12):selected.data.kind;
  GUI.Label(new Rect(28,164,216,65),global::Seaside.LocalizedText.Get("83effa77f2a7a47e")+HierarchyTitle+global::Seaside.LocalizedText.Get("40a23253366a1a39"),small);
  var ids=SimilarKinds(kind);float listHeight=Mathf.Max(120,Screen.height/UIScale-395);
  catalogScroll=GUI.BeginScrollView(new Rect(26,236,225,listHeight),catalogScroll,new Rect(0,0,204,Mathf.Max(listHeight,ids.Length*43)));
  for(int i=0;i<ids.Length;i++){var old=GUI.backgroundColor;GUI.backgroundColor=ids[i]==kind?new Color(.25f,.65f,.58f):old;if(GUI.Button(new Rect(0,i*43,201,37),ResortGeometry.Names[ids[i]]+(ids[i]==kind?" ✓":""),button)){ReplaceSelected(ids[i]);sidebarTab=2;sidebarSelection=SidebarSelectionKey();}GUI.backgroundColor=old;}GUI.EndScrollView();
 }
}
}
