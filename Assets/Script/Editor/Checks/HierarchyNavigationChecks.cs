using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
namespace Seaside {
// Authored regression coverage; intentionally not executed during the navigation rewrite.
public static class HierarchyNavigationChecks {
 public static object Run(){
  var editor=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();if(!editor)throw new Exception("Open a running scene first");
  var type=editor.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  Func<string,object[],object> call=(name,args)=>type.GetMethod(name,flags).Invoke(editor,args);
  Func<string,object> get=name=>type.GetField(name,flags).GetValue(editor);
  Func<object,string,object> field=(obj,name)=>obj.GetType().GetField(name).GetValue(obj);
  Func<object,string> key=location=>field(location,"node")+"/"+field(location,"scope")+"/"+field(location,"storey")+"/"+field(location,"outside")+"/"+field(location,"block");
  Action<bool,string> require=(condition,message)=>{if(!condition)throw new Exception(message);};
  Func<string[]> path=()=>((IEnumerable)call("EditorLocationPath",new[]{call("CurrentEditorLocation",null)})).Cast<object>().Select(key).ToArray();
  Func<SceneHierarchy> graph=()=> (SceneHierarchy)get("sceneHierarchy");
  var saved=(string)call("Snapshot",null);var before=call("CurrentEditorLocation",null);var history=(System.Collections.Generic.Stack<string>)get("history");var oldHistory=history.ToArray();
  try{
   var nodes=graph().nodes.Where(n=>!string.IsNullOrEmpty(n.placedUid)).ToArray();int entries=0;
   foreach(var node in nodes.Where(n=>new[]{"building","curve","boardwalkGroup","marina","vessel"}.Contains(n.interaction))){
    call("ActivateSceneNode",new object[]{node.id});var fromList=path();var placed=call("FindItem",new object[]{node.placedUid});
    call("NavigateToPlacedItem",new[]{placed});require(fromList.SequenceEqual(path()),"List and world selection disagree: "+node.name);
    call("SelectGraphNode",new object[]{node.id});require(fromList.SequenceEqual(path()),"Direct navigation disagrees: "+node.name);
    var region=node;while(region!=null&&region.type!=SceneNodeKind.Region)region=graph().Find(region.parent);
    if(region!=null)require(fromList.Any(p=>p.StartsWith(region.id+"/")),"Region missing from breadcrumbs: "+node.name);
    var parent=call("ParentEditorLocation",new[]{call("CurrentEditorLocation",null)});
    if(parent!=null){call("HierarchyBack",null);require(key(call("CurrentEditorLocation",null))==key(parent),"Back did not follow breadcrumb parent: "+node.name);}
    entries++;
   }
   call("NavigateToSceneNode",new object[]{"island"});var regionNode=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Region,global::Seaside.LocalizedText.Get("10ab1d3bc744777f")});var folder=(SceneNode)call("CreateGraphNode",new object[]{SceneNodeKind.Layer,global::Seaside.LocalizedText.Get("08915200f1ec9cd1")});
   var subject=nodes.First(n=>n.interaction=="boardwalkGroup");call("NavigateToSceneNode",new object[]{subject.id});
   call("ReparentGraphNode",new object[]{subject.id,folder.id});var updated=path();require(updated.Any(p=>p.StartsWith(regionNode.id+"/"))&&updated.Any(p=>p.StartsWith(folder.id+"/")),"Live reparent did not update navigation ancestry");
   call("HierarchyBack",null);require((string)field(call("CurrentEditorLocation",null),"node")==folder.id,"Reparented object returned to old entry context");
   call("NavigateToSceneNode",new object[]{subject.id});var round=(string)call("Snapshot",null);var location=call("CurrentEditorLocation",null);call("Restore",new object[]{round});call("NavigateToEditorLocation",new[]{location});require(updated.SequenceEqual(path()),"Reload changed canonical navigation");
   require(!graph().CanMove(regionNode.id,"island"),"Region allowed reassignment");
   var position=regionNode.position;call("TransformGraphNode",new object[]{graph().Find(regionNode.id),position+Vector3.right,90f,2f});require(graph().Find(regionNode.id).position==position,"Region accepted a transform");
   return new{entryPoints=entries,canonicalBreadcrumbs=true,regionAncestry=true,parentParity=true,liveReparenting=true,saveLoadNavigation=true,readOnlyRegions=true};
  }finally{call("Restore",new object[]{saved});call("NavigateToEditorLocation",new[]{before});history.Clear();foreach(var entry in oldHistory.Reverse())history.Push(entry);}
 }
}
}
