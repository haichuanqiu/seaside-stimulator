using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace Seaside {
public static class PalacePresetTools {
 public static string Export(GameObject root){
  const string folder="Assets/Prefab/Exported/LagoonPalace";
  System.IO.Directory.CreateDirectory(folder);foreach(var category in new[]{"Material","Mesh","Texture"})System.IO.Directory.CreateDirectory("Assets/"+category+"/Exported/LagoonPalace");AssetDatabase.Refresh();int index=0;
  Action<UnityEngine.Object,string> persist=(asset,label)=>{if(asset&&!AssetDatabase.Contains(asset))AssetDatabase.CreateAsset(asset,AssetDatabase.GenerateUniqueAssetPath("Assets/"+(asset is Material?"Material":asset is Mesh?"Mesh":"Texture")+"/Exported/LagoonPalace/"+label+"_"+(index++)+(asset is Material?".mat":".asset")));};
  foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))foreach(var material in renderer.sharedMaterials){if(!material)continue;persist(material.mainTexture,"ThatchTexture");persist(material,"Material");}
  foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))persist(filter.sharedMesh,"Mesh");
  var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/LagoonPalace.prefab");AssetDatabase.SaveAssets();return AssetDatabase.GetAssetPath(prefab);
 }
 public static object Check(){
  var editor=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var type=editor.GetType();var flags=BindingFlags.NonPublic|BindingFlags.Instance;var list=(System.Collections.IList)type.GetField("objects",flags).GetValue(editor);object palace=null;
  foreach(var p in list)if(((ResortEditor.Item)p.GetType().GetField("data").GetValue(p)).preset==LagoonPalace.Key)palace=p;
  if(palace==null)throw new Exception("Preset missing");var go=(GameObject)palace.GetType().GetField("go").GetValue(palace);var data=(ResortEditor.Item)palace.GetType().GetField("data").GetValue(palace);
  if(data.kind!=0||data.blocks.Count!=6||data.storeys.Count!=2||data.windows.Count<6)throw new Exception("Editable preset structure missing");
  var roundTrip=JsonUtility.FromJson<ResortEditor.Item>(JsonUtility.ToJson(data));if(roundTrip.preset!=LagoonPalace.Key||roundTrip.blocks.Count!=6)throw new Exception("Preset save data lost");
  type.GetMethod("EnterRoom",flags).Invoke(editor,new object[]{go});var detail=go.GetComponentInChildren<PalaceDetails>(true);foreach(Transform child in detail.transform)if(child.name=="Palace thatch roof"&&child.gameObject.activeSelf)throw new Exception("Roof blocks interior view");
  type.GetMethod("SelectStorey",flags).Invoke(editor,new object[]{1});type.GetMethod("RefreshCutaway",flags).Invoke(editor,null);var upper=detail.transform.Find("Upper storey furnishings");if(!upper.gameObject.activeSelf)throw new Exception("Upper gallery missing");
  type.GetMethod("ExitRoom",flags).Invoke(editor,null);
  return new{editableRooms=data.blocks.Count,storeys=data.storeys.Count,openings=data.windows.Count,interiorCutaway=true,upperGallery=true,persistence=true};
 }
}
}
