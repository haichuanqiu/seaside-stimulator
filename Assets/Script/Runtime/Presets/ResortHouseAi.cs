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
  var house=HouseAiCandidate;if(house==null||house.data.uid!=houseAiTarget||!HouseAiEntryAvailable(HouseAiStage.Shell))throw new FormatException(global::Seaside.LocalizedText.Get("28e6bd55686ea628"));
 }
 static string HouseAiStageTitle=>global::Seaside.LocalizedText.Get("02fcb900fc79ea57");
 Item HouseAiReferenceHouse(int id){var definition=ItemSystem.Preset(id);return definition.presetKind==ResortPresetKind.Building?definition.group?.items?.Find(item=>item.kind==0):null;}
 IEnumerable<int> HouseAiReferencePresets()=>Enumerable.Range(0,ItemSystem.Count).Where(id=>HouseAiReferenceHouse(id)!=null);
 void OpenHouseAi(HouseAiStage stage){
  var house=HouseAiCandidate;if(!HouseAiEntryAvailable(stage)){message=global::Seaside.LocalizedText.Get("ae4d3bf0d41841be");return;}
  Cancel();houseAiTarget=house.data.uid;houseAiOpen=true;houseAiCurrent=true;SetHouseAiStage(stage);
  pendingOrbit=Vector2.zero;pendingZoom=0;placementClick=false;
  if(Event.current!=null)GUI.FocusControl(null);
 }
 void SetHouseAiStage(HouseAiStage stage){
  houseAiPlanPreview=false;houseAiSnapshot=null;houseAiResult="";houseAiRequest=global::Seaside.LocalizedText.Get("988807fb199dfbb5");
  houseAiStatus=global::Seaside.LocalizedText.Get("49d16651609ead23")+HouseAiStageTitle+global::Seaside.LocalizedText.Get("6151c029eacd5c7b");houseAiLeftScroll=houseAiTextScroll=Vector2.zero;
 }
 string HouseAiState(Placed house){
  var data=CreateGroupDocument();var group=FindDocumentGroup(data.root,house.data.uid);return JsonUtility.ToJson(group)+"|rooms="+houseAiRooms+"|roofs="+houseAiRoofs;
 }
 HouseAiPlan HouseAiContext(Placed house){
  EnsureHouse(house);var plan=new HouseAiPlan{name=PlacedNode(house.data.uid)?.name??house.go.name};var floors=ActualLayers(house.data);
  for(int i=0;i<floors.Count;i++){var blocks=house.data.blocks.Where(b=>b.storey==floors[i].id).ToArray();float height=blocks.Length>0?blocks.Max(b=>b.size.y):3.3f;plan.floors.Add(new HouseAiFloor{id=i+1,height=floors[i].height,roomHeight=height});foreach(var b in blocks)plan.rooms.Add(new HouseAiRoom{id=BlockUid(b),name=string.IsNullOrEmpty(b.name)?global::Seaside.LocalizedText.Get("5a7cac5f9198557e")+(plan.rooms.Count+1):b.name,floor=i+1,position=b.origin,size=b.size});}
  if(plan.rooms.Count==0){var b=DefaultRoomBlock(house.data);plan.rooms.Add(new HouseAiRoom{id="base-room",name=global::Seaside.LocalizedText.Get("633e434cd118f674"),floor=1,position=b.origin,size=b.size});}
  foreach(var p in objects.Where(p=>p.data.owner==house.data.uid)){
   var tr=p.go.transform;var pos=house.go.transform.InverseTransformPoint(tr.position);
   if(IsRoof(p.data.kind)){var mesh=MeshBoundsInSpace(tr,house.go.transform);if(p.data.aiRoofSpaces!=null&&p.data.aiRoofSpaces.Any(id=>plan.rooms.Any(r=>r.id==id))){var roof=new HouseAiRoof{id=p.data.aiPartId,covers=p.data.aiRoofSpaces.Where(id=>plan.rooms.Any(r=>r.id==id)).ToList(),height=mesh.size.y};roof.room=roof.covers[0];roof.overhang=Mathf.Max(0,(mesh.size.x-HouseBlueprintProtocol.RoofBounds(roof,plan).size.x)/2);plan.roofs.Add(roof);}else{var room=plan.rooms.OrderBy(r=>(r.position+Vector3.up*r.size.y-pos).sqrMagnitude).FirstOrDefault();if(room!=null)plan.roofs.Add(new HouseAiRoof{room=room.id,height=mesh.size.y,overhang=Mathf.Max(.1f,(mesh.size.x-room.size.x)/2)});}continue;}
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
 void CopyHouseAiPrompt(){try{RequireHouseAiScope();if(string.IsNullOrWhiteSpace(houseAiRequest))throw new FormatException(global::Seaside.LocalizedText.Get("3a15c298e981e656"));GUIUtility.systemCopyBuffer=HouseAiPrompt();houseAiSnapshot=HouseAiState(HouseAiTarget);houseAiStatus=global::Seaside.LocalizedText.Get("8b2022a019fdd2b9");}catch(Exception e){houseAiStatus=global::Seaside.LocalizedText.Get("a8a4f1b7076301d3")+e.Message;}}
 void CopyHouseAiFeedback(){GUIUtility.systemCopyBuffer=global::Seaside.LocalizedText.Get("160a1fc3dc6dc14c")+HouseAiStageTitle+"）：\n"+houseAiStatus+global::Seaside.LocalizedText.Get("8351b6029c3d60e4")+global::Seaside.LocalizedText.Get("ecfbad8bb135109a")+global::Seaside.LocalizedText.Get("58f1623419209f7b")+houseAiResult;if(HouseAiTarget!=null)GUIUtility.systemCopyBuffer+=global::Seaside.LocalizedText.Get("a462805eeb73d04f")+BlueprintContext(HouseAiContext(HouseAiTarget)).ToString(Newtonsoft.Json.Formatting.None);}
 HouseAiPlan ParseHouseAiResult(bool copied){RequireHouseAiScope();var input=AiJson.ReadObject(houseAiResult,100000);if(input["version"]?.Value<int>()!=2||input["stage"]?.Value<string>()!="shell")throw new FormatException(global::Seaside.LocalizedText.Get("cb0394c73a3bd9de"));return HouseBlueprintProtocol.Parse(input,HouseAiStage.Shell,HouseAiContext(HouseAiTarget),houseAiRooms,houseAiRoofs);}
}
}



