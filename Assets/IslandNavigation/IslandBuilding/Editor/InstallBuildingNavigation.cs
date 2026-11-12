using System;
using System.Linq;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Building.Editor {
 public static class InstallBuildingNavigation {
  const string ScenePath = "Assets/IslandNavigation/Scenes/IslandNavigation.unity";
  const string LayoutPath = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  static readonly Color Dark = new Color(.05f,.25f,.28f,.96f), Teal = new Color(.1f,.48f,.5f,1), Cream = new Color(.95f,.93f,.86f,.97f);
  [MenuItem("Tools/Coral Bay/Install Building Navigation")]
  public static void Install() {
   var scene = SceneManager.GetSceneByPath(ScenePath);
   if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Stop Play mode and open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || !controller.islandView.buildingEditor) throw new InvalidOperationException("Building editor not found");
   ConfigureOriginalOwners(); ConfigurePanel(controller.islandView.buildingEditor);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
  }
  [MenuItem("Tools/Coral Bay/Update Building Level Selector")]
  public static void UpdateLevelSelector() {
   var scene = SceneManager.GetSceneByPath(ScenePath);
   if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Stop Play mode and open and save IslandNavigation before setup"); return; }
   var nav = UnityEngine.Object.FindFirstObjectByType<BuildingNavigation>(FindObjectsInactive.Include);
   if (!nav || nav.gameObject.scene != scene || !nav.editor) throw new InvalidOperationException("Building navigation not found");
   ConfigureLevelSelector(nav);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  [MenuItem("Tools/Coral Bay/Update Building Scope Navigation")]
  public static void UpdateScopeNavigation() {
   var scene=SceneManager.GetSceneByPath(ScenePath);
   if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode, open and save IslandNavigation first");
   var nav=UnityEngine.Object.FindFirstObjectByType<BuildingNavigation>(FindObjectsInactive.Include);
   if(!nav || nav.gameObject.scene!=scene || !nav.editor || !nav.enterButton || !nav.backButton)throw new InvalidOperationException("Building navigation not found");
   while(nav.enterButton.onClick.GetPersistentEventCount()>0)UnityEventTools.RemovePersistentListener(nav.enterButton.onClick,0);
   while(nav.backButton.onClick.GetPersistentEventCount()>0)UnityEventTools.RemovePersistentListener(nav.backButton.onClick,0);
   UnityEventTools.AddPersistentListener(nav.enterButton.onClick,nav.editor.EnterSelectedScope);
   UnityEventTools.AddPersistentListener(nav.backButton.onClick,nav.editor.ExitScope);
   var text=nav.backButton.GetComponentInChildren<Text>();if(text)text.text="‹ 返回上一级";
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }
  static void ConfigureLevelSelector(BuildingNavigation nav) {
   var levels = nav.levelButtons.transform;
   foreach (var name in new[] { "Outdoor", "Floor", "Roof" }) { var previous = levels.Find(name); if (previous) UnityEngine.Object.DestroyImmediate(previous.gameObject); }
   var selector = levels.Find("Current Level");
   if (!selector) selector = Button(levels,"Current Level",Vector2.zero,new Vector2(244,31),"当前：一层   ↻ 点击切换",nav.editor.NextLevel).transform;
   nav.levelLabel = selector.GetComponentInChildren<Text>(true);
  }
  static void ConfigureOriginalOwners() {
   var layout = PrefabUtility.LoadPrefabContents(LayoutPath);
   try {
    var items = layout.GetComponentsInChildren<BuildingItem>(true);
    var houses = items.Where(i => i.initiallyInLayout && i.kind == "house").ToArray();
    if (houses.Length != 6) throw new InvalidOperationException("Expected six original houses");
    foreach (var item in items.Where(i => i.initiallyInLayout && i.kind != "house")) {
     var house = houses.OrderBy(h => { var d = h.transform.position - item.transform.position; return d.x*d.x + d.z*d.z; }).First();
     item.ownerId = house.id;
     item.level = item.kind == "chair" || item.kind == "umbrella" ? BuildingLevel.Outdoor : BuildingLevel.Floor;
    }
    PrefabUtility.SaveAsPrefabAsset(layout, LayoutPath);
   } finally { PrefabUtility.UnloadPrefabContents(layout); }
  }
  static void ConfigurePanel(BuildingEditor editor) {
   var inspector = editor.panel.transform.Find("Inspector");
   if (inspector && !inspector.Find("Focus")) Button(inspector,"Focus",new Vector2(10,-351),new Vector2(217,39),"定位所选物品",editor.FocusSelected);
   if (editor.panel.transform.Find("Building Navigation")) return;
   var pane = Box(editor.panel.transform,"Building Navigation",new Vector2(0,1),new Vector2(258,-95),new Vector2(260,401),Cream);
   var nav = pane.AddComponent<BuildingNavigation>(); nav.editor = editor;
   nav.title = Label(Box(pane.transform,"Path",new Vector2(0,1),new Vector2(8,-8),new Vector2(244,35),Color.clear).transform,"岛屿",14,Dark);
   nav.enterButton = Button(pane.transform,"Enter",new Vector2(8,-46),new Vector2(244,34),"进入选中层级",editor.EnterSelectedScope);
   nav.backButton = Button(pane.transform,"Back",new Vector2(8,-46),new Vector2(244,34),"‹ 返回上一级",editor.ExitScope);
   var levels = new GameObject("Levels",typeof(RectTransform)); levels.transform.SetParent(pane.transform,false);
   var lr = (RectTransform)levels.transform; lr.anchorMin=lr.anchorMax=lr.pivot=new Vector2(0,1); lr.anchoredPosition=new Vector2(8,-88); lr.sizeDelta=new Vector2(244,31); nav.levelButtons=levels;
   ConfigureLevelSelector(nav);
   nav.rows = new Button[7];
   for (int i=0;i<nav.rows.Length;i++) nav.rows[i] = Button(pane.transform,"Row " + i,new Vector2(8,-125-i*32),new Vector2(244,29),"",null);
   Button(pane.transform,"Previous",new Vector2(8,-358),new Vector2(65,30),"上一页",nav.PreviousPage);
   nav.pageLabel=Label(Box(pane.transform,"Page",new Vector2(0,1),new Vector2(79,-358),new Vector2(86,30),Color.clear).transform,"",13,Dark);
   Button(pane.transform,"Next",new Vector2(173,-358),new Vector2(79,30),"下一页",nav.NextPage);
  }
  static GameObject Box(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size,Color color) {
   var g=new GameObject(name,typeof(RectTransform),typeof(Image)); g.transform.SetParent(parent,false); var r=(RectTransform)g.transform; r.anchorMin=r.anchorMax=r.pivot=anchor; r.anchoredPosition=position; r.sizeDelta=size; g.GetComponent<Image>().color=color; return g;
  }
  static Text Label(Transform parent,string value,int size,Color color) {
   var g=new GameObject("Text",typeof(RectTransform),typeof(Text)); g.transform.SetParent(parent,false); var r=(RectTransform)g.transform; r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=new Vector2(5,2); r.offsetMax=new Vector2(-5,-2);
   var t=g.GetComponent<Text>(); t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.text=value; t.fontSize=size; t.color=color; t.alignment=TextAnchor.MiddleCenter; t.raycastTarget=false; return t;
  }
  static Button Button(Transform parent,string name,Vector2 position,Vector2 size,string value,UnityAction action) {
   var g=Box(parent,name,new Vector2(0,1),position,size,Teal); Label(g.transform,value,14,Color.white); var b=g.AddComponent<Button>(); b.targetGraphic=g.GetComponent<Image>(); if(action!=null) UnityEventTools.AddPersistentListener(b.onClick,action); return b;
  }
 }
}
