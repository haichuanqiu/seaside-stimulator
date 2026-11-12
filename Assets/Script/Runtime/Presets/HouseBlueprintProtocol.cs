using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static Seaside.HouseAiProtocol;
namespace Seaside {
[Serializable] public sealed class HouseBlueprintSpace {
 public string id,name;public int floor;public float x,z,width,depth;
 public static HouseBlueprintSpace FromRoom(HouseAiRoom r)=>new HouseBlueprintSpace{id=r.id,name=r.name,floor=r.floor,x=r.position.x-r.size.x/2,z=r.position.z-r.size.z/2,width=r.size.x,depth=r.size.z};
}
// The AI describes a plan. This compiler resolves shared boundaries, wall attachments and floor heights.
// It produces the existing native editor data; it does not build a parallel scene or run external code.
public static class HouseBlueprintProtocol {
 static JArray List(JObject o,string key,int max)=>o[key]==null?new JArray():Array(o,key,0,max);
 static float Optional(JToken o,string key,float fallback,float min,float max)=>o[key]==null?fallback:Number(o,key,min,max);
 static float[] Tuple(JToken o,string key,int length){var a=o[key] as JArray;if(a==null||a.Count!=length)throw new FormatException(o.Path+"."+key+global::Seaside.LocalizedText.Get("39e37c3b0dfa49af")+length+global::Seaside.LocalizedText.Get("cccab28d5b5aed20"));var result=new float[length];for(int i=0;i<length;i++)result[i]=Number(new JObject{{key+"["+i+"]",a[i].DeepClone()}},key+"["+i+"]",-40,40);return result;}
 static List<HouseBlueprintSpace> Spaces(JObject input,HouseAiPlan plan){
  var spaces=new List<HouseBlueprintSpace>();var ids=new HashSet<string>();foreach(var o in Array(input,"spaces",1,20)){var r=Tuple(o,"rect",4);string id=Text(o,"id");if(id.Length>32||!ids.Add(id))throw new FormatException(global::Seaside.LocalizedText.Get("026f6fe71d547a0c"));if(r[2]<.2f||r[2]>30||r[3]<.2f||r[3]>30)throw new FormatException(global::Seaside.LocalizedText.Get("c66bd42e887e02ee"));spaces.Add(new HouseBlueprintSpace{id=id,name=Text(o,"name"),floor=Integer(o,"floor",1,plan.floors.Count),x=r[0],z=r[1],width=r[2],depth=r[3]});}return spaces;
 }
 public static List<HouseBlueprintSpace> LogicalSpaces(HouseAiPlan plan)=>plan.spaces.Count>0?plan.spaces:plan.rooms.Select(HouseBlueprintSpace.FromRoom).ToList();
 static HouseAiRoom SpaceRoom(HouseBlueprintSpace s,HouseAiPlan plan)=>new HouseAiRoom{id=s.id,name=s.name,floor=s.floor,position=new Vector3(s.x+s.width/2,plan.floors[s.floor-1].height,s.z+s.depth/2),size=new Vector3(s.width,plan.floors[s.floor-1].roomHeight,s.depth)};
 public static HouseAiPlan Parse(JObject input,HouseAiStage stage,HouseAiPlan context,bool editRooms=true,bool editRoofs=true,bool refreshing=false){
  Integer(input,"version",2,2);if(Text(input,"stage")!="shell")throw new FormatException(global::Seaside.LocalizedText.Get("5a4f61e09a6cd5a3"));if(!editRooms&&!editRoofs)throw new FormatException(global::Seaside.LocalizedText.Get("8d4bed52b2a17d76"));var allowed=new List<string>{"version","stage"};if(editRooms)allowed.AddRange(new[]{"floors","spaces"});if(editRoofs)allowed.Add("roofs");var extra=input.Properties().FirstOrDefault(v=>!allowed.Contains(v.Name));if(extra!=null)throw new FormatException(global::Seaside.LocalizedText.Get("ebd5c674f186ba61")+extra.Name);
  HouseAiPlan p;
  {
   p=new HouseAiPlan{floors=context.floors,rooms=context.rooms,roofs=editRoofs?new List<HouseAiRoof>():context.roofs};
   if(editRooms){
    p.floors=new List<HouseAiFloor>();
    float y=context.floors.Count>0?context.floors[0].height:.26f;
    foreach(var f in Array(input,"floors",1,4)){
     int id=Integer(f,"id",1,4);
     if(id!=p.floors.Count+1)throw new FormatException(global::Seaside.LocalizedText.Get("c38bc45e2d030f77"));
     float height=Number(f,"roomHeight",2.6f,4.5f);
     p.floors.Add(new HouseAiFloor{id=id,height=y,roomHeight=height});
     y+=height;
    }
    p.spaces=Spaces(input,p);
    p.rooms=p.spaces.Select(space=>SpaceRoom(space,p)).ToList();
   }
   if(editRoofs){var ids=new HashSet<string>();foreach(var roof in List(input,"roofs",20)){string id=Text(roof,"id");if(!ids.Add(id))throw new FormatException(global::Seaside.LocalizedText.Get("e44220be79efc0d0")+id);var covers=roof["covers"] as JArray;if(covers==null||covers.Count==0||covers.Count>20||covers.Any(v=>v.Type!=JTokenType.String))throw new FormatException(global::Seaside.LocalizedText.Get("be4a87f1495979b3"));var refs=covers.Values<string>().Distinct().ToList();foreach(string key in refs)if(!p.rooms.Any(r=>r.id==key))throw new FormatException(global::Seaside.LocalizedText.Get("b69bef4f6535e80e")+key);p.roofs.Add(new HouseAiRoof{id=id,room=refs[0],covers=refs,height=Optional(roof,"height",1.5f,.1f,10),overhang=Optional(roof,"overhang",.4f,0,5)});}}
  }
  p.blueprint=true;return p;
 }
 public static Bounds RoofBounds(HouseAiRoof roof,HouseAiPlan plan){var rooms=roof.covers!=null&&roof.covers.Count>0?plan.rooms.Where(r=>roof.covers.Contains(r.id)).ToList():plan.rooms.Where(r=>r.id==roof.room).ToList();if(rooms.Count==0)throw new FormatException(global::Seaside.LocalizedText.Get("e787faf0cd205636"));var b=new Bounds(rooms[0].position,Vector3.zero);foreach(var r in rooms){b.Encapsulate(r.position-new Vector3(r.size.x/2,0,r.size.z/2));b.Encapsulate(r.position+new Vector3(r.size.x/2,r.size.y,r.size.z/2));}return b;}
}
}
