using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Seaside {
public enum HouseAiStage { Shell }
[Serializable] public class HouseAiFloor {public int id;public float height,roomHeight=3.3f;}
[Serializable] public class HouseAiRoom {public string id,name;public int floor;public Vector3 position,size;}
[Serializable] public class HouseAiRoof {public string id,room;public List<string> covers;public float height=1.5f,overhang=.4f;}
[Serializable] public class HouseAiPlan {
 public bool blueprint;public List<HouseBlueprintSpace> spaces=new List<HouseBlueprintSpace>();public List<string> warnings=new List<string>();public int version=1;public string name="AI 海景房屋";public List<HouseAiFloor> floors=new List<HouseAiFloor>();public List<HouseAiRoom> rooms=new List<HouseAiRoom>();public List<HouseAiRoof> roofs=new List<HouseAiRoof>();
}
public static class HouseAiProtocol {
 public static string Json(HouseAiPlan p)=>JsonUtility.ToJson(p,true);
 static FormatException Bad(string s)=>new FormatException(s);
 static string Path(JToken t,string key)=>string.IsNullOrEmpty(t.Path)?key:t.Path+"."+key;
 internal static string Text(JToken t,string key){var v=t[key];if(v==null||v.Type!=JTokenType.String||string.IsNullOrWhiteSpace(v.Value<string>())||v.Value<string>().Length>80)throw Bad(Path(t,key)+" 必须是非空文本（最多80字符）。");return v.Value<string>();}
 internal static float Number(JToken t,string key,float min,float max){var v=t[key];if(v==null||(v.Type!=JTokenType.Integer&&v.Type!=JTokenType.Float))throw Bad(Path(t,key)+" 必须为数字。");float n=v.Value<float>();if(float.IsNaN(n)||float.IsInfinity(n)||n<min||n>max)throw Bad(Path(t,key)+" 必须在 "+min+"~"+max+" 之间。");return n;}
 internal static int Integer(JToken t,string key,int min,int max){if(t[key]?.Type!=JTokenType.Integer)throw Bad(Path(t,key)+" 必须为整数。");return (int)Number(t,key,min,max);}
 internal static JArray Array(JToken t,string key,int min,int max){var a=t[key] as JArray;if(a==null||a.Count<min||a.Count>max||a.Any(v=>!(v is JObject)))throw Bad(Path(t,key)+" 必须包含 "+min+"~"+max+" 个对象。");return a;}
}
}
