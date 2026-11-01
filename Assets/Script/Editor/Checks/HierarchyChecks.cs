using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class HierarchyChecks {
 public static object Run(){
  var type=typeof(ResortEditor);var flags=BindingFlags.NonPublic|BindingFlags.Instance;var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();Func<string,object[],object> call=(n,a)=>type.GetMethod(n,flags).Invoke(e,a);Func<IList> items=()=> (IList)type.GetField("objects",flags).GetValue(e);Func<object,ResortEditor.Item> data=p=>(ResortEditor.Item)p.GetType().GetField("data").GetValue(p);Func<object,GameObject> go=p=>(GameObject)p.GetType().GetField("go").GetValue(p);Func<string> depth=()=>type.GetField("selectionDepth",flags).GetValue(e).ToString();var snapshot=(string)call("Snapshot",null);
  try{
   call("Add",new object[]{0,new Vector3(100,2,100),0f,1f,null,null,null});var house=items()[items().Count-1];object bed=null;foreach(var p in items())if(data(p).owner==data(house).uid&&data(p).kind==5)bed=p;if(bed==null)throw new Exception("Embedded bed not registered under house");
   call("SelectHouseNode",new object[]{house});if(depth()!="House")throw new Exception("House editor missing");call("SelectStorey",new object[]{0});if(depth()!="Floor")throw new Exception("Storey editor missing");call("SelectItemNode",new object[]{bed});if(depth()!="Item"||type.GetField("selected",flags).GetValue(e)!=bed)throw new Exception("Whole item selection missing");
   call("RefreshSelectionVisual",null);var highlight=(GameObject)type.GetField("selectionFrame",flags).GetValue(e);if(!highlight||!highlight.activeSelf||highlight.GetComponentsInChildren<LineRenderer>().Length!=12)throw new Exception("Selection highlight missing");
   var original=JsonUtility.FromJson<ResortEditor.Item>(JsonUtility.ToJson(data(bed)));if(!(bool)call("ReplaceSelected",new object[]{6}))throw new Exception("Furniture replacement failed");var sofa=type.GetField("selected",flags).GetValue(e);var result=data(sofa);if(result.uid!=original.uid||result.owner!=original.owner||result.storey!=original.storey||result.position!=original.position||result.rotation!=original.rotation||result.scale!=original.scale||result.kind!=6)throw new Exception("Replacement changed identity/transform/membership");if((bool)call("ReplaceSelected",new object[]{18}))throw new Exception("Unrelated replacement allowed");
   call("UndoHierarchy",null);var undo=type.GetField("selected",flags).GetValue(e);if(undo==null||data(undo).kind!=5||data(undo).uid!=original.uid||depth()!="Item")throw new Exception("Replacement undo did not restore selected item");call("ReplaceSelected",new object[]{6});sofa=type.GetField("selected",flags).GetValue(e);result=data(sofa);house=null;foreach(var p in items())if(data(p).uid==original.owner)house=p;
   call("HierarchyBack",null);if(depth()!="Floor")throw new Exception("Item back did not return directly to storey");call("HierarchyBack",null);if(depth()!="House")throw new Exception("Floor back skipped house");var children=(IList)call("RawFloorChildren",null);
   var before=result.position;go(house).transform.position+=new Vector3(3,1,2);data(house).position=go(house).transform.position;call("SyncOwnedTransforms",null);if(Vector3.Distance(data(sofa).position,before+new Vector3(3,1,2))>.001f)throw new Exception("House movement detached child");
   string saved=(string)call("Snapshot",null);int count=items().Count;for(int i=0;i<3;i++)call("Restore",new object[]{saved});if(items().Count!=count)throw new Exception("House furniture duplicated on reload");object restored=null;foreach(var p in items())if(data(p).uid==original.uid)restored=p;if(restored==null||data(restored).kind!=6)throw new Exception("Replacement lost on reload");
   return new{houseFloorItem=true,embeddedFurnitureEditable=true,highlight=true,replacementPreservesIdentity=true,unrelatedReplacementRejected=true,backNavigation=true,parentMovement=true,noDuplicatesOnLoad=true,persistence=true};
  }finally{call("Restore",new object[]{snapshot});}
 }
}
}
