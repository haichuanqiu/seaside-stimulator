using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 enum SelectionDepth {World,House,Floor,Item,Area,Structure}
 SelectionDepth selectionDepth;Vector2 childrenScroll;bool browseCatalog;
 class ChildEntry {public string label;public SceneNode node;public Placed item;public FloorMembership surface;public WindowHandle window;public RoomBlock block;public int area=-1;public bool structure;}
 readonly Dictionary<string,Matrix4x4> houseMatrices=new Dictionary<string,Matrix4x4>();
 readonly Dictionary<string,Quaternion> houseRotations=new Dictionary<string,Quaternion>();
 string HierarchyTitle=>!room&&!hierarchyLegacy&&GraphNode(hierarchySelection)!=null?GraphNode(hierarchySelection).name:StructureScope?AreaName+(selectionDepth==SelectionDepth.Structure?global::Seaside.LocalizedText.Get("a3d7292ea864edfe"):""):selectedWindow?(selectedWindow.opening.slidingDoor?global::Seaside.LocalizedText.Get("8a3f361cb3c94afe"):selectedWindow.opening.door?global::Seaside.LocalizedText.Get("b22dc052b9beb6d1"):selectedWindow.opening.panoramic?global::Seaside.LocalizedText.Get("ec04dae8491e96cd"):global::Seaside.LocalizedText.Get("6d1c96283e0cdb25")):preview&&tool>=0?ResortGeometry.Names[tool]:selectionDepth==SelectionDepth.Floor?CurrentLayerName:SelectedExteriorDeck?global::Seaside.LocalizedText.Get("3971834d17afbf43"):selectedFloor?(selectedFloor.wall?global::Seaside.LocalizedText.Get("fba860afc099fdd6"):global::Seaside.LocalizedText.Get("ddcd11551c7ccbe0")):selectedBlock!=null?BlockName(selectedBlock):selected!=null?(selected.data.generator=="seaPlatform"?global::Seaside.LocalizedText.Get("8861e05218be7e6b"):selected.data.generatedHouse?(PlacedNode(selected.data.uid)?.name??selected.data.generatedHouseName):ResortGeometry.Names[selected.data.preset==LagoonPalace.Key?17:selected.data.kind]):global::Seaside.LocalizedText.Get("ec7f23294cc5036e");
 void DrawHierarchyPath(){DrawCanonicalHierarchyPath();}
 void SyncOwnedTransforms(){
  ReconcileSceneHierarchy();BindHierarchyOwners();
  SyncMarinaBerth();
  foreach(var h in objects)if(IsContainer(h.data)){var matrix=h.go.transform.localToWorldMatrix;var angle=h.go.transform.rotation;if(houseMatrices.TryGetValue(h.data.uid,out var previous)&&matrix!=previous){var delta=matrix*previous.inverse;var turn=angle*Quaternion.Inverse(houseRotations[h.data.uid]);float ratio=matrix.GetColumn(0).magnitude/Mathf.Max(.0001f,previous.GetColumn(0).magnitude);foreach(var p in objects)if(p.data.owner==h.data.uid&&p.data.kind!=YachtKind){p.data.position=delta.MultiplyPoint3x4(p.data.position);p.data.rotation=(turn*Quaternion.Euler(0,p.data.rotation,0)).eulerAngles.y;if(StructuralItem(p)||IsRoof(p.data.kind)||p.data.kind==4)p.data.scale*=ratio;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));p.go.transform.localScale=ItemScale(p.data);}}
   houseMatrices[h.data.uid]=matrix;houseRotations[h.data.uid]=angle;
  }
 }
 void SelectHouseNode(Placed house){NavigateToPlacedItem(house);}
 void EnterContainerEditor(Placed house){if(house==null)return;if(house.data.kind==MarinaKind){EnterMarinaEditor(house);return;}parentRoomBlock=null;EnterRoom(house.go);selected=house;selectionDepth=SelectionDepth.House;childrenScroll=Vector2.zero;browseCatalog=false;message=global::Seaside.LocalizedText.Get("8619493b389d053b")+ContainerName+global::Seaside.LocalizedText.Get("d8e08bea9b9ae10f");}
 void SelectItemNode(Placed item){NavigateToPlacedItem(item);}
 void SelectPlacedItemEditor(Placed item){if(item==null)return;Cancel();selected=item;if(item.data.kind==YachtKind)BindYachtItem(item);selectedFloor=null;selectedBlock=null;selectionDepth=SelectionDepth.Item;browseCatalog=false;catalogScroll=Vector2.zero;var node=SceneEditorSelection(PlacedNode(item.data.uid));hierarchySelection=node?.id;hierarchyFocus=SceneEditorScope(node)?.id??"island";hierarchyLegacy=true;message=global::Seaside.LocalizedText.Get("8619493b389d053b")+ResortGeometry.Names[item.data.kind]+global::Seaside.LocalizedText.Get("9a2157256ba87ac2");}
 void HierarchyBack(){NavigateEditorParent();}
 void UndoHierarchy(){if(history.Count==0)return;var location=CurrentEditorLocation();var parent=ParentEditorLocation(location);Cancel();Restore(history.Pop());NavigateToEditorLocation(GraphNode(location.node)==null&&parent!=null?parent:location);message=global::Seaside.LocalizedText.Get("fef96e34f77b742b");}
 void PickHierarchy(Vector2 point){
  if(PickBezierKey(point))return;ReconcileSceneHierarchy();
  var hits=Physics.RaycastAll(cam.ScreenPointToRay(point),400,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  float blocker=400;foreach(var hit in hits){var r=hit.transform.GetComponent<Renderer>();if(r&&!r.enabled||hit.transform.GetComponentInParent<PlacementPreview>())continue;blocker=hit.distance;break;}
  if(WaterPropFloat.TryPick(cam.ScreenPointToRay(point),blocker,out var floatingProp,out _)){var floatingItem=WalkPlaced(floatingProp.transform);if(floatingItem!=null){var floatingNode=SceneEditorSelection(PlacedNode(floatingItem.data.uid));if(floatingNode!=null){NavigateToSceneNode(floatingNode.id);return;}}}
  foreach(var hit in hits){
   foreach(var primitive in primitiveObjects)if(primitive.Value&&hit.transform.IsChildOf(primitive.Value.transform)){NavigateToSceneNode(primitive.Key);return;}
   var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;
   var item=objects.Find(p=>p.go&&hit.transform.IsChildOf(p.go.transform));if(item==null)continue;
   var node=SceneEditorSelection(PlacedNode(item.data.uid));if(node==null)continue;
   var owner=CurrentHouse();
   // Only geometry belonging to the active building is drilled into by its editor.
   // Every independent object, including curves, uses its canonical scene node.
   if(owner!=item||room!=item.go||!IsBuilding(item.data)){NavigateToSceneNode(node.id);return;}
   var surface=hit.transform.GetComponentInParent<FloorMembership>();var window=hit.transform.GetComponentInParent<WindowHandle>();
   int id=surface?surface.storey:ClosestStorey(owner,owner.go.transform.InverseTransformPoint(hit.point).y);
   if(window){var tag=window.wall.GetComponent<FloorMembership>();if(tag)id=tag.storey;}
   var layers=Layers(owner.data);int level=Mathf.Max(0,layers.FindIndex(l=>l.id==id));
   if(selectionDepth==SelectionDepth.House||level!=activeLevel){NavigateToEditorLocation(new EditorLocation{node=node.id,scope=EditorScope.Storey,storey=layers[level].id});return;}
   if(RouteAreaSelection(item,owner,surface,window))return;
   if(window){SelectChild(new ChildEntry{window=window});return;}
   if(surface&&!surface.itemMember){
    var block=OutdoorSurface(surface)?null:owner.data.blocks.Find(b=>b.storey==id&&BlockOwnsSurface(b,surface));
    if(block!=null&&ParentRoomBlock()!=block){SelectChild(new ChildEntry{block=block});return;}
    SelectChild(new ChildEntry{surface=surface});return;
   }return;
  }
  if(room&&(selectionDepth==SelectionDepth.Item||StructureScope))NavigateEditorParent();
 }
 List<ChildEntry> RawFloorChildren(){
  var result=new List<ChildEntry>();var house=CurrentHouse();if(house==null)return result;int id=Layers(house.data)[Mathf.Clamp(activeLevel,0,Layers(house.data).Count-1)].id;
  foreach(var p in objects)if(p.data.owner==house.data.uid&&p.data.storey==id&&!IsHouseExteriorMember(p,house)&&SceneEditorVisibleItem(p)&&DirectContainerMember(p,house))result.Add(new ChildEntry{item=p,label=ResortGeometry.Names[p.data.kind]});
  foreach(var tag in house.go.GetComponentsInChildren<FloorMembership>(true))if(tag.storey==id&&!tag.itemMember&&!HouseExteriorSurface(tag)&&!tag.seam&&SurfaceAvailable(house,tag))result.Add(new ChildEntry{surface=tag,label=tag.GetComponent<InteriorWallIdentity>()?global::Seaside.LocalizedText.Get("c015b7efe16be413")+tag.name:tag.wall?global::Seaside.LocalizedText.Get("7e65f63dbae2c40d"):global::Seaside.LocalizedText.Get("81b23cc41c8292ab")});
  foreach(var handle in house.go.GetComponentsInChildren<WindowHandle>(true)){var tag=handle.wall.GetComponent<FloorMembership>();if(tag&&tag.storey==id&&SurfaceAvailable(house,tag))result.Add(new ChildEntry{window=handle,label=handle.opening.slidingDoor?global::Seaside.LocalizedText.Get("8a3f361cb3c94afe"):handle.opening.door?global::Seaside.LocalizedText.Get("b22dc052b9beb6d1"):handle.opening.panoramic?global::Seaside.LocalizedText.Get("ec04dae8491e96cd"):global::Seaside.LocalizedText.Get("6d1c96283e0cdb25")});}
  foreach(var b in house.data.blocks)if(b.storey==id)result.Add(new ChildEntry{block=b,label=global::Seaside.LocalizedText.Get("623df2123b0a946c")});return result;
 }
 bool SurfaceAvailable(Placed house,FloorMembership tag){var surface=tag.GetComponent<BuildingSurface>();if(surface&&surface.retired)return false;var partition=tag.GetComponent<InteriorWallIdentity>();if(partition&&partition.retired)return false;return !house.data.floorOverrides.Exists(value=>value.key==tag.key&&value.removed);}
 void SelectChild(ChildEntry entry){
  if(entry.node!=null){NavigateToSceneNode(entry.node.id);return;}
  if(entry.item!=null){NavigateToPlacedItem(entry.item);return;}var owner=CurrentHouse();if(owner==null)return;
  if(entry.area>=0){var target=ScopeLocation(owner,entry.structure?EditorScope.Structure:EditorScope.Area);target.outside=false;NavigateToEditorLocation(target);return;}
  if(entry.block!=null){var target=ScopeLocation(owner,EditorScope.Block);target.block=BlockUid(entry.block);target.storey=entry.block.storey;target.outside=false;NavigateToEditorLocation(target);return;}
  if(entry.surface){var target=ScopeLocation(owner,EditorScope.Surface);target.storey=entry.surface.storey;target.surface=entry.surface.key;target.outside=false;var block=OutdoorSurface(entry.surface)?null:owner.data.blocks.Find(b=>b.storey==target.storey&&BlockOwnsSurface(b,entry.surface));target.block=block==null?null:BlockUid(block);NavigateToEditorLocation(target);return;}
  if(entry.window){var target=ScopeLocation(owner,EditorScope.Window);target.opening=JsonUtility.ToJson(entry.window.opening);target.outside=false;var tag=entry.window.wall.GetComponent<FloorMembership>();if(tag)target.storey=tag.storey;var block=tag?owner.data.blocks.Find(b=>b.storey==target.storey&&BlockOwnsSurface(b,tag)):null;target.block=block==null?null:BlockUid(block);NavigateToEditorLocation(target);}
 }
 bool DrawHierarchyInspector(float x){
  if(preview||selectedWindow||selectionDepth==SelectionDepth.Item||!room)return false;var house=CurrentHouse();if(house==null)return false;
  hierarchyInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),hierarchyInspectorScroll,new Rect(0,0,185,475));
  if(selectionDepth==SelectionDepth.House&&IsBuilding(house.data)){GUI.Label(new Rect(0,0,185,35),global::Seaside.LocalizedText.Get("25c37fad15c0ef6f"),small);if(GUI.Button(new Rect(0,40,185,30),global::Seaside.LocalizedText.Get("0d5d474e2460fc91"),button)){var node=PlacedNode(house.data.uid);if(node!=null){ownershipNodeId=node.id;ownershipScroll=Vector2.zero;}}}
  else GUI.Label(new Rect(0,0,185,62),selectionDepth==SelectionDepth.House?global::Seaside.LocalizedText.Get("49c4f7ed834a6ddd"):global::Seaside.LocalizedText.Get("4c2656e6d51ec61d"),small);
  DrawGroupPositionSliders(house,0,78);DrawHierarchyRepositionButton(new Rect(0,325,185,34));
  GUI.Label(new Rect(0,382,185,65),global::Seaside.LocalizedText.Get("0ef773505ad4d6ec"),small);
  GUI.EndScrollView();return true;
 }
}
}
