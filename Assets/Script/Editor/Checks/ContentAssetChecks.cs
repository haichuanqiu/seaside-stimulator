using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace Seaside {
public static class ContentAssetChecks {
 public static object Run(){
  var library=ResortContentLibrary.Current;var paths=new HashSet<string>();int meshes=0;
  foreach(var reference in library.presets){var path=AssetDatabase.GetAssetPath(reference.definition);if(!paths.Add(path)||!path.EndsWith(".json"))throw new Exception("Preset does not have a unique JSON file");var definition=JsonUtility.FromJson<ResortPresetDefinition>(reference.definition.text);if(definition.template==null||!reference.visual||!AssetDatabase.Contains(reference.visual))throw new Exception("Preset assets missing: "+definition.id);foreach(var filter in reference.visual.GetComponentsInChildren<MeshFilter>(true)){if(!filter.sharedMesh&&filter.GetComponent<SupportedWallFootprint>())continue;if(!filter.sharedMesh||!AssetDatabase.Contains(filter.sharedMesh))throw new Exception("Transient preset mesh: "+definition.id);meshes++;}}
  if(!library.environment||!library.initialScene||library.Scene.layout.version<2)throw new Exception("Initial scene assets missing");
  var e=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var type=e.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;Func<string,object[],object> call=(n,a)=>type.GetMethod(n,flags).Invoke(e,a);var saved=(string)call("Snapshot",null);int instances=0;
  try{
   foreach(int id in new[]{17,32,33}){
    var canonical=JsonUtility.ToJson(library.Get(id));var uidSet=new HashSet<string>();
    for(int n=0;n<2;n++){
     var before=JsonUtility.FromJson<ResortEditor.Layout>((string)call("Snapshot",null));var old=new HashSet<string>();foreach(var item in before.items)old.Add(item.uid);
     call("Add",new object[]{id,new Vector3(120+n*60,2,150+id),37f,.8f,null,null,null});
     var after=JsonUtility.FromJson<ResortEditor.Layout>((string)call("Snapshot",null));int added=0;bool root=false;
     foreach(var item in after.items)if(!old.Contains(item.uid)){if(!uidSet.Add(item.uid))throw new Exception("Shared instance UID");added++;if(item.kind==0){root=true;if(Mathf.Abs(Mathf.DeltaAngle(item.rotation,37))>.001f)throw new Exception("Composite rotation lost");}}
     if(!root||added!=library.Get(id).composition.items.Count)throw new Exception("Composite members changed: "+id);instances++;
    }
    if(JsonUtility.ToJson(library.Get(id))!=canonical)throw new Exception("Instancing changed canonical preset data");
   }
   var roundTrip=(string)call("Snapshot",null);var count=JsonUtility.FromJson<ResortEditor.Layout>(roundTrip).items.Count;call("Restore",new object[]{roundTrip});if(JsonUtility.FromJson<ResortEditor.Layout>((string)call("Snapshot",null)).items.Count!=count)throw new Exception("Composite reload duplicated content");
   return new{independentPresetFiles=paths.Count,persistentMeshes=meshes,initialSceneFromFiles=true,compositeInstances=instances,uniqueIdentities=true,canonicalDataUnchanged=true,layoutRoundTrip=true};
  }finally{call("Restore",new object[]{saved});}
 }
}
}
