using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool houseAiOpen,houseAiCurrent=true,houseAiRooms=true,houseAiRoofs=true;
 string houseAiTarget,houseAiRequest="",houseAiResult="",houseAiStatus="",houseAiSnapshot;
 readonly HashSet<string> houseAiChoices=new HashSet<string>();
 Vector2 houseAiLeftScroll,houseAiTextScroll,houseAiRequestScroll,houseAiFeedbackScroll;
 Placed HouseAiTarget=>FindItem(houseAiTarget);
 Placed HouseAiCandidate=>CurrentHouse()?.data.kind==0?CurrentHouse():null;
 bool HouseAiEntryAvailable(HouseAiStage stage){
  if(stage!=HouseAiStage.Shell)return false;
  var house=HouseAiCandidate;if(house==null||preview||walkMode||presetWorkshop)return false;var location=CurrentEditorLocation();if(location.node!=PlacedNode(house.data.uid)?.id)return false;
  return location.scope==EditorScope.Node;
 }
 void RequireHouseAiScope(){
  var house=HouseAiCandidate;if(house==null||house.data.uid!=houseAiTarget||!HouseAiEntryAvailable(HouseAiStage.Shell))throw new FormatException("当前展示的房屋或楼层已改变，请从对应层级重新打开 AI 编辑。");
 }
 const string HouseAiStageTitle="体块与屋顶 AI";
 IEnumerable<int> HouseAiReferencePresets()=>Enumerable.Range(0,ResortItemCatalog.Count).Where(id=>{var d=ResortContentLibrary.Current.Get(id);return d.hierarchyInteraction=="building"&&d.template?.kind==0;});
 void OpenHouseAi(HouseAiStage stage){
  var house=HouseAiCandidate;if(!HouseAiEntryAvailable(stage)){message="请进入已有房屋的层级，再打开房屋 AI 编辑。";return;}
  Cancel();houseAiTarget=house.data.uid;houseAiOpen=true;houseAiCurrent=true;SetHouseAiStage(stage);
  pendingOrbit=Vector2.zero;pendingZoom=0;placementClick=false;
  if(Event.current!=null)GUI.FocusControl(null);
 }
 void SetHouseAiStage(HouseAiStage stage){
  houseAiPlanPreview=false;houseAiSnapshot=null;houseAiResult="";houseAiRequest="用少量体块和屋顶设计一栋海景度假屋，外形有高低错落，不划分室内房间";
  houseAiStatus="本次仅编辑"+HouseAiStageTitle+"，其余内容保留；支持整体撤销。";houseAiLeftScroll=houseAiTextScroll=Vector2.zero;
 }
 string HouseAiState(Placed house){
  ReconcileSceneHierarchy();var root=PlacedNode(house.data.uid);var ids=sceneHierarchy.nodes.Where(n=>sceneHierarchy.Descendant(n.id,root.id)).Select(n=>n.placedUid).Where(v=>!string.IsNullOrEmpty(v)).ToHashSet();var data=new Layout{version=4,hierarchy=new SceneHierarchy{nodes=sceneHierarchy.nodes.Where(n=>sceneHierarchy.Descendant(n.id,root.id)).ToList()}};foreach(var p in objects)if(ids.Contains(p.data.uid)||p.data.owner==house.data.uid)data.items.Add(p.data);return JsonUtility.ToJson(data)+"|rooms="+houseAiRooms+"|roofs="+houseAiRoofs;
 }
 HouseAiPlan HouseAiContext(Placed house){
  EnsureHouse(house);var plan=new HouseAiPlan{name=PlacedNode(house.data.uid)?.name??house.go.name};var floors=ActualLayers(house.data);
  for(int i=0;i<floors.Count;i++){var blocks=house.data.blocks.Where(b=>b.storey==floors[i].id).ToArray();float height=blocks.Length>0?blocks.Max(b=>b.size.y):3.3f;plan.floors.Add(new HouseAiFloor{id=i+1,height=floors[i].height,roomHeight=height});foreach(var b in blocks)plan.rooms.Add(new HouseAiRoom{id=BlockUid(b),name=string.IsNullOrEmpty(b.name)?"房间 "+(plan.rooms.Count+1):b.name,floor=i+1,position=b.origin,size=b.size});}
  if(plan.rooms.Count==0){var b=DefaultRoomBlock(house.data);plan.rooms.Add(new HouseAiRoom{id="base-room",name="原房间",floor=1,position=b.origin,size=b.size});}
  foreach(var p in objects.Where(p=>p.data.owner==house.data.uid)){
   var tr=p.go.transform;var pos=house.go.transform.InverseTransformPoint(tr.position);float rotation=Mathf.DeltaAngle(house.data.rotation,p.data.rotation);var scale=new Vector3(house.go.transform.InverseTransformVector(tr.right*tr.lossyScale.x).magnitude,house.go.transform.InverseTransformVector(tr.up*tr.lossyScale.y).magnitude,house.go.transform.InverseTransformVector(tr.forward*tr.lossyScale.z).magnitude);int floor=floors.FindIndex(v=>v.id==p.data.storey)+1;
   if(IsRoof(p.data.kind)&&p.data.aiRoofSpaces!=null&&p.data.aiRoofSpaces.Any(id=>plan.rooms.Any(r=>r.id==id))){var roof=new HouseAiRoof{id=p.data.aiPartId,covers=p.data.aiRoofSpaces.Where(id=>plan.rooms.Any(r=>r.id==id)).ToList(),height=p.data.roofShape.y*scale.y};roof.room=roof.covers[0];roof.overhang=Mathf.Max(0,(p.data.roofShape.x*scale.x-HouseBlueprintProtocol.RoofBounds(roof,plan).size.x)/2);plan.roofs.Add(roof);continue;}if(IsRoof(p.data.kind)){var room=plan.rooms.OrderBy(r=>(r.position+Vector3.up*r.size.y-pos).sqrMagnitude).FirstOrDefault();if(room!=null&&p.data.roofShape.y>0)plan.roofs.Add(new HouseAiRoof{room=room.id,height=p.data.roofShape.y*scale.y,overhang=Mathf.Max(.1f,(p.data.roofShape.x*scale.x-room.size.x)/2)});continue;}
  }
  foreach(var space in house.data.aiSpaces??new List<HouseBlueprintSpace>()){int f=floors.FindIndex(v=>v.id==space.floor)+1;if(f<1)continue;var room=plan.rooms.Find(r=>r.id==space.id);plan.spaces.Add(room!=null?HouseBlueprintSpace.FromRoom(room):new HouseBlueprintSpace{id=space.id,name=space.name,floor=f,x=space.x,z=space.z,width=space.width,depth=space.depth});}
  if(plan.spaces.Count==0)plan.spaces=plan.rooms.Select(HouseBlueprintSpace.FromRoom).ToList();
  return plan;
 }
 JObject HouseAiStageData(HouseAiPlan plan,bool output){
  var all=JObject.Parse(HouseAiProtocol.Json(plan));foreach(var value in all.Descendants().OfType<JValue>().Where(v=>v.Type==JTokenType.Float))value.Value=Math.Round(value.Value<double>(),3);var result=new JObject{{"version",1},{"stage","shell"}};
  {if(!output||houseAiRooms){result["floors"]=all["floors"];result["rooms"]=all["rooms"];}if(houseAiRoofs)result["roofs"]=all["roofs"];}
  return result;
 }
 string HouseAiPrompt()=>HouseBlueprintPrompt(HouseAiContext(HouseAiTarget));
 void CopyHouseAiPrompt(){try{RequireHouseAiScope();if(string.IsNullOrWhiteSpace(houseAiRequest))throw new FormatException("请先输入需求。");GUIUtility.systemCopyBuffer=HouseAiPrompt();houseAiSnapshot=HouseAiState(HouseAiTarget);houseAiStatus="已复制本步骤的精简提示词；粘贴同一步骤的JSON即可。";}catch(Exception e){houseAiStatus="复制失败："+e.Message;}}
 void CopyHouseAiFeedback(){GUIUtility.systemCopyBuffer="游戏编辑器反馈（"+HouseAiStageTitle+"）：\n"+houseAiStatus+"\n请修正格式、字段和引用错误，保持原提示词中勾选的编辑范围。只返回本步骤完整的最终 JSON，不要只返回修改片段。"+"当前结构允许穿模、悬空和重叠，可由玩家后续手动调整。"+"\n本次未通过的 JSON：\n"+houseAiResult;if(HouseAiTarget!=null)GUIUtility.systemCopyBuffer+="\n当前可用引用（只读）：\n"+BlueprintContext(HouseAiContext(HouseAiTarget)).ToString(Newtonsoft.Json.Formatting.None);}
 HouseAiPlan ParseHouseAiResult(bool copied){RequireHouseAiScope();var input=AiJson.ReadObject(houseAiResult,100000);if(input["version"]?.Value<int>()!=2||input["stage"]?.Value<string>()!="shell")throw new FormatException("仅支持 version=2、stage=shell 的房屋外形方案。");return HouseBlueprintProtocol.Parse(input,HouseAiStage.Shell,HouseAiContext(HouseAiTarget),houseAiRooms,houseAiRoofs);}
}
}



