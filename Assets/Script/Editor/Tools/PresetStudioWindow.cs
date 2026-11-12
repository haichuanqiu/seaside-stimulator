using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Seaside.EditorTools {
public sealed class PresetStudioWindow:EditorWindow {
 const string MainScenePath="Assets/Scenes/CoralAtelier.unity";
 const string StudioScenePath="Assets/Scenes/PresetStudio.unity";

 [MenuItem("Coral Atelier/Preset Studio/Open")]
 public static void OpenStudio(){
  if(!File.Exists(Path.GetFullPath(StudioScenePath)))CreateOrRepairScene();else EditorSceneManager.OpenScene(StudioScenePath,OpenSceneMode.Single);
  var window=GetWindow<PresetStudioWindow>("Preset Studio");window.minSize=new Vector2(390,250);window.Show();
 }

 [MenuItem("Coral Atelier/Preset Studio/Create or Repair Scene")]
 public static void CreateOrRepairScene(){
  if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
  var source=EditorSceneManager.OpenScene(MainScenePath,OpenSceneMode.Single);
  if(!EditorSceneManager.SaveScene(source,StudioScenePath,true))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("df435d28397d84f7"));
  var studio=EditorSceneManager.OpenScene(StudioScenePath,OpenSceneMode.Single);var settings=FindFirstObjectByType<PresetStudioWorkspace>();
  if(!settings){var go=new GameObject("Preset Studio Settings");settings=go.AddComponent<PresetStudioWorkspace>();settings.definitionId=32;}
  EditorSceneManager.MarkSceneDirty(studio);EditorSceneManager.SaveScene(studio);GetWindow<PresetStudioWindow>("Preset Studio").Show();
 }

 void OnGUI(){
  EditorGUILayout.Space(10);EditorGUILayout.LabelField(global::Seaside.LocalizedText.Get("8028941893059784"),EditorStyles.boldLabel);
  EditorGUILayout.HelpBox(global::Seaside.LocalizedText.Get("42e712a6e8269b17"),MessageType.Info);
  bool correct=SceneManager.GetActiveScene().path==StudioScenePath&&FindFirstObjectByType<PresetStudioWorkspace>();
  if(!correct&&GUILayout.Button(global::Seaside.LocalizedText.Get("f98b86ba9e82f3c3"),GUILayout.Height(36)))CreateOrRepairScene();
  else if(!EditorApplication.isPlaying&&GUILayout.Button(global::Seaside.LocalizedText.Get("1a80d0ceb97edd20"),GUILayout.Height(36)))EditorApplication.EnterPlaymode();
  else if(EditorApplication.isPlaying&&GUILayout.Button(global::Seaside.LocalizedText.Get("8bfe791d7f556abc"),GUILayout.Height(36)))EditorApplication.ExitPlaymode();
  EditorGUILayout.Space(8);EditorGUILayout.LabelField(global::Seaside.LocalizedText.Get("7d4013fee2bf56fc"),EditorStyles.boldLabel);
  EditorGUILayout.LabelField(global::Seaside.LocalizedText.Get("2d8aae44d4858539"),EditorStyles.wordWrappedLabel);
  EditorGUILayout.LabelField(global::Seaside.LocalizedText.Get("c19d1840930c3c4c"),EditorStyles.wordWrappedLabel);
  EditorGUILayout.LabelField(global::Seaside.LocalizedText.Get("bb616eeced55b5ae"),EditorStyles.wordWrappedLabel);
 }
}

[InitializeOnLoad]
static class PresetStudioEditorBridge {
 static PresetStudioEditorBridge(){PresetStudioWorkspace.PublishRequested-=Publish;PresetStudioWorkspace.PublishRequested+=Publish;EditorSceneManager.sceneOpened-=OnSceneOpened;EditorSceneManager.sceneOpened+=OnSceneOpened;}
 static void OnSceneOpened(Scene scene,OpenSceneMode mode){if(scene.path=="Assets/Scenes/PresetStudio.unity")EditorApplication.delayCall+=()=>EditorWindow.GetWindow<PresetStudioWindow>("Preset Studio").Show();}

 static void Publish(int id,ResortEditor.Layout layout){
  var entry=Entry(id)??throw new InvalidOperationException(global::Seaside.LocalizedText.Get("c6b63d2879b90b5e")+id);var definition=JsonUtility.FromJson<ResortPresetDefinition>(entry.definition.text)??throw new InvalidOperationException(global::Seaside.LocalizedText.Get("28e4b80dce6c71db"));
  ResortEditor.ReadGroupDocument(layout);var items=layout.items.Select(Copy).ToList();if(items.Count==0)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("33818c0db63e9ebc"));bool composite=definition.presetKind!=ResortPresetKind.Item;
  if(!composite){var primary=items.LastOrDefault(item=>ResortContentLibrary.Current.PresetFor(item)==id)??items.Last();items=new List<ResortEditor.Item>{primary};}
  if(composite)definition.group=layout;
  else {var item=items[0];item.uid="";item.owner="";definition.item=item;definition.group=new ResortEditor.Layout();}
  string json=JsonUtility.ToJson(definition,true);var check=JsonUtility.FromJson<ResortPresetDefinition>(json);if(check==null||(composite&&!ResortEditor.HasGroupContent(check.group)))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("cd445971fa1d9f5a"));
  GameObject prefabRoot=composite?null:BuildPrefab(definition,items,false);
  try{string prefabPath=AssetDatabase.GetAssetPath(entry.visual),jsonPath=AssetDatabase.GetAssetPath(entry.definition);if(string.IsNullOrEmpty(prefabPath)||string.IsNullOrEmpty(jsonPath))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("e4466af845b80b19"));if(prefabRoot)PrefabUtility.SaveAsPrefabAsset(prefabRoot,prefabPath);File.WriteAllText(Path.GetFullPath(jsonPath),json);AssetDatabase.ImportAsset(jsonPath,ImportAssetOptions.ForceUpdate);AssetDatabase.SaveAssets();ResortContentLibrary.Current.ReloadDefinitions();}
  finally{if(prefabRoot)UnityEngine.Object.DestroyImmediate(prefabRoot);}
 }

 static GameObject BuildPrefab(ResortPresetDefinition definition,List<ResortEditor.Item> items,bool composite){
  if(!composite){var item=Copy(items[0]);var go=CreateVisual(definition.id,item);go.name=definition.name;go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);go.transform.localScale=Vector3.one;return go;}
  var root=new GameObject(definition.name);foreach(var item in items){var go=CreateVisual(definition.id,item);go.name=$"{item.kind:00} · {ResortContentLibrary.Current.Get(item.kind).name}";go.transform.SetParent(root.transform,false);ApplyTransform(go.transform,item);}return root;
 }

 static GameObject CreateVisual(int presetId,ResortEditor.Item item){
  if(item.kind==2&&item.bezierKeys?.Count>=2)return BezierWaterSlide.Create(item.bezierKeys,item.pathWidth);if(item.kind==4&&item.bezierKeys?.Count>=2)return BezierBoardwalk.Create(item.bezierKeys,item.pathWidth);if(item.kind==4&&item.boardwalkLength>0)return ResortFloorSpace.Boardwalk(item.boardwalkLength);
  var library=ResortContentLibrary.Current;var go=item.kind==0?library.CreateVisual(library.Get(presetId).rootVisualId):UnityEngine.Object.Instantiate(library.Visual(item.kind));if(item.kind==0)PrepareHouse(go,item);return go;
 }

 static void PrepareHouse(GameObject go,ResortEditor.Item item){
  if(item.blocks?.Count>0){var building=go.GetComponentInChildren<ResortBuilding>(true);if(!building)building=go.AddComponent<ResortBuilding>();building.Initialize(item.blocks,item.windows,item.interiorWalls);}ApplyHouseStructure(go,item);
 }

 static void ApplyHouseStructure(GameObject house,ResortEditor.Item item){
  foreach(Transform child in house.transform)if(child.name=="Deck"||child.name=="Deck seam"||child.name=="Stilt")child.localPosition+=item.baseFloorOffset;foreach(var surface in house.GetComponentsInChildren<BuildingSurface>(true))if(surface.name=="Module roof")surface.transform.localPosition+=item.roofLayerOffset;
  foreach(Transform child in house.transform){if(child.name!="Deck"&&child.name!="Deck seam"&&child.name!="Stilt")continue;var tag=child.GetComponent<FloorMembership>();int storey=tag&&tag.storey!=0?tag.storey:item.baseStorey;var state=item.structures?.Find(value=>value.storey==storey&&value.outdoor);if(state==null)continue;var origin=item.baseFloorOffset;var point=child.localPosition-origin;child.localPosition=origin+state.offset+new Vector3(point.x*state.scaleX,point.y,point.z*state.scaleZ);child.localScale=Vector3.Scale(child.localScale,new Vector3(state.scaleX,1,state.scaleZ));}
 }

 static void ApplyTransform(Transform transform,ResortEditor.Item item){transform.SetPositionAndRotation(item.position,Quaternion.Euler(0,item.rotation,0));var planar=item.planarScale;if(planar.x<=0||planar.y<=0)planar=Vector2.one;transform.localScale=new Vector3(planar.x,item.heightScale>0?item.heightScale:1,planar.y)*Mathf.Max(.0001f,item.scale);}
 static ResortEditor.Item Copy(ResortEditor.Item item)=>JsonUtility.FromJson<ResortEditor.Item>(JsonUtility.ToJson(item));
 static ResortContentReference Entry(int id){foreach(var entry in ResortContentLibrary.Current.presets)if(entry.definition&&JsonUtility.FromJson<ResortPresetDefinition>(entry.definition.text)?.id==id)return entry;return null;}
}
}
