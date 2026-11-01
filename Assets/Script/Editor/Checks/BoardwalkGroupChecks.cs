using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class BoardwalkGroupChecks {
 public static object Run(){
  var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var t=e.GetType();var f=BindingFlags.Instance|BindingFlags.NonPublic;Func<string,object[],object> call=(n,a)=>t.GetMethod(n,f).Invoke(e,a);Func<IList> items=()=> (IList)t.GetField("objects",f).GetValue(e);Func<object,ResortEditor.Item> data=p=>(ResortEditor.Item)p.GetType().GetField("data").GetValue(p);Func<object,GameObject> go=p=>(GameObject)p.GetType().GetField("go").GetValue(p);string saved=(string)call("Snapshot",null);
  try{
   var layout=JsonUtility.FromJson<ResortEditor.Layout>(saved);var originals=new Dictionary<string,ResortEditor.Item>();foreach(var d in layout.items)if(d.kind==4){originals.Add(d.uid,JsonUtility.FromJson<ResortEditor.Item>(JsonUtility.ToJson(d)));d.owner="old-house";d.storey=9;}layout.items.RemoveAll(d=>d.kind==28);call("Restore",new object[]{JsonUtility.ToJson(layout)});
   object group=null;int groups=0,walkways=0;foreach(var p in items())if(data(p).kind==28){group=p;groups++;}if(groups!=1||group==null)throw new Exception("Expected one sea-boardwalk parent");var parent=data(group);var layers=(IList)t.GetMethod("Layers",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{parent});if(layers.Count!=1||parent.storeys[0].id!=1)throw new Exception("Boardwalk parent needs exactly first floor");
   foreach(var p in items())if(data(p).kind==4){var d=data(p);walkways++;if(d.owner!=parent.uid||d.storey!=1)throw new Exception("Walkway retained old house/floor");var old=originals[d.uid];if(d.position!=old.position||d.rotation!=old.rotation||d.scale!=old.scale)throw new Exception("Grouping moved a walkway");foreach(var tag in go(p).GetComponentsInChildren<FloorMembership>())if(tag.owner!=parent.uid||tag.storey!=1)throw new Exception("Walkway surface retained house membership");}
   call("SelectHouseNode",new[]{group});call("SelectStorey",new object[]{0});var children=(IList)call("FloorChildren",null);if(children.Count!=walkways)throw new Exception("First-floor child list does not contain every walkway");
   call("Add",new object[]{4,new Vector3(80,8,80),45f,.75f,null,null,null});var added=items()[items().Count-1];if(data(added).owner!=parent.uid||data(added).storey!=1)throw new Exception("New walkway did not join first floor");
   var roundtrip=(string)call("Snapshot",null);for(int i=0;i<3;i++)call("Restore",new object[]{roundtrip});groups=0;foreach(var p in items())if(data(p).kind==28)groups++;if(groups!=1)throw new Exception("Reload duplicated boardwalk parent");
   return new{walkwaysMigrated=walkways,singleParent=true,firstFloorOnly=true,transformsUnchanged=true,childrenListed=true,newWalkwaysGrouped=true,reloadStable=true};
  }finally{call("Restore",new object[]{saved});}
 }
}
}
