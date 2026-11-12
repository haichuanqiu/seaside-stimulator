using System;
using System.Collections.Generic;
using System.Linq;
using CoralBay.Building;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Building.Editor {
 public static class SetupBuildingEditor {
  const string Layout = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  const string Folder = "Assets/IslandNavigation/IslandBuilding/Prefabs/";
  static readonly Color Dark = new Color(.05f,.25f,.28f,.96f);
  static readonly Color Teal = new Color(.1f,.48f,.5f,1);
  static readonly Color Cream = new Color(.95f,.93f,.86f,.97f);

  [MenuItem("Tools/Coral Bay/Setup Building Editor")]
  public static void Setup() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || controller.islandView.buildingEditor) { Debug.LogError("Island view unavailable or editor already installed"); return; }
   PrepareAssets();
   ConfigureUI(controller.islandView);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
  }
  static void PrepareAssets() {
   var root = PrefabUtility.LoadPrefabContents(Layout);
   try {
    var children = root.GetComponentsInChildren<Transform>(true).Where(t => t.parent == root.transform).ToArray();
    string[] names = { "日光躺椅", "遮阳伞", "室内绿植", "双人床" };
    string[] keys = { "chair", "umbrella", "plant", "bed" };
    for (int kind = 0; kind < names.Length; kind++) {
     var candidates = children.Where(t => t.name == names[kind]).OrderBy(t => t.position.x).ThenBy(t => t.position.z).ToArray();
     if (candidates.Length == 0) throw new InvalidOperationException("Missing furniture " + names[kind]);
     string path = Folder + keys[kind] + ".prefab";
     if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) {
      var copy = UnityEngine.Object.Instantiate(candidates[0].gameObject); copy.name = names[kind];
      copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); StripComponents(copy);
      var entry = copy.AddComponent<BuildingItem>(); entry.kind = keys[kind];
      PrefabUtility.SaveAsPrefabAsset(copy, path); UnityEngine.Object.DestroyImmediate(copy);
     }
     for (int i = 0; i < candidates.Length; i++) {
      var item = candidates[i].GetComponent<BuildingItem>(); if (!item) item = candidates[i].gameObject.AddComponent<BuildingItem>();
      item.id = "original-" + keys[kind] + "-" + (i + 1).ToString("D3"); item.kind = keys[kind]; item.initiallyInLayout = true;
     }
    }
    foreach (var roof in children.Where(t => t.name == "圆锥屋顶")) if (!roof.GetComponent<BuildingRoof>()) roof.gameObject.AddComponent<BuildingRoof>();
    foreach (var roof in root.GetComponentsInChildren<Transform>(true)) if (roof.name == "Module roof" && !roof.GetComponent<BuildingRoof>()) roof.gameObject.AddComponent<BuildingRoof>();
    foreach (var wall in root.GetComponentsInChildren<Transform>(true)) if (wall.name == "Wall panel" && !wall.GetComponent<BuildingWall>()) wall.gameObject.AddComponent<BuildingWall>();
    string housePath = Folder + "house.prefab";
    if (!AssetDatabase.LoadAssetAtPath<GameObject>(housePath)) {
     var sourceHouse = children.First(t => t.name == "水上别墅");
     var roof = children.Where(t => t.name == "圆锥屋顶").OrderBy(t => (t.position - sourceHouse.position).sqrMagnitude).First();
     var deck = children.Where(t => t.name == "海上平台").OrderBy(t => (t.position - sourceHouse.position).sqrMagnitude).First();
     var house = new GameObject("海景水屋"); house.transform.position = sourceHouse.position;
     foreach (var original in new[] { sourceHouse, roof, deck }) {
      var copy = UnityEngine.Object.Instantiate(original.gameObject); copy.name = original.name; copy.transform.SetParent(house.transform, true); StripComponents(copy);
      if (original == roof && !copy.GetComponent<BuildingRoof>()) copy.AddComponent<BuildingRoof>();
     }
     house.transform.position = Vector3.zero;
     var item = house.AddComponent<BuildingItem>(); item.kind = "house";
     PrefabUtility.SaveAsPrefabAsset(house, housePath); UnityEngine.Object.DestroyImmediate(house);
    }
    PrefabUtility.SaveAsPrefabAsset(root, Layout);
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
  [MenuItem("Tools/Coral Bay/Configure Building Ceiling")]
  public static void ConfigureCeiling() {
   foreach (var path in new[] { Layout, Folder + "house.prefab" }) {
    var root = PrefabUtility.LoadPrefabContents(path);
    try {
     foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
      if (t.name == "Module roof" && !t.GetComponent<BuildingRoof>()) t.gameObject.AddComponent<BuildingRoof>();
      if (t.name == "Wall panel" && !t.GetComponent<BuildingWall>()) t.gameObject.AddComponent<BuildingWall>();
     }
     PrefabUtility.SaveAsPrefabAsset(root, path);
    } finally { PrefabUtility.UnloadPrefabContents(root); }
   }
   AssetDatabase.SaveAssets();
  }
  [MenuItem("Tools/Coral Bay/Add Building Wall Toggle")]
  public static void AddWallToggle() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || !controller.islandView.buildingEditor) { Debug.LogError("Building editor not configured"); return; }
   var host = controller.islandView.buildingEditor;
   if (!host.panel.transform.Find("Wall Toggle")) {
    var toggle = Box(host.panel.transform,"Wall Toggle",new Vector2(1,1),new Vector2(-185,-14),new Vector2(140,46),Teal);
    Label(toggle.transform,"显示 / 隐藏墙",15,TextAnchor.MiddleCenter,Color.white); AddButton(toggle,host.ToggleWalls);
   }
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  [MenuItem("Tools/Coral Bay/Add Building Undo Controls")]
  public static void AddUndoControls() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || !controller.islandView.buildingEditor) { Debug.LogError("Building editor not configured"); return; }
   var host = controller.islandView.buildingEditor;
   AddUndoAndHeight(host);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  static void AddUndoAndHeight(BuildingEditor host) {
   if (!host.panel.transform.Find("Undo")) {
    var undo=Box(host.panel.transform,"Undo",new Vector2(1,1),new Vector2(-335,-14),new Vector2(130,46),Teal);
    Label(undo.transform,"撤销 Ctrl+Z",14,TextAnchor.MiddleCenter,Color.white); AddButton(undo,host.Undo);
   }
   var right = host.panel.transform.Find("Inspector");
   if (right && !right.Find("上移")) {
    var up=Box(right,"上移",new Vector2(0,1),new Vector2(10,-296),new Vector2(105,50),Teal);
    Label(up.transform,"上移",15,TextAnchor.MiddleCenter,Color.white); AddButton(up,host.MoveUp);
    var down=Box(right,"下移",new Vector2(0,1),new Vector2(122,-296),new Vector2(105,50),Teal);
    Label(down.transform,"下移",15,TextAnchor.MiddleCenter,Color.white); AddButton(down,host.MoveDown);
   }
  }
  [MenuItem("Tools/Coral Bay/Add Building Income Label")]
  public static void AddIncomeLabel() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || !controller.islandView.buildingEditor) { Debug.LogError("Building editor not configured"); return; }
   ConfigureIncomeLabel(controller.islandView.buildingEditor);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  static void ConfigureIncomeLabel(BuildingEditor host) {
   if (host.economyLabel) return;
   var holder=Box(host.panel.transform,"Income",new Vector2(1,1),new Vector2(-480,-14),new Vector2(270,46),Color.clear);
   host.economyLabel=Label(holder.transform,"",15,TextAnchor.MiddleRight,Color.white);
  }
  [MenuItem("Tools/Coral Bay/Add Building Position Handles")]
  public static void AddPositionHandles() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView || !controller.islandView.buildingEditor) { Debug.LogError("Building editor not configured"); return; }
   ConfigurePositionHandles(controller.islandView.buildingEditor);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  static void ConfigurePositionHandles(BuildingEditor host) {
   if (!host.positionHandles) host.positionHandles = host.gameObject.AddComponent<BuildingPositionHandles>();
   var oldSurface = host.panel.transform.Find("Position Handles");
   if (oldSurface) UnityEngine.Object.DestroyImmediate(oldSurface.gameObject);
  }
  static void StripComponents(GameObject root) {
   foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true)) {
    if (!component) continue;
    var ns = component.GetType().Namespace ?? "";
    if (ns == "CoralBay.WalkIn" || component is BuildingRoof || component is BuildingWall) continue;
    UnityEngine.Object.DestroyImmediate(component);
   }
  }
  static void ConfigureUI(IslandView view) {
   var host = view.gameObject.AddComponent<BuildingEditor>(); view.buildingEditor = host;
   string[] kinds = { "house", "chair", "umbrella", "plant", "bed" };
   string[] names = { "海景水屋", "日光躺椅", "遮阳伞", "室内绿植", "双人床" };
   host.catalog = new BuildingEditor.CatalogItem[kinds.Length];
   for (int i = 0; i < kinds.Length; i++) host.catalog[i] = new BuildingEditor.CatalogItem { kind = kinds[i], prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + kinds[i] + ".prefab") };
   var panel = new GameObject("Building Editor", typeof(RectTransform)); panel.transform.SetParent(view.transform, false);
   var panelRect = (RectTransform)panel.transform; panelRect.anchorMin = Vector2.zero; panelRect.anchorMax = Vector2.one; panelRect.offsetMin = panelRect.offsetMax = Vector2.zero; host.panel = panel;
   var header = Box(panel.transform, "Top Bar", new Vector2(0,1), new Vector2(0,0), new Vector2(1440,75), Dark);
   Label(header.transform, "珊瑚湾    /    建造模式", 23, TextAnchor.MiddleLeft, Color.white);
   var done = Box(panel.transform, "Done", new Vector2(1,1), new Vector2(-20,-14), new Vector2(150,46), Teal); Label(done.transform,"完成并保存",17,TextAnchor.MiddleCenter,Color.white); AddButton(done, host.Finish);
   var wallToggle = Box(panel.transform, "Wall Toggle", new Vector2(1,1), new Vector2(-185,-14), new Vector2(140,46), Teal); Label(wallToggle.transform,"显示 / 隐藏墙",15,TextAnchor.MiddleCenter,Color.white); AddButton(wallToggle,host.ToggleWalls);
   var left = Box(panel.transform, "Catalog", new Vector2(0,1), new Vector2(18,-95), new Vector2(230,400), Cream);
   var title = Box(left.transform,"Title",new Vector2(0,1),new Vector2(10,-8),new Vector2(210,38),Color.clear); Label(title.transform,"添加内容",20,TextAnchor.MiddleLeft,Dark);
   for (int i = 0; i < kinds.Length; i++) {
    var tile = Box(left.transform, kinds[i], new Vector2(0,1), new Vector2(12,-54-i*60), new Vector2(206,49), Teal);
    Label(tile.transform, names[i],17,TextAnchor.MiddleCenter,Color.white);
    var palette = tile.AddComponent<BuildingPaletteItem>(); palette.editor = host; palette.kind = kinds[i]; AddButton(tile, palette.Click);
   }
   var right = Box(panel.transform, "Inspector", new Vector2(1,1), new Vector2(-18,-95), new Vector2(245,400), Cream);
   var selected = Box(right.transform,"Selected",new Vector2(0,1),new Vector2(10,-12),new Vector2(225,55),Color.clear); host.selectionLabel = Label(selected.transform,"点击物品选择",17,TextAnchor.MiddleLeft,Dark);
   var title2 = Box(right.transform,"Actions",new Vector2(0,1),new Vector2(10,-72),new Vector2(225,32),Color.clear); Label(title2.transform,"选择物品后操作",16,TextAnchor.MiddleLeft,Dark);
   string[] actionNames = { "左转 15°", "右转 15°", "缩小", "放大", "复制", "删除" };
   UnityAction[] actions = { host.RotateLeft, host.RotateRight, host.ScaleDown, host.ScaleUp, host.DuplicateSelected, host.DeleteSelected };
   for (int i = 0; i < actionNames.Length; i++) { var tile=Box(right.transform,actionNames[i],new Vector2(0,1),new Vector2(10+(i%2)*112,-110-(i/2)*62),new Vector2(105,50),Teal); Label(tile.transform,actionNames[i],15,TextAnchor.MiddleCenter,Color.white); AddButton(tile,actions[i]); }
   var foot = Box(panel.transform,"Help",new Vector2(.5f,0),new Vector2(0,18),new Vector2(720,42),Dark); host.helpLabel=Label(foot.transform,"",15,TextAnchor.MiddleCenter,Color.white);
   AddUndoAndHeight(host);
   ConfigureIncomeLabel(host);
   ConfigurePositionHandles(host);
   var launch = view.page.transform.Find("建造 Placeholder");
   if (!launch) throw new InvalidOperationException("Building placeholder not found");
   var launchButton = launch.GetComponent<Button>(); if (!launchButton) launchButton = launch.gameObject.AddComponent<Button>();
   launchButton.targetGraphic = launch.GetComponent<Image>(); UnityEventTools.AddPersistentListener(launchButton.onClick, view.BeginBuilding);
   panel.SetActive(false);
  }
  static GameObject Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color) {
   var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
   var rect = (RectTransform)go.transform; rect.anchorMin=rect.anchorMax=anchor; rect.pivot=anchor; rect.anchoredPosition=position; rect.sizeDelta=size; go.GetComponent<Image>().color=color; return go;
  }
  static Text Label(Transform parent, string value, int size, TextAnchor alignment, Color color) {
   var go=new GameObject("Text",typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false);
   var rect=(RectTransform)go.transform; rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=new Vector2(8,3); rect.offsetMax=new Vector2(-8,-3);
   var text=go.GetComponent<Text>(); text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.text=value; text.fontSize=size; text.color=color; text.alignment=alignment; text.raycastTarget=false; return text;
  }
  static void AddButton(GameObject go, UnityAction action) { var button=go.AddComponent<Button>(); button.targetGraphic=go.GetComponent<Image>(); UnityEventTools.AddPersistentListener(button.onClick,action); }
 }
}
