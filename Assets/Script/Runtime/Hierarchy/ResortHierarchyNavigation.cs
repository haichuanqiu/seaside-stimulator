using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 // Scene ancestry always comes from SceneHierarchy. Specialised editor scopes are
 // stable projections of a scene node's own data, never an entry-history stack.
 enum EditorScope { Node,Storey,Area,Structure,Block,Surface,Window,Route,HouseExterior }
 sealed class EditorLocation {
  public string node,block,surface,opening;public string[] ancestors;public EditorScope scope;
  public int storey;public bool outside;
 }
 Vector2 navigationPathScroll;
 EditorLocation NodeLocation(string id){var node=SceneEditorSelection(GraphNode(id))??GraphNode("island");var ancestors=new List<string>();for(var p=GraphNode(node?.parent);p!=null;p=GraphNode(p.parent))ancestors.Add(p.id);return new EditorLocation{node=node?.id??"island",scope=EditorScope.Node,ancestors=ancestors.ToArray()};}
 EditorLocation ScopeLocation(Placed owner,EditorScope scope){
  var layers=Layers(owner.data);return new EditorLocation{node=PlacedNode(owner.data.uid)?.id??"island",scope=scope,ancestors=NodeLocation(PlacedNode(owner.data.uid)?.id).ancestors,storey=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)].id,outside=false};
 }
 SceneNode ContainerAncestor(SceneNode node){
  for(var cursor=GraphNode(node?.parent);cursor!=null;cursor=GraphNode(cursor.parent)){
   var item=FindItem(cursor.placedUid);if(item!=null&&IsContainer(item.data))return cursor;
  }return null;
 }
 string ConnectionPlacementParent(SceneNode origin){for(var cursor=GraphNode(origin?.parent);cursor!=null;cursor=GraphNode(cursor.parent))if(cursor.type==SceneNodeKind.Region||cursor.type==SceneNodeKind.Layer&&string.IsNullOrEmpty(cursor.interaction))return cursor.id;return sceneHierarchy.nodes.First(n=>n.type==SceneNodeKind.Region).id;}
 void NavigateToPlacedItem(Placed item){if(item==null)return;ReconcileSceneHierarchy();var node=PlacedNode(item.data.uid);if(node!=null)NavigateToSceneNode(node.id);}
 void NavigateToSceneNode(string id){
  ReconcileSceneHierarchy();var node=SceneEditorSelection(GraphNode(id))??GraphNode("island");
  var scopeLocation=HouseScopeLocation(node);if(scopeLocation!=null){NavigateToEditorLocation(scopeLocation);return;}
  CloseSpecialEditor();ownershipNodeId=null;graphMoveMenu=false;if(sidebarTab!=3)sidebarTab=0;sceneSidebarScroll=Vector2.zero;
  hierarchySelection=node.id;hierarchyFocus=SceneEditorScope(node)?.id??"island";hierarchyLegacy=false;
  if(!string.IsNullOrEmpty(node.interaction)&&SceneInteractionRegistry.Open(node.interaction,this,node.placedUid))return;
  var placed=FindItem(node.placedUid);var parent=ParentSceneNodeLocation(node);var context=parent==null?null:GraphNode(parent.node);var owner=FindItem(context?.placedUid);
  if(node.type==SceneNodeKind.Item&&owner!=null&&IsContainer(owner.data)){
   EnterContainerEditor(owner);if(parent.scope==EditorScope.HouseExterior)SetHouseExteriorEditorView();if(placed!=null&&parent.scope!=EditorScope.HouseExterior){var layers=Layers(owner.data);int level=layers.FindIndex(s=>s.id==placed.data.storey);if(level>=0)SetLevel(level);}
  }
  if(placed!=null)SelectPlacedItemEditor(placed);
  else if(node.type==SceneNodeKind.Item){hierarchySelection=node.id;hierarchyFocus=node.parent;selectionDepth=SelectionDepth.Item;selected=null;hierarchyLegacy=false;message=global::Seaside.LocalizedText.Get("8619493b389d053b")+node.name+global::Seaside.LocalizedText.Get("1d54983c4b61135a");}
  else message=global::Seaside.LocalizedText.Get("eb21bf740fc53474")+node.name;

 }
 bool ShowContainerRootContents(Placed house){var location=CurrentEditorLocation();if(location.scope!=EditorScope.Node)return false;var root=PlacedNode(house.data.uid);if(location.node==root?.id)return true;var parent=ParentEditorLocation(location);return parent?.scope==EditorScope.Node&&parent.node==root?.id;}
 List<SceneNode> ContainerSceneChildren(Placed house){var root=PlacedNode(house.data.uid);if(root==null)return new List<SceneNode>();return SceneEditorChildren(root.id).Where(n=>string.IsNullOrEmpty(n.houseScope)).Where(n=>{var parent=ParentSceneNodeLocation(n);return parent?.scope==EditorScope.Node&&parent.node==root.id;}).ToList();}
 bool DirectContainerMember(Placed item,Placed owner){var node=PlacedNode(item.data.uid);return node==null||node.parent==PlacedNode(owner.data.uid)?.id||GraphNode(node.parent)?.houseOwner==owner.data.uid;}
 bool InspectingUnbackedItem{get{var node=SceneEditorSelection(GraphNode(hierarchySelection));return !hierarchyLegacy&&selectionDepth==SelectionDepth.Item&&node?.type==SceneNodeKind.Item&&string.IsNullOrEmpty(node.placedUid)&&string.IsNullOrEmpty(node.sourceUid);}}
 void BindSpecialEditorContext(Placed owner){
  if(owner==null)return;ReconcileSceneHierarchy();var node=PlacedNode(owner.data.uid);if(node==null)return;
  hierarchySelection=node.id;hierarchyFocus=node.id;hierarchyLegacy=true;if(sidebarTab!=3)sidebarTab=0;
 }
 EditorLocation CurrentEditorLocation(){
  var owner=CurrentHouse();
  if(owner!=null){
   if(HouseExteriorScopeActive)return new EditorLocation{node=PlacedNode(owner.data.uid).id,scope=EditorScope.HouseExterior};
   if(owner.data.kind==MarinaKind&&yachtEditing)return ScopeLocation(owner,EditorScope.Route);
   if(selectedWindow){var target=ScopeLocation(owner,EditorScope.Window);target.outside=false;target.opening=JsonUtility.ToJson(selectedWindow.opening);var tag=selectedWindow.wall.GetComponent<FloorMembership>();if(tag)target.storey=tag.storey;var block=tag?owner.data.blocks.Find(b=>b.storey==target.storey&&BlockOwnsSurface(b,tag)):null;target.block=block==null?null:BlockUid(block);return target;}
   if(selectedBlock!=null){var target=ScopeLocation(owner,EditorScope.Block);target.outside=false;target.block=BlockUid(selectedBlock);target.storey=selectedBlock.storey;return target;}
   if(selectedFloor&&selected==owner){var target=ScopeLocation(owner,EditorScope.Surface);target.surface=selectedFloor.key;target.storey=selectedFloor.storey;target.outside=false;var block=OutdoorSurface(selectedFloor)?null:owner.data.blocks.Find(b=>b.storey==target.storey&&BlockOwnsSurface(b,selectedFloor));target.block=block==null?null:BlockUid(block);return target;}
  }
  if(selectionDepth==SelectionDepth.Item&&selected!=null){var node=PlacedNode(selected.data.uid);if(node!=null)return NodeLocation(node.id);}
  if(selectionDepth==SelectionDepth.Item&&SceneEditorSelection(GraphNode(hierarchySelection))?.type==SceneNodeKind.Item)return NodeLocation(hierarchySelection);
  if(owner!=null){
   if(selectionDepth==SelectionDepth.Floor)return ScopeLocation(owner,EditorScope.Storey);
   if(selectionDepth==SelectionDepth.Area)return ScopeLocation(owner,EditorScope.Area);
   if(selectionDepth==SelectionDepth.Structure)return ScopeLocation(owner,EditorScope.Structure);
   return NodeLocation(PlacedNode(owner.data.uid)?.id);
  }
  return NodeLocation(GraphNode(hierarchySelection)!=null?hierarchySelection:hierarchyFocus);
 }
 // Structural scopes are derived from the owning container's persisted data.
 // A direct scene parent always wins over proximity, pick order, or the open editor.
 EditorLocation ParentSceneNodeLocation(SceneNode node){
  if(node==null||string.IsNullOrEmpty(node.parent))return null;
  var parent=GraphNode(node.parent);var scopeLocation=HouseScopeLocation(parent);if(scopeLocation!=null)return scopeLocation;var item=FindItem(node.placedUid);var owner=FindItem(parent?.placedUid);
  if(owner!=null&&IsBuilding(owner.data)&&node.houseExterior)return new EditorLocation{node=parent.id,scope=EditorScope.HouseExterior};
  if(item!=null&&owner!=null&&!IsContainer(item.data)&&IsContainer(owner.data)&&Layers(owner.data).Any(s=>s.id==item.data.storey)){
   if(owner.data.kind==BoardwalkGroupKind)return new EditorLocation{node=parent.id,scope=EditorScope.Storey,storey=item.data.storey};
   if(IsBuilding(owner.data)){var location=new EditorLocation{node=parent.id,storey=item.data.storey,outside=false,scope=StructuralItem(item)?EditorScope.Structure:EditorScope.Storey};
    if(StructuralItem(item)){var local=owner.go.transform.InverseTransformPoint(item.go.transform.position);var block=owner.data.blocks.Find(b=>b.storey==item.data.storey&&b.ContainsFootprint(local));if(block!=null){location.scope=EditorScope.Block;location.block=BlockUid(block);}}return location;
   }
  }return NodeLocation(parent?.id);
 }
 EditorLocation ParentEditorLocation(EditorLocation location){
  if(location==null)return null;
  if(location.scope==EditorScope.Node){var node=SceneEditorSelection(GraphNode(location.node));return ParentSceneNodeLocation(node);}
  var parent=new EditorLocation{node=location.node,storey=location.storey,outside=location.outside,block=location.block};
  switch(location.scope){
   case EditorScope.Storey:case EditorScope.Route:case EditorScope.HouseExterior:return NodeLocation(location.node);
   case EditorScope.Area:parent.scope=EditorScope.Storey;parent.outside=false;parent.block=null;break;
   case EditorScope.Structure:parent.scope=EditorScope.Storey;parent.outside=false;parent.block=null;break;
   case EditorScope.Block:parent.scope=EditorScope.Structure;parent.outside=false;break;
   case EditorScope.Surface:case EditorScope.Window:
    var surfaceOwner=FindItem(GraphNode(location.node)?.placedUid);
    if(location.scope==EditorScope.Surface&&surfaceOwner!=null&&surfaceOwner.go.GetComponentsInChildren<FloorMembership>(true).Any(t=>t.key==location.surface&&t.storey==location.storey&&HouseExteriorSurface(t))){parent.scope=EditorScope.HouseExterior;parent.block=null;break;}
    parent.scope=string.IsNullOrEmpty(location.block)?EditorScope.Structure:EditorScope.Block;break;
  }return parent;
 }
 List<EditorLocation> EditorLocationPath(EditorLocation location){
  var path=new List<EditorLocation>();var seen=new HashSet<string>();
  for(var cursor=location;cursor!=null;cursor=ParentEditorLocation(cursor)){
   string key=cursor.node+":"+cursor.scope+":"+cursor.storey+":"+cursor.outside+":"+cursor.block;
   if(!seen.Add(key))break;path.Add(cursor);
  }path.Reverse();return path;
 }
 string EditorLocationName(EditorLocation location){
  var node=GraphNode(location.node);if(location.scope==EditorScope.Node)return node?.name??global::Seaside.LocalizedText.Get("e25c462c67f6bc1c");
  var owner=FindItem(node?.placedUid);if(owner==null)return node?.name??global::Seaside.LocalizedText.Get("e25c462c67f6bc1c");
  switch(location.scope){
   case EditorScope.Storey:var layers=Layers(owner.data);int index=layers.FindIndex(s=>s.id==location.storey);return index<0?global::Seaside.LocalizedText.Get("ce3b386bd714e8be"):LayerName(layers[index],index);
   case EditorScope.Area:return global::Seaside.LocalizedText.Get("ce3b386bd714e8be");
   case EditorScope.HouseExterior:return global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7");
   case EditorScope.Structure:return global::Seaside.LocalizedText.Get("3b15fa5b2ac08ae5");
   case EditorScope.Block:int block=owner.data.blocks.FindIndex(b=>b.uid==location.block);return global::Seaside.LocalizedText.Get("08b05505d88faa02")+(block+1).ToString("D2");
   case EditorScope.Surface:return selectedFloor&&selectedFloor.wall?global::Seaside.LocalizedText.Get("7e65f63dbae2c40d"):global::Seaside.LocalizedText.Get("81b23cc41c8292ab");
   case EditorScope.Window:return global::Seaside.LocalizedText.Get("81af0fe309e7181a");
   case EditorScope.Route:return global::Seaside.LocalizedText.Get("486b1df0634d143f");
   default:return node.name;
  }
 }
 void NavigateToEditorLocation(EditorLocation location){
  if(location==null)return;
  if(location.scope==EditorScope.Area)location.scope=EditorScope.Storey;location.outside=false;
  if(GraphNode(location.node)==null){NavigateToSceneNode(location.ancestors?.FirstOrDefault(id=>GraphNode(id)!=null)??"island");return;}
  if(location.scope==EditorScope.Node){NavigateToSceneNode(location.node);return;}
  var node=GraphNode(location.node);var owner=FindItem(node?.placedUid);if(owner==null){NavigateToSceneNode("island");return;}
  if(CurrentHouse()!=owner)NavigateToSceneNode(node.id);else{Cancel();ownershipNodeId=null;graphMoveMenu=false;BindSpecialEditorContext(owner);}
  if(location.scope==EditorScope.HouseExterior){SetHouseExteriorEditorView();return;}
  if(location.scope==EditorScope.Route){selected=owner;selectionDepth=SelectionDepth.House;yachtEditing=true;return;}if(!room)EnterContainerEditor(owner);
  var layers=Layers(owner.data);int index=layers.FindIndex(s=>s.id==location.storey);if(index<0){NavigateToSceneNode(node.id);return;}SetStoreyEditorView(index);
  if(location.scope==EditorScope.Storey)return;
  SetAreaEditorView(location.outside,location.scope!=EditorScope.Area);
  if(location.scope==EditorScope.Area||location.scope==EditorScope.Structure)return;
  var block=owner.data.blocks.Find(b=>b.uid==location.block);if(block!=null)SetRoomBlockEditorView(block);
  if(location.scope==EditorScope.Block)return;
  if(location.scope==EditorScope.Surface){var tag=owner.go.GetComponentsInChildren<FloorMembership>(true).FirstOrDefault(t=>t.storey==location.storey&&t.key==location.surface&&!t.itemMember);if(tag){Cancel();if(HouseExteriorSurface(tag)){interior=false;floorPreview=false;RefreshCutaway();RefreshFloorVisuals();}selected=owner;selectedFloor=tag;parentRoomBlock=block==null?null:BlockUid(block);selectionDepth=SelectionDepth.Item;}}
  else if(location.scope==EditorScope.Window){var handle=owner.go.GetComponentsInChildren<WindowHandle>(true).FirstOrDefault(w=>JsonUtility.ToJson(w.opening)==location.opening);if(handle){Cancel();selected=null;selectedWindow=handle;selectionDepth=SelectionDepth.Item;}}
 }
 void NavigateEditorParent(){
  if(!string.IsNullOrEmpty(ownershipNodeId)){ownershipNodeId=null;return;}
  if(positionEditing){EndPositionEdit();return;}if(hierarchyReposition){EndHierarchyReposition(true);return;}if(preview){var location=CurrentEditorLocation();Cancel();NavigateToEditorLocation(location);return;}
  var parent=ParentEditorLocation(CurrentEditorLocation());if(parent!=null)NavigateToEditorLocation(parent);
 }
 void LeaveSpecialEditor(){
  var owner=CurrentHouse();var node=owner==null?SceneEditorSelection(GraphNode(CurrentEditorLocation().node)):PlacedNode(owner.data.uid);
  NavigateToSceneNode(!string.IsNullOrEmpty(node?.parent)?node.parent:"island");
 }
 void DrawCanonicalHierarchyPath(){
  var path=EditorLocationPath(CurrentEditorLocation());if(path.Count==0)return;
  float width=Mathf.Max(80,Screen.width/UIScale-545),content=0;foreach(var location in path)content+=Mathf.Clamp(EditorLocationName(location).Length*14+25,68,180)+7;
  navigationPathScroll=GUI.BeginScrollView(new Rect(285,103,width,34),navigationPathScroll,new Rect(0,0,content,30),GUIStyle.none,GUIStyle.none);
  float x=0;foreach(var location in path){string name=EditorLocationName(location);float w=Mathf.Clamp(name.Length*14+25,68,180);if(GUI.Button(new Rect(x,0,w,30),name,button)){if(location.scope==EditorScope.Storey)CycleStoreyFromPath(location);else NavigateToEditorLocation(location);}x+=w+7;}GUI.EndScrollView();
 }
 void CycleStoreyFromPath(EditorLocation location){
  var owner=FindItem(GraphNode(location.node)?.placedUid);if(owner==null||!IsBuilding(owner.data)){NavigateToEditorLocation(location);return;}
  var layers=Layers(owner.data);int current=layers.FindIndex(s=>s.id==location.storey);int next=(Mathf.Max(0,current)+1)%layers.Count;
  NavigateToEditorLocation(new EditorLocation{node=location.node,scope=EditorScope.Storey,storey=layers[next].id});
  message=global::Seaside.LocalizedText.Get("543b8d1935f06493")+LayerName(layers[next],next)+global::Seaside.LocalizedText.Get("eaf4060c35c6b473");
 }
}
}
