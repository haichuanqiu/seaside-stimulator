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
  if(true&&!houseAiRooms&&!houseAiRoofs)throw new FormatException("请至少选择房间体块或屋顶。");
  string text="你是游戏房屋设计助手。使用平面关系方案version=2，只返回当前步骤完整JSON，不要Markdown或解释。单位米，房屋局部坐标；二维数组为[x,z]，东+x、北+z。按当前步骤设计，房体步骤只关注建筑外观比例与体量。游戏计算Y坐标和几何，不要求结构力学，不因相交、越界、悬空而拒绝。保留未要求修改的内容，遗漏的已选条目会删除。不要返回其他步骤。\n";
  {
   text+="stage必须为shell。"+(houseAiRooms?"输出floors和spaces。floors:[{id:1,roomHeight:3.3}]，1~4层连续编号，层高2.6~4.5。spaces:[{id,name,floor,rect:[左下x,左下z,宽,深]}]，最多20个矩形，宽深0.2~30。游戏自动叠层、建体块和地板，保持稳定id以便后续修改。spaces仅是外观几何积木，不是室内房间。根据玩家需求和提供的参考，关注建筑轮廓、比例、前后错落、高低和屋顶组合，用少量体块拼出大致外形，通常2~8块即可；数量取决于外形，不按房间数量拆分。名称用主房体、左翼、右翼、上层退台体块等；禁止规划客厅、卧室、卫生间、衣帽间、走廊或室内动线。室内分区留到硬装阶段。一个体块可容纳多个功能房间。体块自动生成外墙和地板，露台、泳池、滑梯、支柱不能通过给体块起名字表达；未支持的外观元素先省略，勿把露台生成为封闭房间。":"房间体块和楼层保持原样，不要输出floors或spaces。")+"\n";
   text+=houseAiRoofs?"输出roofs:[{id,covers:[体块id],height:1.5,overhang:0.4}]。一个屋顶可覆盖多个体块；游戏取这些体块的外包矩形，在最高体块顶面生成坡屋顶。L形屋顶请拆成多个覆盖组，避免跨空区的大外包矩形。最多20个。\n":"屋顶保持原样，禁止输出roofs。\n";
  }
  text+="正确字段示例（仅演示格式，实际请按需求和当前范围设计）：\n"+HouseBlueprintExample(context).ToString(Newtonsoft.Json.Formatting.None)+"\n只读当前房体/空间/墙段（必须使用真实引用）：\n"+BlueprintContext(context).ToString(Newtonsoft.Json.Formatting.None)+"\n";
  if(houseAiCurrent){var native=HouseAiStageData(context,false);native.Remove("version");native.Remove("stage");text+="已有本步骤的原生几何，仅供参考，字段不是输出格式：\n"+native.ToString(Newtonsoft.Json.Formatting.None)+"\n";}
  if(true)foreach(int id in HouseAiReferencePresets())if(houseAiChoices.Contains("house:"+id)){var d=ItemSystem.Preset(id);var house=HouseAiReferenceHouse(id);var reference=new HouseAiPlan();var floors=ActualLayers(house);for(int i=0;i<floors.Count;i++)reference.floors.Add(new HouseAiFloor{id=i+1,roomHeight=house.blocks.Where(b=>b.storey==floors[i].id).Select(b=>b.size.y).DefaultIfEmpty(3.3f).Max()});foreach(var b in house.blocks)reference.rooms.Add(new HouseAiRoom{id=b.uid??"reference-room",name=b.name??"参考体块",floor=Mathf.Max(1,floors.FindIndex(f=>f.id==b.storey)+1),position=b.origin,size=b.size});text+="造型参考 "+d.name+"："+BlueprintContext(reference).ToString(Newtonsoft.Json.Formatting.None)+"\n";}
  return text+"玩家需求：\n"+houseAiRequest;
 }
 JObject HouseBlueprintExample(HouseAiPlan context){
  var o=new JObject{{"version",2},{"stage","shell"}};
  {
   if(houseAiRooms){o["floors"]=new JArray(new JObject{{"id",1},{"roomHeight",3.3}},new JObject{{"id",2},{"roomHeight",3.1}});o["spaces"]=new JArray(new JObject{{"id","main-mass"},{"name","首层主房体"},{"floor",1},{"rect",new JArray(-5,-4,6,8)}},new JObject{{"id","east-wing"},{"name","东侧翼体块"},{"floor",1},{"rect",new JArray(1,-4,4,4)}},new JObject{{"id","rear-wing"},{"name","后侧翼体块"},{"floor",1},{"rect",new JArray(1,0,4,4)}},new JObject{{"id","upper-main"},{"name","上层主房体"},{"floor",2},{"rect",new JArray(-5,-4,6,8)}},new JObject{{"id","upper-wing"},{"name","上层侧翼"},{"floor",2},{"rect",new JArray(1,-4,4,8)}});}
   if(houseAiRoofs)o["roofs"]=new JArray(new JObject{{"id","main-roof"},{"covers",houseAiRooms?new JArray("upper-main","upper-wing"):new JArray(context.rooms.Select(r=>r.id))},{"height",1.8},{"overhang",.4}});
  }return o;
 }
 void DrawHouseBlueprintPreview(Rect rect){
  try{
   var p=string.IsNullOrWhiteSpace(houseAiResult)?HouseAiContext(HouseAiTarget):ParseHouseAiResult(false);houseAiPreviewFloor=Mathf.Clamp(houseAiPreviewFloor,1,p.floors.Count);
   GUI.BeginGroup(rect);for(int f=1;f<=p.floors.Count;f++)if(GUI.Toggle(new Rect((f-1)*65,0,60,28),houseAiPreviewFloor==f,f+" 层",button))houseAiPreviewFloor=f;
   var rooms=HouseBlueprintProtocol.LogicalSpaces(p).Where(s=>s.floor==houseAiPreviewFloor).ToList();if(rooms.Count>0){float minX=rooms.Min(r=>r.x),minZ=rooms.Min(r=>r.z),maxX=rooms.Max(r=>r.x+r.width),maxZ=rooms.Max(r=>r.z+r.depth);float scale=Mathf.Min((rect.width-36)/Mathf.Max(1,maxX-minX),(rect.height-85)/Mathf.Max(1,maxZ-minZ));Func<float,float,Vector2> point=(x,z)=>new Vector2(18+(x-minX)*scale,45+(maxZ-z)*scale);
    foreach(var r in rooms){var a=point(r.x,r.z+r.depth);GUI.color=new Color(.25f,.62f,.64f,.4f);GUI.DrawTexture(new Rect(a.x,a.y,r.width*scale,r.depth*scale),Texture2D.whiteTexture);GUI.color=Color.white;GUI.Label(new Rect(a.x+3,a.y+3,r.width*scale-6,45),r.name+"\n"+r.width.ToString("0.#")+" × "+r.depth.ToString("0.#"),small);}
    Action<Vector2,Vector2,Color,float> line=(a,b,color,thickness)=>{GUI.color=color;if(Mathf.Abs(a.x-b.x)<.1f)GUI.DrawTexture(new Rect(a.x-thickness/2,Mathf.Min(a.y,b.y),thickness,Mathf.Abs(b.y-a.y)),Texture2D.whiteTexture);else if(Mathf.Abs(a.y-b.y)<.1f)GUI.DrawTexture(new Rect(Mathf.Min(a.x,b.x),a.y-thickness/2,Mathf.Abs(b.x-a.x),thickness),Texture2D.whiteTexture);else{int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a,b)/2),1,500);for(int i=0;i<=steps;i++){var at=Vector2.Lerp(a,b,(float)i/steps);GUI.DrawTexture(new Rect(at.x-thickness/2,at.y-thickness/2,thickness,thickness),Texture2D.whiteTexture);}}GUI.color=Color.white;};
   }GUI.EndGroup();
  }catch(Exception e){GUI.Label(rect,"无法预览："+e.Message,small);}
 }
}
}

