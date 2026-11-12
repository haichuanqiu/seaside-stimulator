using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool outdoorArea;
 bool StructureScope=>!HouseExteriorScopeActive&&(selectionDepth==SelectionDepth.Structure||selectionDepth==SelectionDepth.Area);
 string AreaName=>HouseExteriorScopeActive?global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7"):global::Seaside.LocalizedText.Get("0246daeaec4ade49");
 int StructureLayer(Placed house)=>Layers(house.data)[Mathf.Clamp(activeLevel,0,Layers(house.data).Count-1)].id;
 static Vector3 ItemScale(Item data){var planar=data.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;return new Vector3(planar.x,data.heightScale>0?data.heightScale:1,planar.y)*data.scale;}
 StoreyStructure StructureState(Placed house,int layer,bool outdoor){
  if(house.data.structures==null)house.data.structures=new List<StoreyStructure>();
  var state=house.data.structures.Find(s=>s.storey==layer&&s.outdoor==outdoor);if(state==null){state=new StoreyStructure{storey=layer,outdoor=outdoor};house.data.structures.Add(state);}return state;
 }
 bool OutdoorItem(Placed item,Placed house){
  var node=PlacedNode(item.data.uid);for(var parent=GraphNode(node?.parent);parent!=null;parent=GraphNode(parent.parent))if(parent.houseOwner==house.data.uid){if(parent.houseScope=="exterior")return true;if(parent.houseScope=="storey")return false;}
  if(ItemSystem.Has(item.data.kind,ItemFeatures.WaterSurface))return true;
  if(item.data.area!=0)return item.data.area==2;
  if(item.data.kind==2||item.data.kind==1||item.data.kind==3||item.data.kind==31||IsRoof(item.data.kind)||item.data.kind==16||item.data.kind==26||item.data.kind==22)return true;
  if(item.data.kind==14)return false;
  var local=house.go.transform.InverseTransformPoint(item.go.transform.position);
  foreach(var b in house.data.blocks)if(b.storey==item.data.storey&&b.ContainsFootprint(local))return false;
  return true;
 }
 bool OutdoorSurface(FloorMembership tag){if(!tag||tag.wall)return false;if(tag.exterior)return true;var item=FindItem(tag.item);var owner=FindItem(tag.owner);return item!=null&&owner!=null&&item!=owner&&IsHouseExteriorMember(item,owner);}
 static bool StructuralItem(Placed item)=>item!=null&&ItemSystem.Has(item.data.kind,ItemFeatures.Structural);
 void SelectArea(bool outdoor,bool structure=false){var owner=CurrentHouse();if(owner==null)return;var target=ScopeLocation(owner,structure?EditorScope.Structure:EditorScope.Area);target.outside=false;if(!structure)target.scope=EditorScope.Storey;NavigateToEditorLocation(target);}
 void SetAreaEditorView(bool outdoor,bool structure=false){parentRoomBlock=null;Cancel();houseExteriorView=false;outdoorArea=false;selected=CurrentHouse();selectionDepth=structure?SelectionDepth.Structure:SelectionDepth.Area;childrenScroll=Vector2.zero;browseCatalog=false;}
 bool RouteAreaSelection(Placed item,Placed house,FloorMembership surface,WindowHandle window){
  bool hard=!window&&(surface&&!surface.itemMember||StructuralItem(item));
  if(selectionDepth==SelectionDepth.Floor&&hard){SelectArea(false,true);return true;}
  if(selectionDepth==SelectionDepth.Structure&&!hard){SelectStorey(activeLevel);return true;}return false;
 }
 List<ChildEntry> AreaChildren()=>AreaChildren(selectionDepth,outdoorArea);
 // Query another branch without temporarily changing the live editor selection.
 List<ChildEntry> AreaChildren(SelectionDepth depth,bool exteriorArea){
  var all=RawFloorChildren();var result=new List<ChildEntry>();var house=CurrentHouse();if(house==null)return result;bool structure=depth==SelectionDepth.Structure;
  if(structure){int layer=StructureLayer(house);foreach(var block in house.data.blocks)if(block.storey==layer)result.Add(new ChildEntry{block=block,label=BlockName(block)});}
  else result.Add(new ChildEntry{label=global::Seaside.LocalizedText.Get("3042074a36877bed"),area=0,structure=true});
  foreach(var child in all){bool hard=child.surface||child.block!=null||child.item!=null&&StructuralItem(child.item);if(hard!=structure||child.block!=null)continue;
   if(structure&&child.surface&&house.data.blocks.Exists(b=>b.storey==child.surface.storey&&BlockOwnsSurface(b,child.surface)))continue;
   if(structure&&child.item!=null){var point=house.go.transform.InverseTransformPoint(child.item.go.transform.position);if(house.data.blocks.Exists(b=>b.storey==child.item.data.storey&&b.ContainsFootprint(point)))continue;}
   if(child.surface&&child.surface.exterior)child.label=global::Seaside.LocalizedText.Get("566e4360391c6b50");result.Add(child);
  }return result;
 }
 List<Renderer> StructureRenderers(){
  var result=new List<Renderer>();var house=CurrentHouse();if(house==null)return result;
  foreach(var child in RawFloorChildren()){
   
   bool hard=child.surface||child.block!=null||child.item!=null&&StructuralItem(child.item);if(selectionDepth==SelectionDepth.Structure&&!hard)continue;
   if(child.surface){foreach(var r in child.surface.GetComponentsInChildren<Renderer>())if(!r.GetComponentInParent<WindowHandle>())result.Add(r);}
   else if(child.item!=null)result.AddRange(child.item.go.GetComponentsInChildren<Renderer>());
   else if(child.window)result.AddRange(child.window.GetComponentsInChildren<Renderer>());
  }return result;
 }
 Vector3 StructurePosition(Placed house,int layer){
  if(!outdoorArea){Vector3 sum=Vector3.zero;int count=0;foreach(var b in house.data.blocks)if(b.storey==layer){sum+=b.origin;count++;}return count>0?house.go.transform.TransformPoint(sum/count):GroupPosition(house,layer);}
  var state=StructureState(house,layer,true);var p=house.data.baseFloorOffset+state.offset;return house.go.transform.TransformPoint(p);
 }
 void TransformStructure(Placed house,int layer,Vector3 worldDelta,Vector2 ratio,Vector3? resizePivot=null,bool repositionContents=false){
  if(IsBuilding(house.data)&&selectionDepth==SelectionDepth.Structure&&selectedFloor==null){bool previous=outdoorArea;try{outdoorArea=false;TransformStructurePart(house,layer,worldDelta,ratio,resizePivot,repositionContents);}finally{outdoorArea=previous;}return;}
  TransformStructurePart(house,layer,worldDelta,ratio,resizePivot,repositionContents);
 }
 void TransformStructurePart(Placed house,int layer,Vector3 worldDelta,Vector2 ratio,Vector3? resizePivot=null,bool repositionContents=false){
  var state=StructureState(house,layer,outdoorArea);var local=house.go.transform.InverseTransformVector(worldDelta);var pivot=resizePivot??house.go.transform.InverseTransformPoint(StructurePosition(house,layer));
  // Capture membership before resizing/moving the volume changes spatial classification.
  var contents=new List<Placed>();foreach(var p in objects)if(p.data.owner==house.data.uid&&p.data.storey==layer&&!IsHouseExteriorMember(p,house)&&(!outdoorArea||OutdoorItem(p,house)))contents.Add(p);
  if(!outdoorArea){
   foreach(var opening in house.data.windows){
    int axis=-1,sign=1;
    foreach(var b in house.data.blocks)if(b.storey==layer&&b.TryOpeningFace(opening,false,out axis,out sign))break;
    if(axis<0)continue;opening.defaultEntranceDoor=false;var anchor=opening.anchor;
    // Preserve the independent window's size and position along its wall.
    if(repositionContents)anchor=GroupResizeRules.Point(anchor,pivot,ratio);else anchor[axis]=pivot[axis]+(anchor[axis]-pivot[axis])*(axis==0?ratio.x:ratio.y);anchor+=local;opening.anchor=anchor;opening.anchored=true;opening.wall=BuildingGeometry.PlaneIndex(axis,sign,anchor[axis]);
   }
   foreach(var wall in house.data.interiorWalls)if(wall.storey==layer)InteriorWallData.Transform(wall,pivot,ratio,local);
   if(house.data.roomPlanLoosePoints!=null)foreach(var point in house.data.roomPlanLoosePoints)if(point.storey==layer){var p=GroupResizeRules.Point(new Vector3(point.position.x,0,point.position.y),pivot,ratio)+local;point.position=new Vector2(p.x,p.z);}
   foreach(var b in house.data.blocks)if(b.storey==layer){var d=b.origin-pivot;b.origin=pivot+new Vector3(d.x*ratio.x,d.y,d.z*ratio.y)+local;b.size=new Vector3(b.size.x*ratio.x,b.size.y,b.size.z*ratio.y);}
   if(layer==RoofStoreyId)house.data.roofLayerOffset+=local;
   RebuildHouseEnvelope(house);
  }
  if(outdoorArea){var canonical=house.data.baseFloorOffset+state.offset;state.offset+=new Vector3((canonical.x-pivot.x)*(ratio.x-1),0,(canonical.z-pivot.z)*(ratio.y-1));}
  state.offset+=local;state.scaleX*=ratio.x;state.scaleZ*=ratio.y;
  foreach(var p in contents){
   bool structural=StructuralItem(p)||repositionContents&&IsRoof(p.data.kind);
   if(structural||repositionContents)GroupResizeRules.Apply(p.data,house.go.transform.localToWorldMatrix,pivot,ratio,structural);
   p.data.position+=worldDelta;if(structural)p.go.transform.localScale=ItemScale(p.data);
   p.go.transform.position=p.data.position;InitializeFloors(p);
  }
  InitializeFloors(house);RefreshCutaway();RefreshFloorVisuals();RefreshPositionCuts();
 }
 void ApplyExteriorStructure(Placed house){
  foreach(Transform child in house.go.transform){
   if(!child.GetComponent<HouseExteriorPart>())continue;
   var tag=child.GetComponent<FloorMembership>();int layer=tag&&tag.storey!=0?tag.storey:house.data.baseStorey;var state=StructureState(house,layer,true);
   var applied=child.GetComponent<StructureGeometryState>()??child.gameObject.AddComponent<StructureGeometryState>();var basePoint=house.data.baseFloorOffset;
   var p=child.localPosition-basePoint-applied.offset;child.localPosition=basePoint+state.offset+new Vector3(p.x/applied.scale.x*state.scaleX,p.y,p.z/applied.scale.y*state.scaleZ);
   child.localScale=Vector3.Scale(child.localScale,new Vector3(state.scaleX/applied.scale.x,1,state.scaleZ/applied.scale.y));applied.offset=state.offset;applied.scale=new Vector2(state.scaleX,state.scaleZ);
  }
 }
 void DrawStructureControls(Placed house,float x,float y,bool onlyDeck=false){
  int layer=onlyDeck&&selectedFloor?selectedFloor.storey:StructureLayer(house);var state=StructureState(house,layer,outdoorArea);var position=StructurePosition(house,layer);var next=position;
  for(int row=0;row<3;row++){int a=row==0?0:row==1?2:1;GUI.Label(new Rect(x,y+row*80,185,24),(a==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):a==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed"))+"  "+position[a].ToString("F3")+" m",small);next[a]=FineSlider(new Rect(x,y+row*80+29,185,20),position[a],-100,250,false,PositionAnchors(a),"structure:"+house.data.uid+":"+layer+":"+outdoorArea+":"+a);}
  GUI.Label(new Rect(x,y+240,185,24),global::Seaside.LocalizedText.Get("d3eb65f8fac8ae84")+state.scaleX.ToString("F2"),small);float sx=FineSlider(new Rect(x,y+269,185,20),state.scaleX,.2f,5,false,null,"structureScaleX:"+outdoorArea);
  GUI.Label(new Rect(x,y+320,185,24),global::Seaside.LocalizedText.Get("a1f1f27824d180a2")+state.scaleZ.ToString("F2"),small);float sz=FineSlider(new Rect(x,y+349,185,20),state.scaleZ,.2f,5,false,null,"structureScaleZ:"+outdoorArea);
  if((next-position).sqrMagnitude>.0000001f||Mathf.Abs(sx-state.scaleX)>.00001f||Mathf.Abs(sz-state.scaleZ)>.00001f){BeginParameterChange();if(onlyDeck)TransformExteriorDeck(house,next-position,new Vector2(sx/state.scaleX,sz/state.scaleZ));else TransformStructure(house,layer,next-position,new Vector2(sx/state.scaleX,sz/state.scaleZ));}
 }
 bool DrawStructureInspector(float x){
  if(preview||!room)return false;
  bool deck=selectedFloor&&selected!=null&&IsBuilding(selected.data)&&selectedFloor.exterior&&!selectedFloor.seam;
  bool leaf=selected!=null&&selectedBlock==null&&selectionDepth==SelectionDepth.Item&&StructuralItem(selected);
  if(!StructureScope&&!deck&&!leaf)return false;var house=CurrentHouse();if(house==null||!IsBuilding(house.data))return false;
  if(leaf)return DrawPlanarFloorInspector(x,selected);
  if(deck)outdoorArea=true;
  hierarchyInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),hierarchyInspectorScroll,new Rect(0,0,185,690));
  GUI.Label(new Rect(0,0,185,34),global::Seaside.LocalizedText.Get("728239c2b11f64cd"),small);
  GUI.Label(new Rect(0,44,185,64),(deck?global::Seaside.LocalizedText.Get("879368ebf9678ed9"):AreaName+global::Seaside.LocalizedText.Get("9f46a0ae43f5883a")),small);DrawStructureControls(house,0,116,deck);
  DrawHierarchyRepositionButton(new Rect(0,510,185,32));
  GUI.Label(new Rect(0,556,185,65),global::Seaside.LocalizedText.Get("47a8409ca6b1ac6b"),small);
  GUI.EndScrollView();return true;
 }
 bool DrawPlanarFloorInspector(float x,Placed item){
  selectedInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),selectedInspectorScroll,new Rect(0,0,185,700));
  GUI.Label(new Rect(0,0,185,45),(item.data.generator=="seaPlatform"?global::Seaside.LocalizedText.Get("8861e05218be7e6b"):global::Seaside.LocalizedText.Get("003dc2cc02c7c78e"))+global::Seaside.LocalizedText.Get("b2d2cdb9e1c39c71"),small);
  var pos=item.data.position;var next=pos;for(int row=0;row<3;row++){int a=row==0?0:row==1?2:1;GUI.Label(new Rect(0,55+row*80,185,24),(a==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):a==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed"))+"  "+pos[a].ToString("F3")+" m",small);next[a]=FineSlider(new Rect(0,84+row*80,185,20),pos[a],-100,250,false,PositionAnchors(a),"floor:"+item.data.uid+":"+a);}
  var planar=item.data.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;
  GUI.Label(new Rect(0,300,185,24),global::Seaside.LocalizedText.Get("d3eb65f8fac8ae84")+planar.x.ToString("F2"),small);float sx=FineSlider(new Rect(0,329,185,20),planar.x,.2f,5,false,null,"floorScaleX");
  GUI.Label(new Rect(0,380,185,24),global::Seaside.LocalizedText.Get("c53472d7dee71980")+planar.y.ToString("F2"),small);float sz=FineSlider(new Rect(0,409,185,20),planar.y,.2f,5,false,null,"floorScaleY");
  GUI.Label(new Rect(0,460,185,24),global::Seaside.LocalizedText.Get("5e98582cce8f23b2")+item.data.rotation.ToString("F1")+"°",small);float turn=FineSlider(new Rect(0,489,185,20),Mathf.Repeat(item.data.rotation,360),0,360,false,null,"floorTurn");
  if((next-pos).sqrMagnitude>.0000001f||Mathf.Abs(sx-planar.x)>.00001f||Mathf.Abs(sz-planar.y)>.00001f||Mathf.Abs(Mathf.DeltaAngle(turn,item.data.rotation))>.00001f){BeginParameterChange();item.data.position=next;item.data.rotation=turn;item.data.planarScale=new Vector2(sx,sz);item.go.transform.SetPositionAndRotation(next,Quaternion.Euler(0,turn,0));item.go.transform.localScale=ItemScale(item.data);InitializeFloors(item);RefreshPositionCuts();}
  if(GUI.Button(new Rect(0,645,88,34),global::Seaside.LocalizedText.Get("b3fa06b3b464a867"),button))BeginCopyOrMove(true);DrawPositionEditButton(new Rect(95,645,88,34));
  GUI.Label(new Rect(0,550,185,34),global::Seaside.LocalizedText.Get("cf4469a1a2980163"),small);
  if(GUI.Button(new Rect(0,595,88,34),global::Seaside.LocalizedText.Get("63d90d977348ab1f"),button))BeginCopyOrMove(false);if(GUI.Button(new Rect(95,595,88,34),global::Seaside.LocalizedText.Get("2f9daa828907b93f"),button))Delete();GUI.EndScrollView();return true;
 }
}
}
