using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public enum ResortPresetKind { Item, Group, Building }
[Serializable] public class ResortPresetDefinition {
 public ResortPresetKind presetKind;
 public string hierarchyInteraction;
 public int id,sortOrder,rootVisualId;public string name,symbol;public CatalogSection section;public ItemFeatures features;public float openingWidth,openingHeight;
 public ResortEditor.Item item;public ResortEditor.Layout group;
 public Vector3 entrancePosition;public float entranceRotation;
 public int[] replacements;public bool walkAllowed;
}
[Serializable] public class ResortSceneSettings {
 public Color background,ambientLight;public float fieldOfView,nearClip,farClip,fogStart,fogEnd;
 public Vector3 target;public float yaw,pitch,distance;
 public float placementHeight,walkFieldOfView,walkNearClip;
}
[Serializable] public class ResortInitialScene {public ResortEditor.Layout layout;public ResortSceneSettings settings;}
[Serializable] public class ResortContentReference {public TextAsset definition;public GameObject visual;}
[CreateAssetMenu(menuName="Coral Atelier/Content library")]
public sealed class ResortContentLibrary:ScriptableObject {
 public List<ResortContentReference> presets=new List<ResortContentReference>();
 public Material primitiveMaterial,buildingWallMaterial,buildingFloorMaterial,buildingRoofMaterial,buildingFrameMaterial,doorHandleMaterial,windowGlassMaterial;
 public TextAsset initialScene;public GameObject environment,seaPlatformPrefab;public string[] sectionNames;
 static ResortContentLibrary current;Dictionary<int,ResortPresetDefinition> definitions;Dictionary<int,GameObject> visuals;ResortInitialScene scene;
 public static ResortContentLibrary Current {get{if(!current)current=Resources.Load<ResortContentLibrary>("Resort/ContentLibrary");if(!current)throw new InvalidOperationException("Missing ContentLibrary asset");return current;}}
 void OnEnable(){definitions=null;visuals=null;scene=null;}
 public void ReloadDefinitions(){definitions=null;visuals=null;Read();}
 void Read(){
  if(definitions!=null)return;
  definitions=new Dictionary<int,ResortPresetDefinition>();visuals=new Dictionary<int,GameObject>();
  try{
   foreach(var entry in presets){
    if(entry==null||!entry.definition)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("7841e2e9c3661f19"));
    var value=JsonUtility.FromJson<ResortPresetDefinition>(entry.definition.text);
    if(value==null||definitions.ContainsKey(value.id)||(value.presetKind==ResortPresetKind.Item&&!entry.visual))throw new InvalidOperationException("Invalid preset asset: "+entry.definition.name);
    definitions.Add(value.id,value);visuals.Add(value.id,entry.visual);
   }
   foreach(var value in definitions.Values)if(ResortEditor.HasGroupContent(value.group))ResortEditor.ReadGroupDocument(value.group);
  }catch{definitions=null;visuals=null;throw;}
 }
 public ResortInitialScene Scene {get{if(scene==null){scene=JsonUtility.FromJson<ResortInitialScene>(initialScene.text);if(scene?.layout!=null)ResortEditor.ReadGroupDocument(scene.layout);}return scene;}}
 // Persisted kind: reserve 41 for player assemblies; never recycle this ID.
 public const int PlayerAssemblyId=41;
 public ResortPresetDefinition Get(int id){if(id==PlayerAssemblyId)return new ResortPresetDefinition{id=id,name=global::Seaside.LocalizedText.Get("ff3fcb3a920dc4ba"),symbol=global::Seaside.LocalizedText.Get("76acfbf2e9e3914e"),section=CatalogSection.Presets,features=ItemFeatures.Hidden,replacements=Array.Empty<int>(),item=new ResortEditor.Item{kind=id}};Read();if(!definitions.TryGetValue(id,out var value))throw new InvalidOperationException("Missing preset "+id);return value;}
 public GameObject Visual(int id){Read();return visuals[id];}
 public Material Material(int id,string childName,int slot=0){foreach(var renderer in Visual(id).GetComponentsInChildren<Renderer>(true))if(renderer.name==childName)return renderer.sharedMaterials[slot];throw new InvalidOperationException("Missing preset material "+id+" / "+childName);}
 public GameObject CreateVisual(int id){if(id==PlayerAssemblyId)return new GameObject(global::Seaside.LocalizedText.Get("ff3fcb3a920dc4ba"));var go=Instantiate(Visual(id));go.name=Get(id).name;return go;}
 public ResortEditor.Item DefaultItem(int id)=>YachtConfiguration.Copy(Get(id).item);
 public int PresetFor(ResortEditor.Item item){Read();if(!string.IsNullOrEmpty(item.preset))foreach(var value in definitions.Values)if(value.item!=null&&value.item.preset==item.preset)return value.id;return item.kind;}
}
}
