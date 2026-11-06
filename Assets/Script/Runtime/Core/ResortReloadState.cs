using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [Serializable] sealed class ReloadItemState {
  public string uid,owner;public int storey,area;public bool buildingGroup;public BuildingData building;
 }
 [SerializeField,HideInInspector] List<ReloadItemState> reloadItems=new List<ReloadItemState>();
 public void OnBeforeSerialize(){
  if(reloadItems==null)reloadItems=new List<ReloadItemState>();else reloadItems.Clear();
  if(objects==null)return;
  foreach(var placed in objects){var item=placed?.data;if(item==null||string.IsNullOrEmpty(item.uid))continue;reloadItems.Add(new ReloadItemState{uid=item.uid,owner=item.owner,storey=item.storey,area=item.area,buildingGroup=item.buildingGroup,building=item.buildingGroup?item.Building:null});}
 }
 public void OnAfterDeserialize(){
  if(objects==null||reloadItems==null)return;var states=new Dictionary<string,ReloadItemState>();
  foreach(var state in reloadItems)if(state!=null&&!string.IsNullOrEmpty(state.uid)&&!states.ContainsKey(state.uid))states.Add(state.uid,state);
  foreach(var placed in objects){var item=placed?.data;if(item==null||string.IsNullOrEmpty(item.uid)||!states.TryGetValue(item.uid,out var state))continue;item.owner=state.owner;item.storey=state.storey;item.area=state.area;item.buildingGroup=state.buildingGroup;if(state.buildingGroup&&state.building!=null){state.building.Normalize();item.Building=state.building;}}
 }
}
}


