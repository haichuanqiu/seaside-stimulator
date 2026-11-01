using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class RoofLayerChecks {
 public static object Run(){
  var type=typeof(ResortEditor);var flags=BindingFlags.NonPublic|BindingFlags.Instance;var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();Func<string,object[],object> call=(name,args)=>type.GetMethod(name,flags).Invoke(e,args);Func<IList> items=()=> (IList)type.GetField("objects",flags).GetValue(e);Func<object,ResortEditor.Item> data=p=>(ResortEditor.Item)p.GetType().GetField("data").GetValue(p);Func<object,GameObject> go=p=>(GameObject)p.GetType().GetField("go").GetValue(p);Func<ResortEditor.Item,List<Storey>> layers=d=>(List<Storey>)type.GetMethod("Layers",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{d});
  var snapshot=(string)call("Snapshot",null);
  try{
   foreach(var p in items())if(data(p).kind==0){var l=layers(data(p));if(l.Count!=data(p).storeys.Count+1||l[l.Count-1].id!=-1)throw new Exception("Existing house missing roof layer");}
   call("Add",new object[]{0,new Vector3(100,2,100),0f,2f,null,null,null});var house=items()[items().Count-1];call("EnterRoom",new object[]{go(house)});call("Choose",new object[]{18});
   float height=(float)type.GetField("height",flags).GetValue(e);if(Mathf.Abs(height-9.12f)>.001f)throw new Exception("Roof preview does not use scaled house top");
   call("Add",new object[]{18,new Vector3(100,height,100),0f,1f,null,null,null});var roof=items()[items().Count-1];if(data(roof).storey!=-1)throw new Exception("Roof assigned to living floor");call("Cancel",null);call("RefreshFloorVisuals",null);if(!go(roof).GetComponentInChildren<Renderer>().enabled)throw new Exception("Roof layer hides placed roof");
   call("SelectStorey",new object[]{0});call("RefreshFloorVisuals",null);if(go(roof).GetComponentInChildren<Renderer>().enabled)throw new Exception("Interior floor does not hide roof");
   call("AddStorey",null);if(data(house).storeys.Count!=2||Mathf.Abs(data(house).storeys[1].height-3.56f)>.001f)throw new Exception("Adding a real storey skipped the roof height");var l2=layers(data(house));if(l2.Count!=3||Mathf.Abs(l2[2].height-6.86f)>.001f)throw new Exception("Roof layer did not move above added storey");
   call("RemoveTopStorey",new[]{house});if(data(house).storeys.Count!=1||layers(data(house)).Count!=2)throw new Exception("Removing top storey removed/duplicated roof layer");
   call("Add",new object[]{17,new Vector3(200,1,200),0f,1f,null,null,null});var palace=items()[items().Count-1];var lp=layers(data(palace));if(lp.Count!=3||Mathf.Abs(lp[2].height-6.76f)>.001f)throw new Exception("Custom room heights ignored by roof layer");
   string saved=(string)call("Snapshot",null);for(int i=0;i<3;i++)call("Restore",new object[]{saved});foreach(var p in items())if(data(p).kind==0&&layers(data(p)).Count!=data(p).storeys.Count+1)throw new Exception("Reload duplicated roof layers");
   return new{existingHouses=true,newHouses=true,scaledPlacementHeight=true,roofVisibleOnRoofLayer=true,interiorHidesRoof=true,addRemoveStoreys=true,customRoomHeights=true,noDuplicateOnReload=true};
  }finally{call("Restore",new object[]{snapshot});}
 }
}
}
