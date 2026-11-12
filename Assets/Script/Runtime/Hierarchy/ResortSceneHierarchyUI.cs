using System;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector2 graphInspectorScroll;bool graphMoveMenu;string ownershipNodeId;Vector2 ownershipScroll;
 string NodeTypeName(SceneNode n)=>n.type==SceneNodeKind.Island?global::Seaside.LocalizedText.Get("5eb6f9b6aaed8019"):n.type==SceneNodeKind.Region?global::Seaside.LocalizedText.Get("be9a84e045e6046a"):n.type==SceneNodeKind.Layer?(string.IsNullOrEmpty(n.interaction)?global::Seaside.LocalizedText.Get("ab033612a2daa62e"):global::Seaside.LocalizedText.Get("36a8995ead240d07")):n.type==SceneNodeKind.Item?global::Seaside.LocalizedText.Get("7c89d6ebe1f9c88d"):global::Seaside.LocalizedText.Get("2568613f2f3cac4f");
 void DrawSceneGraphSidebar(){
  ReconcileSceneHierarchy();var focus=SceneEditorScope(GraphNode(hierarchyFocus))??GraphNode("island");hierarchyFocus=focus.id;if(IsBuildingLayer(focus)){OpenBuildingHierarchy(focus.placedUid);DrawSceneSidebar();return;}float h=Screen.height/UIScale;
  GUI.Label(new Rect(27,164,220,43),NodeTypeName(focus)+" / "+focus.name,small);
  if(GUI.Button(new Rect(26,211,106,33),string.IsNullOrEmpty(focus.parent)?global::Seaside.LocalizedText.Get("5eb6f9b6aaed8019"):global::Seaside.LocalizedText.Get("2bab713fde4ebc53"),button))NavigateEditorParent();
  if(GUI.Button(new Rect(139,211,106,33),global::Seaside.LocalizedText.Get("650efb1ba66d5e88"),button)){NavigateToSceneNode("island");}
  var children=SceneEditorChildren(focus.id).ToArray();float listHeight=Mathf.Max(100,h-550);
  sceneSidebarScroll=GUI.BeginScrollView(new Rect(26,257,225,listHeight),sceneSidebarScroll,new Rect(0,0,204,Mathf.Max(listHeight,children.Length*42)));
  for(int i=0;i<children.Length;i++){var n=children[i];var old=GUI.backgroundColor;GUI.backgroundColor=hierarchySelection==n.id?new Color(.25f,.65f,.58f):old;if(GUI.Button(new Rect(0,i*42,201,36),"["+NodeTypeName(n)+"] "+n.name,button))ActivateSceneNode(n.id);GUI.backgroundColor=old;}GUI.EndScrollView();
  if(children.Length==0)GUI.Label(new Rect(30,275,204,60),global::Seaside.LocalizedText.Get("7ad0ff4d8481d4e8"),small);
  float y=h-280;
  if(focus.type==SceneNodeKind.Island){if(GUI.Button(new Rect(26,y,219,32),global::Seaside.LocalizedText.Get("69ec47c9202c8ffb"),button))CreateGraphNode(SceneNodeKind.Region,global::Seaside.LocalizedText.Get("4270bcc476cfecc4"));}
  else {if(GUI.Button(new Rect(26,y,219,32),global::Seaside.LocalizedText.Get("2d80fc9ec978eced"),button))CreateGraphNode(SceneNodeKind.Layer,global::Seaside.LocalizedText.Get("679beee219749980"));}
  if(focus.type!=SceneNodeKind.Island&&GUI.Button(new Rect(26,y+39,219,32),global::Seaside.LocalizedText.Get("c7e9d2a68e10eb00"),button)){sidebarTab=1;hierarchyPlacementParent=focus.id;}
  GUI.Label(new Rect(28,y+80,215,68),global::Seaside.LocalizedText.Get("c812a7cb6ff13607"),small);
 }
 bool DrawSceneGraphInspector(float x){
  if(DrawHierarchyOwnershipInspector(x)||DrawHouseExteriorInspector(x))return true;
  if(room&&!InspectingUnbackedItem||hierarchyLegacy||preview)return false;var n=SceneEditorSelection(GraphNode(hierarchySelection));if(n==null)return false;
  if(n.type==SceneNodeKind.Region){DrawRegionContentsInspector(x,n);return true;}
  if(IsBuildingLayer(n)){OpenBuildingHierarchy(n.placedUid);return true;}
  float available=Mathf.Max(120,Screen.height/UIScale-380);graphInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,available),graphInspectorScroll,new Rect(0,0,185,graphMoveMenu?950+sceneHierarchy.nodes.Count*36:950));float y=0;
  GUI.Label(new Rect(0,y,185,24),NodeTypeName(n)+(string.IsNullOrEmpty(n.interaction)?"":" / "+n.interaction),small);y+=30;
  var name=GUI.TextField(new Rect(0,y,185,28),n.name??"");if(name!=n.name){BeginParameterChange();n.name=name;}y+=42;
  if(!string.IsNullOrEmpty(n.interaction)&&GUI.Button(new Rect(0,y,185,34),global::Seaside.LocalizedText.Get("967f71bf20010314"),button)){var id=n.placedUid;if(!SceneInteractionRegistry.Open(n.interaction,this,id))message=global::Seaside.LocalizedText.Get("018c8fa3d3ffea15")+n.interaction;}if(!string.IsNullOrEmpty(n.interaction))y+=46;
  else if(!string.IsNullOrEmpty(n.placedUid)&&GUI.Button(new Rect(0,y,185,34),global::Seaside.LocalizedText.Get("9e8f29473b4fb292"),button)){NavigateToSceneNode(n.id);}if(string.IsNullOrEmpty(n.interaction)&&!string.IsNullOrEmpty(n.placedUid))y+=46;
  if(n.type!=SceneNodeKind.Island){var p=FindItem(!string.IsNullOrEmpty(n.placedUid)?n.placedUid:n.sourceUid);var pos=GraphPosition(n);float angle=p!=null?p.data.rotation:n.angles.y,size=p!=null?p.data.scale:n.localScale.x;var next=pos;
   GUI.Label(new Rect(0,y,185,25),n.type==SceneNodeKind.Item?global::Seaside.LocalizedText.Get("c66f56b3e043a050"):global::Seaside.LocalizedText.Get("eedac3ede6639428"),small);y+=30;
   for(int a=0;a<3;a++){GUI.Label(new Rect(0,y,185,22),"XYZ"[a]+"  "+pos[a].ToString("F2"),small);next[a]=FineSlider(new Rect(0,y+26,185,20),pos[a],-1000,1000);y+=58;}
   GUI.Label(new Rect(0,y,185,22),global::Seaside.LocalizedText.Get("5e98582cce8f23b2")+angle.ToString("F1"),small);float nextAngle=FineSlider(new Rect(0,y+26,185,20),Mathf.Repeat(angle,360),0,360);y+=58;
   GUI.Label(new Rect(0,y,185,22),global::Seaside.LocalizedText.Get("47097e090d7d8667")+size.ToString("F2"),small);float nextSize=FineSlider(new Rect(0,y+26,185,20),size,.05f,20);y+=62;
   if(next!=pos||Mathf.Abs(Mathf.DeltaAngle(angle,nextAngle))>.00001f||Mathf.Abs(nextSize-size)>.00001f){BeginParameterChange();TransformGraphNode(n,next,nextAngle,nextSize);}
  }

  if(n.type!=SceneNodeKind.Island){if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("a2d803f7e8ffb084"),button)){graphMoveMenu=!graphMoveMenu;}y+=42;}
  if(graphMoveMenu){foreach(var candidate in sceneHierarchy.nodes.ToArray()){if(candidate.type==SceneNodeKind.Item||candidate.type==SceneNodeKind.Primitive||!ValidGraphDestination(n,candidate))continue;if(GUI.Button(new Rect(0,y,185,30),global::Seaside.LocalizedText.Get("8928b867f6c26c67")+candidate.name,button)){Remember();ReparentGraphNode(n.id,candidate.id);graphMoveMenu=false;NavigateToSceneNode(n.id);break;}y+=36;}}
  bool body=string.IsNullOrEmpty(n.placedUid)&&!string.IsNullOrEmpty(n.sourceUid)&&n.type==SceneNodeKind.Item;
  if(n.type!=SceneNodeKind.Island&&!body&&GUI.Button(new Rect(0,y,185,32),n.type==SceneNodeKind.Item?global::Seaside.LocalizedText.Get("69e433394718851e"):global::Seaside.LocalizedText.Get("1818a99a18bf56a8"),button))DeleteGraphNode(n);
  GUI.EndScrollView();return true;
 }
 void DrawRegionContentsInspector(float x,SceneNode region){
  var children=SceneEditorChildren(region.id);float available=Mathf.Max(120,Screen.height/UIScale-380);
  graphInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,available),graphInspectorScroll,new Rect(0,0,185,Mathf.Max(available,58+children.Count*40)));
  GUI.Label(new Rect(0,0,185,42),children.Count==0?global::Seaside.LocalizedText.Get("f967e14322518536"):global::Seaside.LocalizedText.Get("d027cac94e86f337")+children.Count+global::Seaside.LocalizedText.Get("d4e36e121186a83f"),small);
  for(int i=0;i<children.Count;i++){var child=children[i];if(GUI.Button(new Rect(0,54+i*40,185,34),child.name,button))ActivateSceneNode(child.id);}
  GUI.EndScrollView();
 }
 bool DrawHierarchyOwnershipInspector(float x){
  if(string.IsNullOrEmpty(ownershipNodeId))return false;var node=GraphNode(ownershipNodeId);if(node==null){ownershipNodeId=null;return false;}
  var parent=GraphNode(node.parent);var candidates=sceneHierarchy.nodes.Where(n=>n.type!=SceneNodeKind.Item&&n.type!=SceneNodeKind.Primitive&&ValidGraphDestination(node,n)&&n.id!=node.parent).ToArray();
  float available=Mathf.Max(120,Screen.height/UIScale-380);
  ownershipScroll=GUI.BeginScrollView(new Rect(x,235,205,available),ownershipScroll,new Rect(0,0,185,Mathf.Max(available,154+candidates.Length*40)));
  GUI.Label(new Rect(0,0,185,30),global::Seaside.LocalizedText.Get("0d5d474e2460fc91"),small);
  GUI.Label(new Rect(0,34,185,48),global::Seaside.LocalizedText.Get("8c6a49c40c147830")+(parent?.name??global::Seaside.LocalizedText.Get("484d55613910eb8c")),small);
  if(GUI.Button(new Rect(0,88,185,32),global::Seaside.LocalizedText.Get("c0b3fbff51ccc40b"),button))ownershipNodeId=null;
  if(candidates.Length==0)GUI.Label(new Rect(0,138,185,55),global::Seaside.LocalizedText.Get("9342cee77b228737"),small);
  for(int i=0;i<candidates.Length;i++){var destination=candidates[i];if(GUI.Button(new Rect(0,138+i*40,185,34),global::Seaside.LocalizedText.Get("e62356033e5b7342")+destination.name,button)){Remember();ReparentGraphNode(node.id,destination.id);message=global::Seaside.LocalizedText.Get("a1664d88e7bc7382")+destination.name;}}
  GUI.EndScrollView();return true;
 }

}
}

