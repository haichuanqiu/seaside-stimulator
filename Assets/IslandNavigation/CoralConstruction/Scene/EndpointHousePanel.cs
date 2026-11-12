using System;
using System.Collections.Generic;
using CoralConstruction.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CoralConstruction.Scene {
 // Bind scene-authored UI and call Open from the independent path input tool.
 public sealed class EndpointHousePanel : MonoBehaviour {
  [SerializeField] GameObject panel;
  [SerializeField] Dropdown houseChoice;
  [SerializeField] Button confirm;
  [SerializeField] Text message;
  readonly List<ConstructionItem> choices=new List<ConstructionItem>();
  ConstructionDocument document;ConstructionHistory history;ConstructionSceneView view;ConstructionCatalog catalog;ConstructionItemPlacement placement;
  string pathId;bool start;
  public void Bind(ConstructionDocument doc,ConstructionHistory editHistory,ConstructionSceneView sceneView,ConstructionCatalog definitions,ConstructionGroupBehaviorRegistry behaviors=null){if(editHistory!=null && !editHistory.IsFor(doc))throw new ArgumentException("History belongs to another document.");if(view)view.EndpointClicked-=Open;document=doc;history=editHistory;view=sceneView;catalog=definitions;placement=doc!=null && editHistory!=null && definitions?new ConstructionItemPlacement(doc,editHistory,definitions,behaviors):null;if(view)view.EndpointClicked+=Open;Close();}
  public void Open(string selectedPathId,bool atStart){
   Close();if(document==null || history==null || !view || !catalog || !panel || !houseChoice || !confirm)return;
   if(!document.TryGet(selectedPathId,out var path) || path.Kind!=NodeKind.Path || !string.IsNullOrEmpty(atStart?path.StartHouseId:path.EndHouseId))return;
   if(!view.TryGetView(selectedPathId,out var pathView) || !pathView.GetComponentInChildren<ConstructionPathEndpoints>(true))return;
   choices.Clear();var labels=new List<string>();foreach(var entry in catalog.Items){if(!entry || entry.Kind!=NodeKind.House || !entry.Prefab || string.IsNullOrEmpty(entry.Id))continue;var marker=entry.Prefab.GetComponent<HouseEntrance>();if(!marker || !marker.TryGetLocalPose(out _))continue;choices.Add(entry);labels.Add(entry.DisplayName);}
   pathId=selectedPathId;start=atStart;houseChoice.ClearOptions();houseChoice.AddOptions(labels);confirm.interactable=choices.Count>0;if(message)message.text=choices.Count>0?"选择房屋，入口将自动连接栈道":"没有配置入口的房屋预设";panel.SetActive(true);
  }
  public void Confirm(){
   if(document==null || !view || !houseChoice || houseChoice.value<0 || houseChoice.value>=choices.Count || !document.TryGet(pathId,out var path) || path.Kind!=NodeKind.Path || !string.IsNullOrEmpty(start?path.StartHouseId:path.EndHouseId))return;
   if(!view.TryGetView(pathId,out var pathView))return;var endpoints=pathView.GetComponentInChildren<ConstructionPathEndpoints>(true);var entry=choices[houseChoice.value];var marker=entry.Prefab.GetComponent<HouseEntrance>();
   if(!endpoints || !endpoints.TryGet(start,out var point,out var direction) || !marker || !marker.TryGetLocalPose(out var entrance) || !HouseEndpointPlacement.TryCalculate(point,direction,entrance,1,out var pose))return;
   var root=view.transform;var rootScale=root.lossyScale;if(Mathf.Abs(rootScale.x-rootScale.y)>.0001f || Mathf.Abs(rootScale.x-rootScale.z)>.0001f || rootScale.x<=0){if(message)message.text="建造根节点需要统一缩放";return;}
   try{if(placement==null)return;var plan=placement.Prepare(entry,null,root.InverseTransformPoint(pose.Position),Quaternion.Inverse(root.rotation)*pose.Rotation,Vector3.one/rootScale.x);history.Execute(new PlaceHouseAtEndpointCommand(path,start,plan.RootId,plan.Nodes));Close();}catch(InvalidOperationException error){if(message)message.text=error.Message;}
  }
  public void Close(){pathId=null;choices.Clear();if(panel)panel.SetActive(false);}
  void OnDestroy(){if(view)view.EndpointClicked-=Open;}
 }
}
