using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class BuiltInRoofChecks {
 public static object Run(){
  var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var t=e.GetType();var f=BindingFlags.NonPublic|BindingFlags.Instance;Func<string,object[],object> call=(n,a)=>t.GetMethod(n,f).Invoke(e,a);Func<IList> items=()=> (IList)t.GetField("objects",f).GetValue(e);Func<object,ResortEditor.Item> data=p=>(ResortEditor.Item)p.GetType().GetField("data").GetValue(p);Func<object,GameObject> go=p=>(GameObject)p.GetType().GetField("go").GetValue(p);var saved=(string)call("Snapshot",null);
  try{
   var legacy=new ResortEditor.Layout();legacy.items.Add(new ResortEditor.Item{uid="legacy-roof-check",kind=0,position=new Vector3(100,2,100),scale=1,contentsDetached=true});call("Restore",new object[]{JsonUtility.ToJson(legacy)});
   object house=null,roof=null;foreach(var p in items()){if(data(p).kind==0)house=p;if(data(p).kind==27)roof=p;}if(house==null||roof==null||data(roof).owner!=data(house).uid||data(roof).storey!=-1)throw new Exception("Legacy original roof not assigned to roof layer");int total=items().Count;
   call("SelectHouseNode",new[]{house});call("SelectStorey",new object[]{1});call("RefreshFloorVisuals",null);if(!go(roof).GetComponentInChildren<Renderer>().enabled)throw new Exception("Original roof hidden on roof layer");var children=(IList)call("FloorChildren",null);bool listed=false;foreach(var child in children)if(child.GetType().GetField("item").GetValue(child)==roof)listed=true;if(!listed)throw new Exception("Original roof absent from direct children");
   call("SelectStorey",new object[]{0});call("RefreshFloorVisuals",null);if(go(roof).GetComponentInChildren<Renderer>().enabled)throw new Exception("Original roof blocks interior");call("SelectStorey",new object[]{1});call("SelectItemNode",new[]{roof});var id=data(roof).uid;var position=data(roof).position;call("ReplaceSelected",new object[]{18});var replacement=t.GetField("selected",f).GetValue(e);if(data(replacement).uid!=id||data(replacement).position!=position||data(replacement).storey!=-1)throw new Exception("Roof replacement changed anchor or owner");call("UndoHierarchy",null);if(data(t.GetField("selected",f).GetValue(e)).kind!=27)throw new Exception("Original roof not restored by undo");
   string migrated=(string)call("Snapshot",null);for(int i=0;i<3;i++)call("Restore",new object[]{migrated});if(items().Count!=total)throw new Exception("Reload duplicated original roof");
   call("Add",new object[]{17,new Vector3(200,2,200),0f,1f,null,null,null});var palace=items()[items().Count-1];var dimensions=new Dictionary<string,Vector3>();foreach(var p in items())if(data(p).owner==data(palace).uid&&data(p).kind==18){if(data(p).roofShape==Vector3.zero||data(p).storey!=-1)throw new Exception("Preset roof lost its shape or roof layer");dimensions.Add(data(p).uid,go(p).GetComponentInChildren<Renderer>().bounds.size);}if(dimensions.Count!=6)throw new Exception("Not all preset roofs were registered");
   var palaceSaved=(string)call("Snapshot",null);call("Restore",new object[]{palaceSaved});foreach(var p in items())if(dimensions.TryGetValue(data(p).uid,out var size)&&Vector3.Distance(size,go(p).GetComponentInChildren<Renderer>().bounds.size)>.002f)throw new Exception("Preset roof shape changed on reload");
   return new{legacyMigration=true,roofLayerVisible=true,listedAsChild=true,interiorHidden=true,replaceAndUndo=true,noDuplicates=true,presetRoofs=6,presetShapesPreserved=true};
  }finally{call("Restore",new object[]{saved});}
 }
}
}
