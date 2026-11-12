using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CoralBay.WalkIn;

namespace CoralBay.Building.Editor {
 public static class InstallWaterProps {
  const string Scene="Assets/IslandNavigation/Scenes/IslandNavigation.unity", Root="Assets/IslandNavigation/IslandBuilding/Prefabs/";
  static readonly string[] Names={"藤编漂浮果盘","椰子饮品浮盘","珊瑚粉泳圈","海盐蓝泳圈","双人充气浮排"};
  static readonly Color Teal=new Color(.1f,.48f,.5f,1), Cream=new Color(.95f,.93f,.86f,.97f), Dark=new Color(.05f,.25f,.28f,1);
  [MenuItem("Tools/Coral Bay/Install Water Props")]
  public static void Install() {
   var scene=SceneManager.GetSceneByPath(Scene);
   if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save IslandNavigation before setup");
   var editor=UnityEngine.Object.FindFirstObjectByType<BuildingEditor>(FindObjectsInactive.Include);
   if(!editor || editor.gameObject.scene!=scene)throw new InvalidOperationException("Building editor not found");
   var prefabs=new GameObject[Names.Length];for(int i=0;i<Names.Length;i++)prefabs[i]=MakePrefab(i);
   ConfigurePools("Assets/IslandNavigation/Art/SavedIslandLayout.prefab");ConfigurePools(Root+"house.prefab");
   if(!editor.waterWorld)editor.waterWorld=editor.gameObject.AddComponent<BuildingWaterWorld>();
   var entries=new List<BuildingEditor.CatalogItem>(editor.catalog??Array.Empty<BuildingEditor.CatalogItem>());
   for(int i=0;i<Names.Length;i++){string kind="water"+(36+i);if(!entries.Any(x=>x.kind==kind))entries.Add(new BuildingEditor.CatalogItem{kind=kind,prefab=prefabs[i]});}
   editor.catalog=entries.ToArray();ConfigureCatalog(editor);
   EditorUtility.SetDirty(editor);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
  static GameObject MakePrefab(int index) {
   string kind="water"+(36+index), destination=Root+kind+".prefab";
   var existing=AssetDatabase.LoadAssetAtPath<GameObject>(destination);if(existing)return existing;
   string source="Assets/Prefab/Resort/WaterProps/"+(36+index)+"-"+Names[index]+".prefab";
   var art=AssetDatabase.LoadAssetAtPath<GameObject>(source);if(!art)throw new InvalidOperationException("Water art missing: "+source);
   var root=new GameObject(Names[index]);var visual=UnityEngine.Object.Instantiate(art);visual.name="Water Visual";visual.transform.SetParent(root.transform,false);
   foreach(var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))if(behaviour)UnityEngine.Object.DestroyImmediate(behaviour);
   var item=root.AddComponent<BuildingItem>();item.kind=kind;item.canPlaceOnWater=true;
   var floating=root.AddComponent<WalkInFloatingProp>();floating.visual=visual.transform;
   var prefab=PrefabUtility.SaveAsPrefabAsset(root,destination);UnityEngine.Object.DestroyImmediate(root);return prefab;
  }
  static void ConfigurePools(string path) {
   if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))return;
   var root=PrefabUtility.LoadPrefabContents(path);
   try {foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name=="Pool water" && !t.GetComponent<BuildingWaterRegion>())t.gameObject.AddComponent<BuildingWaterRegion>();PrefabUtility.SaveAsPrefabAsset(root,path);}
   finally{PrefabUtility.UnloadPrefabContents(root);}
  }
  static void ConfigureCatalog(BuildingEditor editor) {
   var catalog=editor.panel.transform.Find("Catalog");if(!catalog)throw new InvalidOperationException("Catalog not found");
   ((RectTransform)catalog).sizeDelta=new Vector2(230,535);
   var controller=catalog.GetComponent<BuildingWaterCatalog>();if(!controller)controller=catalog.gameObject.AddComponent<BuildingWaterCatalog>();
   if(!controller.panel) {
    var panel=Box(catalog,"Water Catalog",new Vector2(0,1),Vector2.zero,new Vector2(230,535),Cream);controller.panel=panel;
    var back=Button(panel.transform,"Back",new Vector2(12,-8),new Vector2(206,38),"‹ 返回全部物品");UnityEventTools.AddPersistentListener(back.onClick,controller.Close);
    for(int i=0;i<Names.Length;i++) {
     string kind="water"+(36+i);var tile=Button(panel.transform,kind,new Vector2(12,-54-i*60),new Vector2(206,49),Names[i]);
     var palette=tile.gameObject.AddComponent<BuildingPaletteItem>();palette.editor=editor;palette.kind=kind;UnityEventTools.AddPersistentListener(tile.onClick,palette.Click);
    }
    panel.SetActive(false);
   }
   if(!catalog.Find("Open Water Catalog")) {var open=Button(catalog,"Open Water Catalog",new Vector2(12,-474),new Vector2(206,49),"水上物品  ›");UnityEventTools.AddPersistentListener(open.onClick,controller.Open);}
   controller.panel.transform.SetAsLastSibling();
  }
  static GameObject Box(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,Color color){var g=new GameObject(name,typeof(RectTransform),typeof(Image));g.transform.SetParent(parent,false);var r=(RectTransform)g.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;g.GetComponent<Image>().color=color;return g;}
  static Button Button(Transform parent,string name,Vector2 pos,Vector2 size,string value){var g=Box(parent,name,new Vector2(0,1),pos,size,Teal);var label=new GameObject("Text",typeof(RectTransform),typeof(Text));label.transform.SetParent(g.transform,false);var r=(RectTransform)label.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(5,2);r.offsetMax=new Vector2(-5,-2);var text=label.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.text=value;text.fontSize=15;text.color=Color.white;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;var button=g.AddComponent<Button>();button.targetGraphic=g.GetComponent<Image>();return button;}
 }
}
