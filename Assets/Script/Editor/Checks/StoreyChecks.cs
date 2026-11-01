using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class StoreyChecks {
 static void Require(bool b,string m){if(!b)throw new Exception(m);}
 public static object Run(){
  var editor=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var flags=BindingFlags.NonPublic|BindingFlags.Instance;var type=editor.GetType();
  Func<string,object[],object> call=(name,args)=>type.GetMethod(name,flags).Invoke(editor,args);
  Func<IList> items=()=> (IList)type.GetField("objects",flags).GetValue(editor);
  Func<object,ResortEditor.Item> data=p=>(ResortEditor.Item)p.GetType().GetField("data").GetValue(p);
  Func<object,GameObject> go=p=>(GameObject)p.GetType().GetField("go").GetValue(p);
  Func<int,Vector3,object> add=(id,p)=>{call("Add",new object[]{id,p,0f,1f,null,null,null});return items()[items().Count-1];};
  string snapshot=(string)call("Snapshot",null);
  try{
   var house=add(0,new Vector3(100,2,100));var houseData=data(house);call("EnterRoom",new object[]{go(house)});
   Require(houseData.storeys.Count==1,"A new house must have one storey");
   int boundary=(int)call("AutoStorey",new object[]{house,1.76f});Require(boundary==houseData.baseStorey,"1.5m boundary must join existing storey");
   var low=add(14,new Vector3(100,3.26f,100));Require(data(low).storey==houseData.baseStorey,"Nearby floor did not join base storey");
   var high=add(14,new Vector3(100,6,100));Require(houseData.storeys.Count==2&&data(high).storey!=data(low).storey,"Far floor must create another storey");
   var nearby=add(14,new Vector3(100,7.49f,100));Require(data(nearby).storey==data(high).storey,"Nearest actual floor height was not used");
   call("AssignFloor",new object[]{go(nearby).GetComponentInChildren<FloorMembership>(),houseData.baseStorey});Require(data(nearby).storey==houseData.baseStorey,"Manual storey assignment failed");
   call("SelectStorey",new object[]{0});call("RefreshCutaway",null);call("RefreshFloorVisuals",null);
   Require(go(low).GetComponentInChildren<Renderer>().enabled&&!go(high).GetComponentInChildren<Renderer>().enabled,"Upper storey floor was not hidden");
   var colors=new MaterialPropertyBlock();go(low).GetComponentInChildren<Renderer>().GetPropertyBlock(colors);Require(colors.GetColor("_BaseColor").a==0,"Selected storey must retain original material");
   call("SelectStorey",new object[]{1});call("RefreshCutaway",null);call("RefreshFloorVisuals",null);go(low).GetComponentInChildren<Renderer>().GetPropertyBlock(colors);Require(colors.GetColor("_BaseColor").a>.9f,"Unselected lower storey should be colored");
   go(high).GetComponentInChildren<Renderer>().GetPropertyBlock(colors);Require(colors.GetColor("_BaseColor").a==0,"Switching storeys must restore the newly selected floor material");call("SelectStorey",new object[]{0});call("RefreshCutaway",null);call("RefreshFloorVisuals",null);
   call("CommitBlock",new object[]{new RoomBlock{origin=new Vector3(0,10,0),size=new Vector3(4,3.3f,4)}});Require(houseData.blocks[houseData.blocks.Count-1].storey!=0,"New room floor lacks storey membership");   cameraWallCheck(editor,type,flags,house,go(house),houseData);
   call("Choose",new object[]{3});type.GetField("height",flags).SetValue(editor,2.26f);var camera=Camera.main;camera.transform.position=new Vector3(100,17,85);camera.transform.LookAt(new Vector3(100,2.26f,100));
      var point=camera.WorldToScreenPoint(new Vector3(100,2.26f,100));var cursor=new Vector2(point.x,point.y);
   call("HandlePointerEvent",new object[]{EventType.MouseDown,0,cursor,Vector2.zero});Require(!(bool)type.GetField("placementClick",flags).GetValue(editor),"Left click must not drop a dragged object");
   call("HandlePointerEvent",new object[]{EventType.MouseDown,1,cursor,Vector2.zero});call("HandlePointerEvent",new object[]{EventType.MouseDrag,1,cursor+Vector2.right*30,Vector2.right*30});call("HandlePointerEvent",new object[]{EventType.MouseUp,1,cursor+Vector2.right*30,Vector2.zero});Require(!(bool)type.GetField("placementClick",flags).GetValue(editor),"Orbit drag must not place an object");type.GetField("pendingOrbit",flags).SetValue(editor,Vector2.zero);
   call("HandlePointerEvent",new object[]{EventType.MouseDown,1,cursor,Vector2.zero});call("HandlePointerEvent",new object[]{EventType.MouseUp,1,cursor,Vector2.zero});Require((bool)type.GetField("placementClick",flags).GetValue(editor),"Right click must queue placement");call("ProcessPointer",new object[]{cursor,true});
   Require((int)type.GetField("tool",flags).GetValue(editor)==-1&&type.GetField("preview",flags).GetValue(editor)==null&&type.GetField("selected",flags).GetValue(editor)!=null,"Right click did not finish placement and retain selection");
   string saved=(string)call("Snapshot",null);string uid=houseData.uid;call("Restore",new object[]{saved});var restored=call("FindItem",new object[]{uid});Require(restored!=null&&data(restored).storeys.Count==houseData.storeys.Count,"Storeys were lost on save/load");
   return new {rightClickFinishes=true,leftClickDoesNotDrop=true,orbitDoesNotDrop=true,thresholdInclusive=true,nearestFloorHeight=true,manualAssignment=true,previewColor=true,upperFloorsHidden=true,roomFloorAssigned=true,wallsAssignedAndHidden=true,wallManualAssignment=true,persistence=true};
  }finally{call("Restore",new object[]{snapshot});}
 }
 static void cameraWallCheck(ResortEditor editor,Type type,BindingFlags flags,object owner,GameObject house,ResortEditor.Item data){
  var camera=Camera.main;camera.transform.position=house.transform.position+new Vector3(-10,16,-10);camera.transform.LookAt(house.transform.position);
  type.GetMethod("SelectStorey",flags).Invoke(editor,new object[]{0});type.GetMethod("RefreshCutaway",flags).Invoke(editor,null);type.GetMethod("RefreshFloorVisuals",flags).Invoke(editor,null);
  int upper=0;FloorMembership editable=null;
  foreach(var tag in house.GetComponentsInChildren<FloorMembership>(true))if(tag.wall){
   Require(tag.storey!=0,"Wall has no storey");
   if(tag.localHeight>9){upper++;foreach(var r in tag.GetComponentsInChildren<Renderer>(true))Require(!r.enabled,"Upper storey wall still renders");if(tag.gameObject.activeInHierarchy)editable=tag;}
  }
  Require(upper>0&&editable!=null,"Test needs an upper wall");int baseId=data.baseStorey;
  type.GetMethod("AssignFloor",flags).Invoke(editor,new object[]{editable,baseId});type.GetMethod("RefreshFloorVisuals",flags).Invoke(editor,null);Require(editable.storey==baseId&&editable.GetComponentInChildren<Renderer>().enabled,"Manual wall layer did not affect visibility");
  type.GetMethod("ExitRoom",flags).Invoke(editor,null);type.GetMethod("RefreshFloorVisuals",flags).Invoke(editor,null);
  foreach(var tag in house.GetComponentsInChildren<FloorMembership>(true))if(tag.wall)foreach(var r in tag.GetComponentsInChildren<Renderer>(true))Require(r.enabled,"Exiting preview did not restore wall");
  type.GetMethod("EnterRoom",flags).Invoke(editor,new object[]{house});
 }
}
}



