using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class CatalogChecks {
 public static object Run(){
  var type=typeof(ResortEditor);var flags=BindingFlags.NonPublic|BindingFlags.Instance;var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();
  var catalog=(int[][])type.GetProperty("catalog",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);var accessible=new HashSet<int>();foreach(var group in catalog)foreach(int id in group)accessible.Add(id);
  var snapshot=(string)type.GetMethod("Snapshot",flags).Invoke(e,null);int models=0,existingParts=0;foreach(var entry in (IList)type.GetField("objects",flags).GetValue(e))if(((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).kind>=18&&((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).kind!=28)existingParts++;
  try{
   foreach(int id in new[]{18,19,21,22,23,24,25,26}){if(!accessible.Contains(id))throw new Exception("Part missing from catalog "+id);type.GetMethod("Add",flags).Invoke(e,new object[]{id,new Vector3(100+id*12,12,100),37f,1f,null,null,null});models++;}
   var list=(IList)type.GetField("objects",flags).GetValue(e);foreach(var entry in list){var data=(ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry);if(data.kind<18||data.kind==28||data.kind==34||data.kind==35)continue;var go=(GameObject)entry.GetType().GetField("go").GetValue(entry);if(go.GetComponentsInChildren<Renderer>().Length==0||!go.GetComponent<FloorMembership>())throw new Exception("New part geometry/membership missing");}
   object house=null;foreach(var entry in list)if(((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).kind==0){house=entry;break;}var houseGo=(GameObject)house.GetType().GetField("go").GetValue(house);type.GetMethod("EnterRoom",flags).Invoke(e,new object[]{houseGo});type.GetMethod("Choose",flags).Invoke(e,new object[]{20});
   if((int)type.GetField("tool",flags).GetValue(e)!=12||!(bool)type.GetField("panoramicWindow",flags).GetValue(e))throw new Exception("Panoramic window not routed to actual wall cutting");
   var preview=(GameObject)type.GetField("preview",flags).GetValue(e);bool mullion=false;foreach(Transform c in preview.transform)if(c.name=="Window mullion")mullion=true;if(!mullion)throw new Exception("Panoramic window has no mullions");
   var opening=new WindowOpening{panoramic=true,width=3.4f,height=2.7f};var json=JsonUtility.ToJson(opening);if(!JsonUtility.FromJson<WindowOpening>(json).panoramic)throw new Exception("Panoramic style not saved");
   var saved=(string)type.GetMethod("Snapshot",flags).Invoke(e,null);type.GetMethod("Restore",flags).Invoke(e,new object[]{saved});list=(IList)type.GetField("objects",flags).GetValue(e);int restored=0;foreach(var entry in list)if(((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).kind>=18&&((ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry)).kind!=28)restored++;if(restored!=models+existingParts)throw new Exception("Catalog parts failed to restore");
   return new{separateParts=models,allInCatalog=true,storeyMembership=true,panoramicWallCutTool=true,mullions=true,persistence=true};
  }finally{type.GetMethod("Restore",flags).Invoke(e,new object[]{snapshot});}
 }
}
}
