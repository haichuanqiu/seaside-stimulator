using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
namespace Seaside {
// Authored for the new house-wide exterior model; not executed in this change.
public static class HouseExteriorChecks {
 public static object Run(){
  var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=e.GetType();
  Func<string,object[],object> call=(name,args)=>type.GetMethods(flags).Single(m=>m.Name==name&&m.GetParameters().Length==(args?.Length??0)).Invoke(e,args);
  Func<string,object> get=name=>type.GetField(name,flags).GetValue(e);Func<SceneHierarchy> graph=()=> (SceneHierarchy)get("sceneHierarchy");
  Func<string,ResortEditor.Layout> parse=json=>JsonUtility.FromJson<ResortEditor.Layout>(json);Action<bool,string> require=(condition,message)=>{if(!condition)throw new Exception(message);};
  var saved=(string)call("Snapshot",null);var location=call("CurrentEditorLocation",null);var history=(System.Collections.Generic.Stack<string>)get("history");var oldHistory=history.ToArray();
  try{
   var previous=parse(saved).items.Select(i=>i.uid).ToHashSet();call("Add",new object[]{32,new Vector3(200,1,200),0f,1f,null,null,null});var initial=parse((string)call("Snapshot",null));var house=initial.items.First(i=>i.kind==0&&!previous.Contains(i.uid));var native=call("FindItem",new object[]{house.uid});var node=graph().nodes.Single(n=>n.placedUid==house.uid);
   var item=initial.items.First(i=>i.owner==house.uid&&i.kind==1);var itemNode=graph().nodes.Single(n=>n.placedUid==item.uid);var position=item.position;
   call("NavigateToSceneNode",new object[]{node.id});call("SelectStorey",new object[]{0});
   var children=(IList)call("AreaChildren",null);var labels=children.Cast<object>().Select(c=>(string)c.GetType().GetField("label").GetValue(c)).ToArray();require(!labels.Contains(global::Seaside.LocalizedText.Get("6f92b588b1a52ec5"))&&!labels.Contains(global::Seaside.LocalizedText.Get("f5d52875bd2ba7a7")),"Storey still contains indoor/outdoor branches");
   var parent=call("ParentSceneNodeLocation",new object[]{itemNode});require(parent.GetType().GetField("scope").GetValue(parent).ToString()=="Storey","Legacy outdoor item was not merged into its storey");
   var exterior=Activator.CreateInstance(parent.GetType(),true);parent.GetType().GetField("node").SetValue(exterior,node.id);var scopeField=parent.GetType().GetField("scope");scopeField.SetValue(exterior,Enum.Parse(scopeField.FieldType,"HouseExterior"));
   call("NavigateToEditorLocation",new[]{exterior});var exteriorParent=call("ParentEditorLocation",new[]{call("CurrentEditorLocation",null)});require((string)exteriorParent.GetType().GetField("node").GetValue(exteriorParent)==node.id&&exteriorParent.GetType().GetField("scope").GetValue(exteriorParent).ToString()=="Node","House-wide exterior is not a direct child of house");
   call("AssignHouseExterior",new[]{call("FindItem",new object[]{item.uid}),native});require(itemNode.houseExterior,"Exterior assignment not stored on canonical node");
   var state=parse((string)call("Snapshot",null));require(state.items.Single(i=>i.uid==item.uid).position==position,"Assignment moved object");
   call("SelectStorey",new object[]{0});call("MoveHierarchyGroup",new object[]{native,house.baseStorey,Vector3.right});state=parse((string)call("Snapshot",null));require(state.items.Single(i=>i.uid==item.uid).position==position,"Storey movement carried house-wide exterior");
   var round=(string)call("Snapshot",null);require(parse(round).version>=4,"New exterior membership requires layout version 4");call("Restore",new object[]{round});require(graph().Find(itemNode.id).houseExterior,"Exterior membership lost on reload");
   native=call("FindItem",new object[]{house.uid});call("AssignItemStorey",new[]{call("FindItem",new object[]{item.uid}),native,(object)house.baseStorey});require(!graph().Find(itemNode.id).houseExterior,"Assigning to floor retained exterior membership");
   return new{oneExteriorPerHouse=true,exteriorIsSiblingOfStoreys=true,legacyStoreyAreasMerged=true,explicitExteriorAssignment=true,worldPosePreserved=true,storeyMovementIndependent=true,saveLoad=true};
  }finally{call("Restore",new object[]{saved});call("NavigateToEditorLocation",new[]{location});history.Clear();foreach(var entry in oldHistory.Reverse())history.Push(entry);}
 }
}
}
