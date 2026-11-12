using System;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 readonly System.Collections.Generic.HashSet<string> treeExpanded=new System.Collections.Generic.HashSet<string>{"island","region:default"};
 string treeLastSelection;
 string TreeSelectedNode(){var location=CurrentEditorLocation();var owner=FindItem(GraphNode(location?.node)?.placedUid);if(owner!=null&&IsBuilding(owner.data)){if(location.scope==EditorScope.HouseExterior)return HouseScopeNode(owner,true).id;if(location.scope==EditorScope.Storey||location.scope==EditorScope.Structure||location.scope==EditorScope.Block||location.scope==EditorScope.Surface||location.scope==EditorScope.Window)return HouseScopeNode(owner,false,location.storey).id;}return location?.node??hierarchySelection;}
 Vector2 treeScroll,treePress;string treePressed,treeDragging;bool treeDragStarted;
 readonly System.Collections.Generic.List<SceneNode> treeRows=new System.Collections.Generic.List<SceneNode>();
 readonly System.Collections.Generic.List<int> treeDepths=new System.Collections.Generic.List<int>();
 bool TreeCanDrag(SceneNode node)=>node!=null&&(node.type==SceneNodeKind.Item||node.type==SceneNodeKind.Layer&&string.IsNullOrEmpty(node.houseScope));
 bool TreeCanDrop(SceneNode node,SceneNode destination)=>TreeCanDrag(node)&&destination!=null&&destination.type!=SceneNodeKind.Item&&destination.type!=SceneNodeKind.Primitive&&ValidGraphDestination(node,destination);
 void CollectTreeRows(SceneNode node,int depth){if(node==null||depth>sceneHierarchy.nodes.Count)return;treeRows.Add(node);treeDepths.Add(depth);if(node.type==SceneNodeKind.Item||!treeExpanded.Contains(node.id))return;foreach(var child in SceneEditorChildren(node.id))CollectTreeRows(child,depth+1);}
 void DrawHierarchyTree(){
  ReconcileSceneHierarchy();string selectedTreeNode=TreeSelectedNode();bool reveal=treeLastSelection!=selectedTreeNode;if(reveal){treeLastSelection=selectedTreeNode;for(var ancestor=GraphNode(GraphNode(selectedTreeNode)?.parent);ancestor!=null;ancestor=GraphNode(ancestor.parent))treeExpanded.Add(ancestor.id);}
  treeRows.Clear();treeDepths.Clear();CollectTreeRows(GraphNode("island"),0);
  GUI.Label(new Rect(26,159,220,43),global::Seaside.LocalizedText.Get("b5a6081f71431772"),small);
  float h=Mathf.Max(100,Screen.height/UIScale-285);var ev=Event.current;
  if(reveal){int selectedRow=treeRows.FindIndex(n=>n.id==selectedTreeNode);float top=selectedRow*30;if(selectedRow>=0&&(top<treeScroll.y||top+30>treeScroll.y+h))treeScroll.y=Mathf.Max(0,top-h/2); }
  treeScroll=GUI.BeginScrollView(new Rect(24,207,230,h),treeScroll,new Rect(0,0,208,Mathf.Max(h,treeRows.Count*30)));
  for(int i=0;i<treeRows.Count;i++){
   var node=treeRows[i];float y=i*30;int indent=Mathf.Min(treeDepths[i]*13,100);var row=new Rect(0,y,208,28);bool hover=row.Contains(ev.mousePosition);bool canDrop=TreeCanDrop(GraphNode(treeDragging),node);
   if(selectedTreeNode==node.id||hover&&treeDragStarted){var color=GUI.color;GUI.color=treeDragStarted?(canDrop?new Color(.3f,.7f,.5f):new Color(.7f,.35f,.3f)):new Color(.3f,.6f,.55f);GUI.DrawTexture(row,Texture2D.whiteTexture);GUI.color=color;}
   bool expandable=node.type!=SceneNodeKind.Item&&SceneEditorChildren(node.id).Any();
   if(expandable&&GUI.Button(new Rect(indent,y,20,27),treeExpanded.Contains(node.id)?"▼":"▶",GUI.skin.label)){if(!treeExpanded.Add(node.id))treeExpanded.Remove(node.id);}
   GUI.Label(new Rect(indent+21,y+3,185-indent,25),node.name,small);
   if(hover&&ev.type==EventType.MouseDown&&ev.button==0&&ev.mousePosition.x>indent+20){treePressed=node.id;treePress=ev.mousePosition;treeDragStarted=false;ev.Use();}
   if(hover&&ev.type==EventType.MouseUp&&ev.button==0){
    string selectedId=treePressed;bool dragging=treeDragStarted;string moved=treeDragging;treePressed=null;treeDragging=null;treeDragStarted=false;
    if(dragging&&canDrop){Remember();ReparentGraphNode(moved,node.id);treeExpanded.Add(node.id);RecordGraphTransforms();message=global::Seaside.LocalizedText.Get("1b80df721a9a2357")+node.name+global::Seaside.LocalizedText.Get("821541103faabb93");}
    else if(!dragging&&selectedId==node.id){NavigateToSceneNode(node.id);sidebarTab=3;}
    ev.Use();break;
   }
  }
  if(ev.type==EventType.MouseDrag&&treePressed!=null&&(ev.mousePosition-treePress).sqrMagnitude>25&&TreeCanDrag(GraphNode(treePressed))){treeDragging=treePressed;treeDragStarted=true;ev.Use();}
  GUI.EndScrollView();
  if(ev.type==EventType.MouseUp){treePressed=null;treeDragging=null;treeDragStarted=false;}
  if(treeDragStarted){GUI.Label(new Rect(28,Screen.height/UIScale-72,224,28),global::Seaside.LocalizedText.Get("eac8b7f1286b9d93")+GraphNode(treeDragging)?.name,small);}
 }

}
}


