using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool houseAiPlanPreview;int houseAiPreviewFloor=1;
 JObject BlueprintContext(HouseAiPlan p){
  var spaces=new JArray();foreach(var s in true?p.rooms.Select(HouseBlueprintSpace.FromRoom):HouseBlueprintProtocol.LogicalSpaces(p))spaces.Add(new JObject{{"id",s.id},{"name",s.name},{"floor",s.floor},{"rect",new JArray(s.x,s.z,s.width,s.depth)}});
  var floors=new JArray();foreach(var f in p.floors)floors.Add(new JObject{{"id",f.id},{"roomHeight",f.roomHeight}});
  var result=new JObject{{"floors",floors},{"spaces",spaces}};
  foreach(var value in result.Descendants().OfType<JValue>().Where(v=>v.Type==JTokenType.Float))value.Value=Math.Round(value.Value<double>(),3);return result;
 }
 string HouseBlueprintPrompt(HouseAiPlan context){
  if(true&&!houseAiRooms&&!houseAiRoofs)throw new FormatException(global::Seaside.LocalizedText.Get("2c91141ae9a1dace"));
  string text=global::Seaside.LocalizedText.Get("b68afb42b12ee08b");
  {
   text+=global::Seaside.LocalizedText.Get("e7ebd131cd3b290d")+(houseAiRooms?global::Seaside.LocalizedText.Get("8fafa8a6aae0618a"):global::Seaside.LocalizedText.Get("51a122e1a76776d9"))+"\n";
   text+=houseAiRoofs?global::Seaside.LocalizedText.Get("d2f092fa224cd8c9"):global::Seaside.LocalizedText.Get("dbab7de585aed769");
  }
  text+=global::Seaside.LocalizedText.Get("4240c71667cc6353")+HouseBlueprintExample(context).ToString(Newtonsoft.Json.Formatting.None)+global::Seaside.LocalizedText.Get("3a8b62df638c6cf4")+BlueprintContext(context).ToString(Newtonsoft.Json.Formatting.None)+"\n";
  if(houseAiCurrent){var native=HouseAiStageData(context,false);native.Remove("version");native.Remove("stage");text+=global::Seaside.LocalizedText.Get("0309f9a3e412b0cf")+native.ToString(Newtonsoft.Json.Formatting.None)+"\n";}
  if(true)foreach(int id in HouseAiReferencePresets())if(houseAiChoices.Contains("house:"+id)){var d=ItemSystem.Preset(id);var house=HouseAiReferenceHouse(id);var reference=new HouseAiPlan();var floors=ActualLayers(house);for(int i=0;i<floors.Count;i++)reference.floors.Add(new HouseAiFloor{id=i+1,roomHeight=house.blocks.Where(b=>b.storey==floors[i].id).Select(b=>b.size.y).DefaultIfEmpty(3.3f).Max()});foreach(var b in house.blocks)reference.rooms.Add(new HouseAiRoom{id=b.uid??"reference-room",name=b.name??global::Seaside.LocalizedText.Get("f477ec96325b362f"),floor=Mathf.Max(1,floors.FindIndex(f=>f.id==b.storey)+1),position=b.origin,size=b.size});text+=global::Seaside.LocalizedText.Get("b8472f39e7d909c6")+d.name+"："+BlueprintContext(reference).ToString(Newtonsoft.Json.Formatting.None)+"\n";}
  return text+global::Seaside.LocalizedText.Get("ed0877bddcccf3ca")+houseAiRequest;
 }
 JObject HouseBlueprintExample(HouseAiPlan context){
  var o=new JObject{{"version",2},{"stage","shell"}};
  {
   if(houseAiRooms){o["floors"]=new JArray(new JObject{{"id",1},{"roomHeight",3.3}},new JObject{{"id",2},{"roomHeight",3.1}});o["spaces"]=new JArray(new JObject{{"id","main-mass"},{"name",global::Seaside.LocalizedText.Get("192fe873edae39b9")},{"floor",1},{"rect",new JArray(-5,-4,6,8)}},new JObject{{"id","east-wing"},{"name",global::Seaside.LocalizedText.Get("39d27d3ec4afde87")},{"floor",1},{"rect",new JArray(1,-4,4,4)}},new JObject{{"id","rear-wing"},{"name",global::Seaside.LocalizedText.Get("ab8f4ca478477d80")},{"floor",1},{"rect",new JArray(1,0,4,4)}},new JObject{{"id","upper-main"},{"name",global::Seaside.LocalizedText.Get("394e55a63dff7054")},{"floor",2},{"rect",new JArray(-5,-4,6,8)}},new JObject{{"id","upper-wing"},{"name",global::Seaside.LocalizedText.Get("cdea95620a62cda8")},{"floor",2},{"rect",new JArray(1,-4,4,8)}});}
   if(houseAiRoofs)o["roofs"]=new JArray(new JObject{{"id","main-roof"},{"covers",houseAiRooms?new JArray("upper-main","upper-wing"):new JArray(context.rooms.Select(r=>r.id))},{"height",1.8},{"overhang",.4}});
  }return o;
 }
 void DrawHouseBlueprintPreview(Rect rect){
  try{
   var p=string.IsNullOrWhiteSpace(houseAiResult)?HouseAiContext(HouseAiTarget):ParseHouseAiResult(false);houseAiPreviewFloor=Mathf.Clamp(houseAiPreviewFloor,1,p.floors.Count);
   GUI.BeginGroup(rect);for(int f=1;f<=p.floors.Count;f++)if(GUI.Toggle(new Rect((f-1)*65,0,60,28),houseAiPreviewFloor==f,f+global::Seaside.LocalizedText.Get("396b6c05fce66524"),button))houseAiPreviewFloor=f;
   var rooms=HouseBlueprintProtocol.LogicalSpaces(p).Where(s=>s.floor==houseAiPreviewFloor).ToList();if(rooms.Count>0){float minX=rooms.Min(r=>r.x),minZ=rooms.Min(r=>r.z),maxX=rooms.Max(r=>r.x+r.width),maxZ=rooms.Max(r=>r.z+r.depth);float scale=Mathf.Min((rect.width-36)/Mathf.Max(1,maxX-minX),(rect.height-85)/Mathf.Max(1,maxZ-minZ));Func<float,float,Vector2> point=(x,z)=>new Vector2(18+(x-minX)*scale,45+(maxZ-z)*scale);
    foreach(var r in rooms){var a=point(r.x,r.z+r.depth);GUI.color=new Color(.25f,.62f,.64f,.4f);GUI.DrawTexture(new Rect(a.x,a.y,r.width*scale,r.depth*scale),Texture2D.whiteTexture);GUI.color=Color.white;GUI.Label(new Rect(a.x+3,a.y+3,r.width*scale-6,45),r.name+"\n"+r.width.ToString("0.#")+" × "+r.depth.ToString("0.#"),small);}
    Action<Vector2,Vector2,Color,float> line=(a,b,color,thickness)=>{GUI.color=color;if(Mathf.Abs(a.x-b.x)<.1f)GUI.DrawTexture(new Rect(a.x-thickness/2,Mathf.Min(a.y,b.y),thickness,Mathf.Abs(b.y-a.y)),Texture2D.whiteTexture);else if(Mathf.Abs(a.y-b.y)<.1f)GUI.DrawTexture(new Rect(Mathf.Min(a.x,b.x),a.y-thickness/2,Mathf.Abs(b.x-a.x),thickness),Texture2D.whiteTexture);else{int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a,b)/2),1,500);for(int i=0;i<=steps;i++){var at=Vector2.Lerp(a,b,(float)i/steps);GUI.DrawTexture(new Rect(at.x-thickness/2,at.y-thickness/2,thickness,thickness),Texture2D.whiteTexture);}}GUI.color=Color.white;};
   }GUI.EndGroup();
  }catch(Exception e){GUI.Label(rect,global::Seaside.LocalizedText.Get("51535a5c057f4582")+e.Message,small);}
 }
}
}

