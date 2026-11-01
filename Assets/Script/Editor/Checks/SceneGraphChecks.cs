using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class SceneGraphChecks {
 public static object Run(){
  var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=e.GetType();Func<string,object[],object> call=(n,a)=>type.GetMethod(n,flags).Invoke(e,a);Func<string,object> get=n=>type.GetField(n,flags).GetValue(e);Action<string,object> set=(n,v)=>type.GetField(n,flags).SetValue(e,v);var saved=(string)call("Snapshot",null);var history=(System.Collections.Generic.Stack<string>)get("history");var oldHistory=history.ToArray();
  Func<SceneHierarchy> graph=()=> (SceneHierarchy)get("sceneHierarchy");Func<string,ResortEditor.Layout> parse=json=>JsonUtility.FromJson<ResortEditor.Layout>(json);
  Action<bool,string> require=(condition,message)=>{if(!condition)throw new Exception(message);};
  try {
   var initial=parse(saved);var originalParents=initial.hierarchy.nodes.ToDictionary(n=>n.id,n=>n.parent);require(initial.version>=3&&initial.items.Count>0,"Initial layout missing");graph().Validate();
   require(!SceneHierarchy.Accepts(SceneNodeKind.Layer,SceneNodeKind.Primitive)&&!SceneHierarchy.Accepts(SceneNodeKind.Item,SceneNodeKind.Layer),"Invalid parent accepts child");
   var plain=graph().nodes.Single(n=>n.placedUid==initial.items.First(i=>i.kind==5).uid);int leafCount=graph().Children(plain.id).Count;call("SelectGraphNode",new object[]{plain.id});require((string)get("hierarchyFocus")==plain.parent&&(string)get("hierarchySelection")==plain.id&&graph().Children(plain.id).Count==leafCount,"Scene editor expanded a plain item");
   call("SelectGraphNode",new object[]{"island"});var region=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Region,"测试区"});
   require(call("PlacedNode",new object[]{null})==null&&call("PlacedNode",new object[]{""})==null,"Empty placement ID matched an unbound node");
   for(int pass=0;pass<3;pass++)call("ReconcileSceneHierarchy",null);require(graph().Children(region.id).Count==0,"New region inherited existing content");foreach(var entry in originalParents)require(graph().Find(entry.Key).parent==entry.Value,"Creating region changed existing ownership");
   var layer=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Layer,"测试层级"});var nested=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Layer,"嵌套层级"});
   var item=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Item,"组合物品"});set("hierarchyFocus",item.id);var child=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Item,"子物品"});set("hierarchyFocus",child.id);
   call("AddGraphPrimitive",new object[]{PrimitiveType.Cube});var primitive=graph().Children(child.id).Single();require(primitive.type==SceneNodeKind.Primitive,"Primitive not inside item");
   call("EditPrimitivePose",new object[]{primitive,new Vector3(123,4,156),new Vector3(0,30,0),new Vector3(2,3,4)});
   call("TransformGraphNode",new object[]{layer,layer.position+new Vector3(10,2,-3),0f,1f});require(Vector3.Distance(primitive.position,new Vector3(133,6,153))<.001f,"Group did not carry primitive exactly once");
   require(!graph().CanMove(region.id,nested.id)&&!graph().CanMove(primitive.id,layer.id),"Cycle / direct primitive move allowed");
   call("ReparentGraphNode",new object[]{child.id,item.id});graph().Validate();
   // A real preset participates in the same composition, retaining its UID and world pose.
   var native=initial.items.First(i=>i.kind==5);var nativeNode=graph().nodes.Single(n=>n.placedUid==native.uid);call("ReparentGraphNode",new object[]{nativeNode.id,child.id});
   call("SelectGraphNode",new object[]{nativeNode.id});require((string)get("hierarchySelection")==item.id&&(string)get("hierarchyFocus")==nested.id,"Scene editor entered a composed item");call("ExpandItemPrimitives",new object[]{nativeNode});require(graph().Children(nativeNode.id).Any(n=>n.type==SceneNodeKind.Primitive),"Prefab geometry not exposed as primitives");
   var leaf=graph().Children(nativeNode.id).First(n=>n.type==SceneNodeKind.Primitive);call("SelectGraphNode",new object[]{leaf.id});require((string)get("hierarchySelection")==item.id&&(string)get("hierarchyFocus")==nested.id&&((System.Collections.Generic.List<SceneNode>)call("SceneEditorChildren",new object[]{item.id})).Count==0,"Editor exposed internal items or primitives");var leafPosition=leaf.position+Vector3.right*.12f;call("EditPrimitivePose",new object[]{leaf,leafPosition,leaf.angles,leaf.localScale});
   var nativeBefore=parse((string)call("Snapshot",null)).items.Single(i=>i.uid==native.uid).position;call("TransformGraphNode",new object[]{layer,layer.position+Vector3.right*2,0f,1f});require(Vector3.Distance(parse((string)call("Snapshot",null)).items.Single(i=>i.uid==native.uid).position,nativeBefore+Vector3.right*2)<.001f,"Native item moved more than once");
   var childNative=initial.items.First(i=>i.kind==8);var childNativeNode=graph().nodes.Single(n=>n.placedUid==childNative.uid);call("ReparentGraphNode",new object[]{childNativeNode.id,nativeNode.id});set("hierarchyFocus",nativeNode.id);call("AddGraphPrimitive",new object[]{PrimitiveType.Sphere});var attached=graph().Children(nativeNode.id).Single(n=>n.primitive==(int)PrimitiveType.Sphere);var attachedPosition=attached.position;
   call("RecordGraphTransforms",null);var placed=(System.Collections.IList)get("objects");object nativePlaced=null;foreach(var entry in placed)if(((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).uid==native.uid)nativePlaced=entry;var nativeGo=(GameObject)nativePlaced.GetType().GetField("go").GetValue(nativePlaced);var beforeChild=parse((string)call("Snapshot",null)).items.Single(i=>i.uid==childNative.uid).position;nativeGo.transform.position+=Vector3.right*3;((ResortEditor.Item)nativePlaced.GetType().GetField("data").GetValue(nativePlaced)).position=nativeGo.transform.position;call("SyncGraphTransforms",null);require(Vector3.Distance(parse((string)call("Snapshot",null)).items.Single(i=>i.uid==childNative.uid).position,beforeChild+Vector3.right*3)<.001f&&Vector3.Distance(attached.position,attachedPosition+Vector3.right*3)<.001f,"Legacy editing did not carry composed children");
   call("SelectGraphNode",new object[]{"island"});var emptyRegion=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Region,"空区检查"});require(graph().Children(emptyRegion.id).Count==0,"Second empty region inherited existing content");
   var round=(string)call("Snapshot",null);var expected=parse(round);call("Restore",new object[]{round});var actual=parse((string)call("Snapshot",null));require(actual.hierarchy.Children(emptyRegion.id).Count==0,"Empty region gained content on reload");
   require(actual.hierarchy.Find(primitive.id).position==expected.hierarchy.Find(primitive.id).position&&actual.hierarchy.Find(nativeNode.id).parent==child.id,"Graph or primitive pose lost on reload");
   var restoredLeaf=(Transform)call("ResolvePart",new object[]{actual.hierarchy.Find(leaf.id)});require(restoredLeaf&&Vector3.Distance(restoredLeaf.localPosition,leafPosition)<.001f,"Authored primitive override lost");
   var invalid=parse(round);invalid.hierarchy.Find(primitive.id).parent=layer.id;bool rejected=false;try{call("Restore",new object[]{JsonUtility.ToJson(invalid)});}catch(TargetInvocationException){rejected=true;}require(rejected&&parse((string)call("Snapshot",null)).items.Count==expected.items.Count,"Invalid file damaged live scene");
   require(actual.items.Count==expected.items.Count&&string.IsNullOrEmpty(actual.items.Single(i=>i.uid==native.uid).owner),"Composition duplicated item or retained old building owner");
   var visual=(System.Collections.IDictionary)get("primitiveObjects");var go=(GameObject)visual[primitive.id];require(go&&go.transform.position==new Vector3(135,6,153)&&go.transform.localScale==new Vector3(2,3,4),"Custom primitive visual not restored");
   set("selected",nativePlaced);call("Delete",null);require(graph().Find(childNativeNode.id)==null,"Legacy deletion left child items behind");call("UndoHierarchy",null);require(graph().Find(childNativeNode.id)!=null,"Legacy deletion undo lost child");
   call("SelectGraphNode",new object[]{layer.id});call("DeleteGraphNode",new object[]{graph().Find(layer.id)});var deleted=(string)call("Snapshot",null);call("Restore",new object[]{deleted});require(graph().Find(primitive.id)==null,"Deleted descendants reappeared");call("UndoHierarchy",null);require(graph().Find(primitive.id)!=null,"Undo failed to restore graph descendants");
   bool invoked=false;SceneInteractionRegistry.Register("test-extension",(editor,id)=>invoked=editor==e&&id=="custom");require(SceneInteractionRegistry.Open("test-extension",e,"custom")&&invoked,"Extensible special interaction failed");
   var legacy=parse(saved);legacy.version=2;legacy.hierarchy=null;call("Restore",new object[]{JsonUtility.ToJson(legacy)});require(graph().nodes.Count(n=>n.type==SceneNodeKind.Island)==1&&graph().nodes.Any(n=>n.type==SceneNodeKind.Region),"Legacy layout did not migrate");
   return new{islandRegionDefault=true,sceneItemsAreOpaque=true,newRegionsRemainEmpty=true,existingParentsPreserved=true,arbitraryLayers=true,nestedItemsAndPrimitives=true,invalidParentsAndCyclesRejected=true,groupMovement=true,legacyEditingCarriesCompositions=true,physicalPrimitiveRestored=true,nativeItemReparented=true,roundTrip=true,recursiveDeleteAndUndo=true,extensibleInteractions=true,legacyMigration=true};
  }finally{call("Restore",new object[]{saved});history.Clear();foreach(var entry in oldHistory.Reverse())history.Push(entry);}
 }
}
}


