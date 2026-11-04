using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void SynchronizeHouseAssignment(SceneNode node,SceneNode parent){
  // The graph is authoritative. These fields support geometry and older layouts.
  node.houseExterior=parent?.houseScope=="exterior";
  var item=FindItem(node.placedUid);if(item==null)return;
  if(parent?.houseScope=="storey"){item.data.storey=parent.houseStorey;InitializeFloors(item);}
 }
 SceneNode HouseScopeNode(Placed house,bool exterior,int storey=0){
  string id="house-scope:"+house.data.uid+":"+(exterior?"exterior":storey.ToString());var node=GraphNode(id);
  if(node==null)node=NewNode(SceneNodeKind.Layer,PlacedNode(house.data.uid).id,exterior?"室外":storey==RoofStoreyId?"屋顶层":storey+" 层",id);
  node.houseOwner=house.data.uid;node.houseScope=exterior?"exterior":"storey";node.houseStorey=storey;return node;
 }
 void ReconcileHouseScopes(){
  foreach(var house in objects.Where(p=>p.data.kind==0).ToArray()){
   var root=PlacedNode(house.data.uid);if(root==null)continue;var exterior=HouseScopeNode(house,true);
   foreach(var layer in Layers(house.data))HouseScopeNode(house,false,layer.id);
   foreach(var item in objects.Where(value=>value.data.owner==house.data.uid&&value.data.seaPlatform)){
    var platform=PlacedNode(item.data.uid);if(platform==null)continue;platform.houseExterior=true;platform.name="海上平台";platform.parent=exterior.id;
   }
   foreach(var node in sceneHierarchy.Children(root.id).ToArray()){
    if(!string.IsNullOrEmpty(node.houseScope))continue;var item=FindItem(node.placedUid);if(item==null)continue;
    node.parent=(node.houseExterior?exterior:HouseScopeNode(house,false,item.data.storey==0?house.data.baseStorey:item.data.storey)).id;
   }
  }
 }
 EditorLocation HouseScopeLocation(SceneNode node){if(node==null||string.IsNullOrEmpty(node.houseScope))return null;return new EditorLocation{node=PlacedNode(node.houseOwner)?.id,scope=node.houseScope=="exterior"?EditorScope.HouseExterior:EditorScope.Storey,storey=node.houseStorey};}
}
}
