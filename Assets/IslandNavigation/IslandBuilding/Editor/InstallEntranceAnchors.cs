using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Building.Editor {
 public static class InstallEntranceAnchors {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity";
  const string LayoutPath="Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  const string HousePath="Assets/IslandNavigation/IslandBuilding/Prefabs/house.prefab";
  const string EntrancePath="Assets/IslandNavigation/IslandBuilding/Prefabs/entrance.prefab";
  [MenuItem("Tools/Coral Bay/Install Entrance Anchors")]
  public static void Install() {
   var scene=SceneManager.GetSceneByPath(ScenePath);
   if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save IslandNavigation first");
   var editor=UnityEngine.Object.FindFirstObjectByType<BuildingEditor>(FindObjectsInactive.Include);
   if(!editor || editor.gameObject.scene!=scene)throw new InvalidOperationException("Building editor not found");
   var root=PrefabUtility.LoadPrefabContents(LayoutPath);
   try {
    var parts=root.GetComponentsInChildren<BuildingHousePart>(true).Where(p=>p.name=="房屋入口").ToArray();
    if(parts.Length!=6)throw new InvalidOperationException("Expected six unconverted entrances, found "+parts.Length);
    var source=parts.First(p=>p.GetComponentInParent<BuildingItem>().id=="original-house-01");
    var sourceHouse=source.GetComponentInParent<BuildingItem>();
    var genericOffset=source.transform.position-sourceHouse.transform.position;
    var genericRotation=source.transform.rotation.eulerAngles;
    var visual=UnityEngine.Object.Instantiate(source.gameObject);visual.name="房屋入口";visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);visual.transform.localScale=Vector3.one;
    foreach(var component in visual.GetComponentsInChildren<MonoBehaviour>(true))if(component)UnityEngine.Object.DestroyImmediate(component);
    var baseItem=visual.AddComponent<BuildingItem>();baseItem.kind="entrance";baseItem.level=BuildingLevel.Outdoor;
    AddAnchor(visual);
    var prefab=PrefabUtility.SaveAsPrefabAsset(visual,EntrancePath);UnityEngine.Object.DestroyImmediate(visual);
    var waterBefore=root.GetComponentsInChildren<BuildingWaterRegion>(true).Select(w=>w.SurfaceId).ToArray();
    var anchors=new List<BuildingSnapAnchor>();
    foreach(var part in parts) {
     var house=part.GetComponentInParent<BuildingItem>();if(!house || house.kind!="house")throw new InvalidOperationException("Entrance has no house");
     var setup=house.GetComponent<BuildingHouseEntranceSetup>() ?? house.gameObject.AddComponent<BuildingHouseEntranceSetup>();setup.entrancePrefab=prefab;setup.localPosition=house.transform.InverseTransformPoint(part.transform.position);setup.localEulerAngles=(Quaternion.Inverse(house.transform.rotation)*part.transform.rotation).eulerAngles;
     int index=part.transform.GetSiblingIndex();var placeholder=new GameObject("入口层级占位");placeholder.transform.SetParent(house.transform,false);placeholder.transform.SetSiblingIndex(index);
     part.transform.SetParent(root.transform,true);var obj=part.gameObject;UnityEngine.Object.DestroyImmediate(part);
     var item=obj.AddComponent<BuildingItem>();item.id="original-entrance-"+house.id;item.kind="entrance";item.initiallyInLayout=true;item.ownerId=house.id;item.level=BuildingLevel.Outdoor;
     anchors.Add(AddAnchor(obj));
    }
    var waterAfter=root.GetComponentsInChildren<BuildingWaterRegion>(true).Select(w=>w.SurfaceId).ToArray();
    if(!waterBefore.SequenceEqual(waterAfter))throw new InvalidOperationException("Pool identifiers changed during conversion");
    int linked=0;
    foreach(var curve in root.GetComponentsInChildren<BuildingCurve>(true)) {
     if(curve.isSlide || string.IsNullOrEmpty(curve.data.parentId) || curve.Count<2)continue;
     var point=curve.WorldPoint(curve.Count-1);var closest=anchors.OrderBy(a=>(a.Position-point).sqrMagnitude).First();
     if(Vector3.Distance(closest.Position,point)<.05f){curve.SetAnchorTarget(curve.Count-1,closest.Item.id);linked++;}
    }
    if(linked!=6)throw new InvalidOperationException("Expected six original branch endpoints, matched "+linked);
    PrefabUtility.SaveAsPrefabAsset(root,LayoutPath);
    var houseRoot=PrefabUtility.LoadPrefabContents(HousePath);
    try {var setup=houseRoot.GetComponent<BuildingHouseEntranceSetup>() ?? houseRoot.AddComponent<BuildingHouseEntranceSetup>();setup.entrancePrefab=prefab;setup.localPosition=genericOffset;setup.localEulerAngles=genericRotation;PrefabUtility.SaveAsPrefabAsset(houseRoot,HousePath);}
    finally{PrefabUtility.UnloadPrefabContents(houseRoot);}
    var entries=new List<BuildingEditor.CatalogItem>(editor.catalog ?? Array.Empty<BuildingEditor.CatalogItem>());if(!entries.Any(e=>e.kind=="entrance"))entries.Add(new BuildingEditor.CatalogItem{kind="entrance",prefab=prefab});editor.catalog=entries.ToArray();
    var catalog=editor.panel.transform.Find("Catalog");var rect=(RectTransform)catalog;rect.sizeDelta=new Vector2(rect.sizeDelta.x,Mathf.Max(rect.sizeDelta.y,595));
    if(!catalog.Find("entrance")) {
     var tile=new GameObject("entrance",typeof(RectTransform),typeof(Image),typeof(Button),typeof(BuildingPaletteItem));tile.transform.SetParent(catalog,false);var tr=(RectTransform)tile.transform;tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(0,1);tr.anchoredPosition=new Vector2(12,-534);tr.sizeDelta=new Vector2(206,49);tile.GetComponent<Image>().color=new Color(.1f,.48f,.5f,1);
     var textObject=new GameObject("Text",typeof(RectTransform),typeof(Text));textObject.transform.SetParent(tile.transform,false);var tx=(RectTransform)textObject.transform;tx.anchorMin=Vector2.zero;tx.anchorMax=Vector2.one;tx.offsetMin=new Vector2(5,2);tx.offsetMax=new Vector2(-5,-2);var label=textObject.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.text="房屋入口";label.fontSize=17;label.color=Color.white;label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;
     var palette=tile.GetComponent<BuildingPaletteItem>();palette.editor=editor;palette.kind="entrance";var button=tile.GetComponent<Button>();button.targetGraphic=tile.GetComponent<Image>();UnityEventTools.AddPersistentListener(button.onClick,palette.Click);
    }
    var water=catalog.Find("Water Catalog");if(water){var w=(RectTransform)water;w.sizeDelta=new Vector2(w.sizeDelta.x,Mathf.Max(w.sizeDelta.y,595));water.SetAsLastSibling();}
    EditorUtility.SetDirty(editor);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    Debug.Log("Configured six independent entrances and six linked boardwalk endpoints.");
   } finally {PrefabUtility.UnloadPrefabContents(root);}
  }
  static BuildingSnapAnchor AddAnchor(GameObject obj) {var point=new GameObject("吸附点");point.transform.SetParent(obj.transform,false);point.transform.localPosition=new Vector3(0,.025f,-1.2f);var anchor=obj.AddComponent<BuildingSnapAnchor>();anchor.point=point.transform;return anchor;}
 }
}
