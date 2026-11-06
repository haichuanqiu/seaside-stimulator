using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Seaside {
[Serializable] public sealed class AssemblyPart {
 public string id,name,parent,primitive="Cube",color="#D1B38C";
 public Vector3 position,rotation,scale=Vector3.one;
}
[Serializable] public sealed class AssemblyPreset {
 public int version=1;public string id,name="新预设";public List<AssemblyPart> parts=new List<AssemblyPart>();
}
public static class AssemblyProtocol {
 public static readonly string[] Types={"Cube","Sphere","Capsule","Cylinder","Plane","Quad","Group"};
 public static readonly string[] Labels={"方块","球体","胶囊","圆柱","平面","四边面","分组"};
 public static AssemblyPreset Copy(AssemblyPreset value)=>JsonUtility.FromJson<AssemblyPreset>(JsonUtility.ToJson(value));
 public static string Json(AssemblyPreset value)=>JsonUtility.ToJson(value,true);
 static string Required(JToken obj,string field,int limit=80){var t=obj[field];if(t==null||t.Type!=JTokenType.String||string.IsNullOrWhiteSpace(t.Value<string>())||t.Value<string>().Length>limit)throw new FormatException(field+" 必须为非空文本，最长 "+limit+" 字符。");return t.Value<string>();}
 static Vector3 Vector(JToken obj,string field,float min,float max){
  var t=obj[field] as JObject;if(t==null)throw new FormatException("缺少向量 "+field);var v=Vector3.zero;
  for(int a=0;a<3;a++){var n=t["xyz"[a].ToString()];if(n==null||(n.Type!=JTokenType.Float&&n.Type!=JTokenType.Integer))throw new FormatException(field+" 必须包含数字 x/y/z。");float f=n.Value<float>();if(float.IsNaN(f)||float.IsInfinity(f)||f<min||f>max)throw new FormatException(field+" 数值必须在 "+min+" 到 "+max+" 之间。");v[a]=f;}return v;
 }
 public static AssemblyPreset Parse(string json,ISet<string> allowed=null){
  var root=AiJson.ReadObject(json,250000);
  if(root["version"]?.Type!=JTokenType.Integer||root["version"].Value<int>()!=1)throw new FormatException("version 必须为 1。");
  var result=new AssemblyPreset{name=Required(root,"name",60)};var array=root["parts"] as JArray;if(array==null||array.Count<1||array.Count>128)throw new FormatException("parts 必须包含 1~128 个素体或分组。");
  foreach(var token in array){if(!(token is JObject))throw new FormatException("每个 part 必须是对象。");var p=new AssemblyPart{id=Required(token,"id"),name=Required(token,"name",60),primitive=Required(token,"primitive"),position=Vector(token,"position",-100,100),rotation=Vector(token,"rotation",-3600,3600),scale=Vector(token,"scale",.02f,100),color=Required(token,"color",9)};
   if(!Types.Contains(p.primitive)||p.primitive!="Group"&&allowed!=null&&!allowed.Contains(p.primitive))throw new FormatException("使用了未允许的素体："+p.primitive);
   var parent=token["parent"];if(parent==null||parent.Type!=JTokenType.String)throw new FormatException("parent 必须是文本，根节点使用空字符串。");p.parent=parent.Value<string>();
   if(p.color.Length!=7||p.color[0]!='#'||!ColorUtility.TryParseHtmlString(p.color,out _))throw new FormatException("color 必须为 #RRGGBB。");result.parts.Add(p);
  }
  var ids=new Dictionary<string,AssemblyPart>();foreach(var p in result.parts){if(ids.ContainsKey(p.id))throw new FormatException("素体 ID 重复。");ids.Add(p.id,p);}
  foreach(var p in result.parts){var seen=new HashSet<string>();for(var cursor=p;cursor!=null;){if(!seen.Add(cursor.id))throw new FormatException("分组不能形成循环。");if(string.IsNullOrEmpty(cursor.parent))break;if(!ids.TryGetValue(cursor.parent,out cursor)||cursor.primitive!="Group")throw new FormatException("父节点必须是存在的 Group。");}}
  if(!result.parts.Any(p=>p.primitive!="Group"))throw new FormatException("预设至少需要一个可见素体。");return result;
 }
 public static bool Descendant(AssemblyPreset preset,string id,string ancestor){var part=preset.parts.Find(p=>p.id==id);for(int i=0;part!=null&&i<=preset.parts.Count;i++){if(part.id==ancestor)return true;part=preset.parts.Find(p=>p.id==part.parent);}return false;}
 public static ResortEditor.Group ToGroup(AssemblyPreset draft){
  var value=Parse(Json(draft));var root=new ResortEditor.Group{id=draft.id,name=value.name};var groups=new Dictionary<string,ResortEditor.Group>();
  foreach(var p in value.parts)if(p.primitive=="Group")groups.Add(p.id,new ResortEditor.Group{id=p.id,name=p.name,position=p.position,angles=p.rotation,scale=p.scale});
  foreach(var p in value.parts){var parent=string.IsNullOrEmpty(p.parent)?root:groups[p.parent];if(p.primitive=="Group")parent.groups.Add(groups[p.id]);else parent.items.Add(new ResortEditor.Item{uid=p.id,kind=ResortContentLibrary.PlayerAssemblyId,generator="primitive",primitiveName=p.name,primitiveType=p.primitive,primitiveColor=p.color,position=p.position,primitiveAngles=p.rotation,primitiveScale=p.scale,scale=1});}
  return root;
 }
 public static AssemblyPreset FromGroup(ResortEditor.Group root){
  var result=new AssemblyPreset{id=root.id,name=root.name};
  Action<ResortEditor.Group,string> visit=null;visit=(group,parent)=>{
   foreach(var child in group.groups){result.parts.Add(new AssemblyPart{id=child.id,name=child.name,parent=parent,primitive="Group",position=child.position,rotation=child.angles,scale=child.scale});visit(child,child.id);}
   foreach(var item in group.items){if(item.generator!="primitive")throw new FormatException("素体工坊只能编辑素体组合");result.parts.Add(new AssemblyPart{id=item.uid,name=string.IsNullOrEmpty(item.primitiveName)?item.primitiveType:item.primitiveName,parent=parent,primitive=item.primitiveType,color=item.primitiveColor,position=item.position,rotation=item.primitiveAngles,scale=item.primitiveScale});}
  };visit(root,"");var parsed=Parse(Json(result));parsed.id=result.id;return parsed;
 }
 public static ResortEditor.Layout ToSceneLayout(AssemblyPreset draft){
  var group=ToGroup(draft);group.id=string.IsNullOrEmpty(group.id)?Guid.NewGuid().ToString("N"):group.id;
  Action<ResortEditor.Group,Matrix4x4> flatten=null;flatten=(node,parent)=>{
   var matrix=parent*Matrix4x4.TRS(node.position,Quaternion.Euler(node.angles),node.scale);
   foreach(var item in node.items){item.position=matrix.MultiplyPoint3x4(item.position);item.primitiveAngles=(matrix.rotation*Quaternion.Euler(item.primitiveAngles)).eulerAngles;var size=new Vector3(matrix.GetColumn(0).magnitude,matrix.GetColumn(1).magnitude,matrix.GetColumn(2).magnitude);item.primitiveScale=Vector3.Scale(item.primitiveScale,size);}
   foreach(var child in node.groups)flatten(child,matrix);
   node.position=matrix.MultiplyPoint3x4(Vector3.zero);node.angles=matrix.rotation.eulerAngles;node.scale=new Vector3(matrix.GetColumn(0).magnitude,matrix.GetColumn(1).magnitude,matrix.GetColumn(2).magnitude);
  };flatten(group,Matrix4x4.identity);
  var region=new ResortEditor.Group{id="player-region",name="默认区",role="region"};region.groups.Add(group);var layout=new ResortEditor.Layout();layout.root.groups.Add(region);return layout;
 }
}
// Player assets live outside Resources. Scene instances carry a full copy of their composition.
public sealed class PlayerPresetStore {
 [Serializable] sealed class Library {public int version=1;public List<ResortEditor.Group> groups=new List<ResortEditor.Group>();}
 public List<AssemblyPreset> Presets {get;private set;}=new List<AssemblyPreset>();
 public string Error {get;private set;}
 readonly string path;
 public PlayerPresetStore(string file){path=file;try{if(!File.Exists(path))return;var library=JsonUtility.FromJson<Library>(File.ReadAllText(path));if(library==null||library.version!=1||library.groups==null)throw new FormatException("预设库格式无效。");var ids=new HashSet<string>();foreach(var group in library.groups){if(string.IsNullOrEmpty(group.id)||!ids.Add(group.id))throw new FormatException("预设库 ID 无效。");Presets.Add(AssemblyProtocol.FromGroup(group));}}catch(Exception e){Presets.Clear();Error="预设库读取失败："+e.Message;}}
 public AssemblyPreset Save(AssemblyPreset draft,bool copy){
  if(Error!=null)throw new IOException(Error+" 请先备份或修复 "+path);
  var value=AssemblyProtocol.Parse(AssemblyProtocol.Json(draft));value.id=copy||string.IsNullOrEmpty(draft.id)?Guid.NewGuid().ToString("N"):draft.id;
  var next=Presets.Select(AssemblyProtocol.Copy).ToList();int index=next.FindIndex(p=>p.id==value.id);if(index<0)next.Add(value);else next[index]=value;
  Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(new Library{groups=next.Select(AssemblyProtocol.ToGroup).ToList()},true));if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);Presets=next;return AssemblyProtocol.Copy(value);
 }
}
public sealed class AssemblyVisual:MonoBehaviour {
 readonly List<Material> owned=new List<Material>();
 public static GameObject Create(AssemblyPreset preset,int layer=0){
  var root=new GameObject(preset.name);var visual=root.AddComponent<AssemblyVisual>();var nodes=new Dictionary<string,GameObject>();
  try{foreach(var part in preset.parts){var go=part.primitive=="Group"?new GameObject(part.name):GameObject.CreatePrimitive((PrimitiveType)Enum.Parse(typeof(PrimitiveType),part.primitive));go.name=part.name;go.layer=layer;go.transform.SetParent(root.transform,false);nodes.Add(part.id,go);var tag=go.AddComponent<AssemblyPartIdentity>();tag.id=part.id;
    var r=go.GetComponent<Renderer>();if(r){var mat=new Material(ResortContentLibrary.Current.primitiveMaterial);ColorUtility.TryParseHtmlString(part.color,out var c);mat.color=c;r.sharedMaterial=mat;visual.owned.Add(mat);}}
   foreach(var part in preset.parts){var t=nodes[part.id].transform;t.SetParent(string.IsNullOrEmpty(part.parent)?root.transform:nodes[part.parent].transform,false);t.localPosition=part.position;t.localEulerAngles=part.rotation;t.localScale=part.scale;}root.layer=layer;return root;
  }catch{root.SetActive(false);UnityEngine.Object.Destroy(root);throw;}
 }
 void OnDestroy(){foreach(var mat in owned)if(mat)Destroy(mat);}
}
public sealed class AssemblyPartIdentity:MonoBehaviour {public string id;}
}
