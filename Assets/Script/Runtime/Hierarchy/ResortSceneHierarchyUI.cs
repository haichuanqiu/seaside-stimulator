using System;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector2 graphInspectorScroll;bool graphMoveMenu;string ownershipNodeId;Vector2 ownershipScroll;
 string NodeTypeName(SceneNode n)=>n.type==SceneNodeKind.Island?"岛":n.type==SceneNodeKind.Region?"区":n.type==SceneNodeKind.Layer?(string.IsNullOrEmpty(n.interaction)?"层级":"特殊层级"):n.type==SceneNodeKind.Item?"物品":"素体";
 void DrawSceneGraphSidebar(){
  ReconcileSceneHierarchy();var focus=SceneEditorScope(GraphNode(hierarchyFocus))??GraphNode("island");hierarchyFocus=focus.id;if(IsBuildingLayer(focus)){OpenBuildingHierarchy(focus.placedUid);DrawSceneSidebar();return;}float h=Screen.height/UIScale;
  GUI.Label(new Rect(27,164,220,43),NodeTypeName(focus)+" / "+focus.name,small);
  if(GUI.Button(new Rect(26,211,106,33),string.IsNullOrEmpty(focus.parent)?"岛":"返回上一级",button))NavigateEditorParent();
  if(GUI.Button(new Rect(139,211,106,33),"查看岛",button)){NavigateToSceneNode("island");}
  var children=SceneEditorChildren(focus.id).ToArray();float listHeight=Mathf.Max(100,h-550);
  sceneSidebarScroll=GUI.BeginScrollView(new Rect(26,257,225,listHeight),sceneSidebarScroll,new Rect(0,0,204,Mathf.Max(listHeight,children.Length*42)));
  for(int i=0;i<children.Length;i++){var n=children[i];var old=GUI.backgroundColor;GUI.backgroundColor=hierarchySelection==n.id?new Color(.25f,.65f,.58f):old;if(GUI.Button(new Rect(0,i*42,201,36),"["+NodeTypeName(n)+"] "+n.name,button))ActivateSceneNode(n.id);GUI.backgroundColor=old;}GUI.EndScrollView();
  if(children.Length==0)GUI.Label(new Rect(30,275,204,60),"这里还没有下级节点",small);
  float y=h-280;
  if(focus.type==SceneNodeKind.Island){if(GUI.Button(new Rect(26,y,219,32),"新增区",button))CreateGraphNode(SceneNodeKind.Region,"新区");}
  else {if(GUI.Button(new Rect(26,y,219,32),"新增层级",button))CreateGraphNode(SceneNodeKind.Layer,"新层级");}
  if(focus.type!=SceneNodeKind.Island&&GUI.Button(new Rect(26,y+39,219,32),"新增物品",button)){sidebarTab=1;hierarchyPlacementParent=focus.id;}
  GUI.Label(new Rect(28,y+80,215,68),"选择物品可调整整体参数\n房屋、滑梯等可进入专属编辑",small);
 }
 bool DrawSceneGraphInspector(float x){
  if(DrawHierarchyOwnershipInspector(x)||DrawHouseExteriorInspector(x))return true;
  if(room&&!InspectingUnbackedItem||hierarchyLegacy||preview)return false;var n=SceneEditorSelection(GraphNode(hierarchySelection));if(n==null)return false;
  if(n.type==SceneNodeKind.Region){DrawRegionContentsInspector(x,n);return true;}
  if(IsBuildingLayer(n)){OpenBuildingHierarchy(n.placedUid);return true;}
  float available=Mathf.Max(120,Screen.height/UIScale-380);graphInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,available),graphInspectorScroll,new Rect(0,0,185,graphMoveMenu?950+sceneHierarchy.nodes.Count*36:950));float y=0;
  GUI.Label(new Rect(0,y,185,24),NodeTypeName(n)+(string.IsNullOrEmpty(n.interaction)?"":" / "+n.interaction),small);y+=30;
  var name=GUI.TextField(new Rect(0,y,185,28),n.name??"");if(name!=n.name){BeginParameterChange();n.name=name;}y+=42;
  if(!string.IsNullOrEmpty(n.interaction)&&GUI.Button(new Rect(0,y,185,34),"进入专属编辑",button)){var id=n.placedUid;if(!SceneInteractionRegistry.Open(n.interaction,this,id))message="此特殊层级尚未注册交互："+n.interaction;}if(!string.IsNullOrEmpty(n.interaction))y+=46;
  else if(!string.IsNullOrEmpty(n.placedUid)&&GUI.Button(new Rect(0,y,185,34),"打开物品参数",button)){NavigateToSceneNode(n.id);}if(string.IsNullOrEmpty(n.interaction)&&!string.IsNullOrEmpty(n.placedUid))y+=46;
  if(n.type!=SceneNodeKind.Island){var p=FindItem(!string.IsNullOrEmpty(n.placedUid)?n.placedUid:n.sourceUid);var pos=GraphPosition(n);float angle=p!=null?p.data.rotation:n.angles.y,size=p!=null?p.data.scale:n.localScale.x;var next=pos;
   GUI.Label(new Rect(0,y,185,25),n.type==SceneNodeKind.Item?"物品整体位置与尺寸":"整体变换（带动所有下级）",small);y+=30;
   for(int a=0;a<3;a++){GUI.Label(new Rect(0,y,185,22),"XYZ"[a]+"  "+pos[a].ToString("F2"),small);next[a]=FineSlider(new Rect(0,y+26,185,20),pos[a],-1000,1000);y+=58;}
   GUI.Label(new Rect(0,y,185,22),"旋转  "+angle.ToString("F1"),small);float nextAngle=FineSlider(new Rect(0,y+26,185,20),Mathf.Repeat(angle,360),0,360);y+=58;
   GUI.Label(new Rect(0,y,185,22),"缩放  "+size.ToString("F2"),small);float nextSize=FineSlider(new Rect(0,y+26,185,20),size,.05f,20);y+=62;
   if(next!=pos||Mathf.Abs(Mathf.DeltaAngle(angle,nextAngle))>.00001f||Mathf.Abs(nextSize-size)>.00001f){BeginParameterChange();TransformGraphNode(n,next,nextAngle,nextSize);}
  }

  if(n.type!=SceneNodeKind.Island){if(GUI.Button(new Rect(0,y,185,32),"移到其他节点…",button)){graphMoveMenu=!graphMoveMenu;}y+=42;}
  if(graphMoveMenu){foreach(var candidate in sceneHierarchy.nodes.ToArray()){if(candidate.type==SceneNodeKind.Item||candidate.type==SceneNodeKind.Primitive||!ValidGraphDestination(n,candidate))continue;if(GUI.Button(new Rect(0,y,185,30),"移入 "+candidate.name,button)){Remember();ReparentGraphNode(n.id,candidate.id);graphMoveMenu=false;NavigateToSceneNode(n.id);break;}y+=36;}}
  bool body=string.IsNullOrEmpty(n.placedUid)&&!string.IsNullOrEmpty(n.sourceUid)&&n.type==SceneNodeKind.Item;
  if(n.type!=SceneNodeKind.Island&&!body&&GUI.Button(new Rect(0,y,185,32),n.type==SceneNodeKind.Item?"删除物品":"删除节点及其下级",button))DeleteGraphNode(n);
  GUI.EndScrollView();return true;
 }
 void DrawRegionContentsInspector(float x,SceneNode region){
  var children=SceneEditorChildren(region.id);float available=Mathf.Max(120,Screen.height/UIScale-380);
  graphInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,available),graphInspectorScroll,new Rect(0,0,185,Mathf.Max(available,58+children.Count*40)));
  GUI.Label(new Rect(0,0,185,42),children.Count==0?"这个区还没有内容":"包含 "+children.Count+" 个直接下级",small);
  for(int i=0;i<children.Count;i++){var child=children[i];if(GUI.Button(new Rect(0,54+i*40,185,34),child.name,button))ActivateSceneNode(child.id);}
  GUI.EndScrollView();
 }
 bool DrawHierarchyOwnershipInspector(float x){
  if(string.IsNullOrEmpty(ownershipNodeId))return false;var node=GraphNode(ownershipNodeId);if(node==null){ownershipNodeId=null;return false;}
  var parent=GraphNode(node.parent);var candidates=sceneHierarchy.nodes.Where(n=>n.type!=SceneNodeKind.Item&&n.type!=SceneNodeKind.Primitive&&ValidGraphDestination(node,n)&&n.id!=node.parent).ToArray();
  float available=Mathf.Max(120,Screen.height/UIScale-380);
  ownershipScroll=GUI.BeginScrollView(new Rect(x,235,205,available),ownershipScroll,new Rect(0,0,185,Mathf.Max(available,154+candidates.Length*40)));
  GUI.Label(new Rect(0,0,185,30),"调整所属",small);
  GUI.Label(new Rect(0,34,185,48),"当前所属："+(parent?.name??"无"),small);
  if(GUI.Button(new Rect(0,88,185,32),"完成",button))ownershipNodeId=null;
  if(candidates.Length==0)GUI.Label(new Rect(0,138,185,55),"没有其他可归入的层级",small);
  for(int i=0;i<candidates.Length;i++){var destination=candidates[i];if(GUI.Button(new Rect(0,138+i*40,185,34),"归入 "+destination.name,button)){Remember();ReparentGraphNode(node.id,destination.id);message="已调整所属为 "+destination.name;}}
  GUI.EndScrollView();return true;
 }

}
}

