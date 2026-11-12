using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation.Editor {
 public static class SetupIslandHierarchy {
  const string LayoutPath = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  [MenuItem("Tools/Coral Bay/Setup Island Hierarchy")]
  public static void Setup() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView) { Debug.LogError("Island view missing"); return; }
   if (controller.islandView.hierarchyUI) { Debug.LogError("Hierarchy UI already configured"); return; }
   ConfigureLayout();
   ConfigureUI(controller.islandView);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
  }
  static void ConfigureLayout() {
   var root = PrefabUtility.LoadPrefabContents(LayoutPath);
   try {
    var hierarchy = root.GetComponent<IslandHierarchy>();
    if (hierarchy) throw new InvalidOperationException("Hierarchy is already configured on the layout prefab");
    hierarchy = root.AddComponent<IslandHierarchy>();
    var serialized = new SerializedObject(hierarchy); var nodes = serialized.FindProperty("nodes");
    Add(nodes, "water-villas", "", "水屋区", IslandNodeType.Region, null);
    Add(nodes, "villa-group", "water-villas", "水屋组", IslandNodeType.Group, null);
    var houses = new List<Transform>(); var furnishings = new List<Transform>();
    foreach (Transform child in root.transform) {
     if (child.name == "水上别墅") houses.Add(child);
     if (child.name == "日光躺椅" || child.name == "遮阳伞") furnishings.Add(child);
    }
    houses.Sort((a, b) => { int z = b.position.z.CompareTo(a.position.z); return z != 0 ? z : a.position.x.CompareTo(b.position.x); });
    for (int i = 0; i < houses.Count; i++) {
     var house = houses[i]; string id = "house-" + (i + 1).ToString("D2");
     Add(nodes, id, "villa-group", "水屋 " + (i + 1).ToString("D2"), IslandNodeType.House, house, 100);
     Add(nodes, id + "-outside", id, "室外", IslandNodeType.HouseLevel, house, 0, HouseLevelType.Outdoor);
     Add(nodes, id + "-floor-1", id, "一层", IslandNodeType.HouseLevel, house, 0, HouseLevelType.Floor, 1);
     Add(nodes, id + "-roof", id, "屋顶", IslandNodeType.HouseLevel, house, 0, HouseLevelType.Roof);
     var assigned = furnishings.Where(item => houses.OrderBy(candidate => (candidate.position - item.position).sqrMagnitude).First() == house)
      .OrderBy(item => item.name).ThenBy(item => item.position.x).ThenBy(item => item.position.z).ToArray();
     for (int j = 0; j < assigned.Length; j++) Add(nodes, id + "-outdoor-item-" + (j + 1).ToString("D2"), id + "-outside", assigned[j].name, IslandNodeType.Item, assigned[j]);
    }
    if (houses.Count != 6 || furnishings.Count != 18) throw new InvalidOperationException("Expected six houses and eighteen outdoor items");
    serialized.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(root, LayoutPath);
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
  static void Add(SerializedProperty list, string id, string parent, string name, IslandNodeType type, Transform sceneObject, int income = 0, HouseLevelType level = HouseLevelType.Floor, int floor = 1) {
   int index = list.arraySize; list.InsertArrayElementAtIndex(index); var node = list.GetArrayElementAtIndex(index);
   node.FindPropertyRelative("id").stringValue = id; node.FindPropertyRelative("parentId").stringValue = parent;
   node.FindPropertyRelative("displayName").stringValue = name; node.FindPropertyRelative("type").enumValueIndex = (int)type;
   node.FindPropertyRelative("sceneObject").objectReferenceValue = sceneObject; node.FindPropertyRelative("incomePerMinute").intValue = income;
   node.FindPropertyRelative("levelType").enumValueIndex = (int)level; node.FindPropertyRelative("floorNumber").intValue = floor;
  }
  static void ConfigureUI(IslandView view) {
   var host = view.gameObject.AddComponent<IslandHierarchyUI>(); view.hierarchyUI = host;
   var launch = Box(view.page.transform, "Hierarchy Button", new Vector2(0, 1), new Vector2(20, -185), new Vector2(170, 44), new Color(.08f,.32f,.35f,.95f));
   TextLabel(launch.transform, "层级", 18, TextAnchor.MiddleCenter); var launchButton = launch.AddComponent<Button>(); launchButton.targetGraphic = launch.GetComponent<Image>(); UnityEventTools.AddPersistentListener(launchButton.onClick, host.Toggle);
   var panel = Box(view.page.transform, "Hierarchy Panel", new Vector2(0, 1), new Vector2(20, -240), new Vector2(430, 580), new Color(.91f,.90f,.85f,.98f)); host.panel = panel;
   var title = Box(panel.transform, "Title", new Vector2(0, 1), new Vector2(12, -10), new Vector2(325, 34), Color.clear); TextLabel(title.transform, "方案层级", 20, TextAnchor.MiddleLeft, new Color(.1f,.23f,.25f));
   var close = Box(panel.transform, "Close", new Vector2(1, 1), new Vector2(-10, -8), new Vector2(65, 35), new Color(.12f,.48f,.51f)); TextLabel(close.transform, "关闭", 15, TextAnchor.MiddleCenter); var closeButton = close.AddComponent<Button>(); closeButton.targetGraphic = close.GetComponent<Image>(); UnityEventTools.AddPersistentListener(closeButton.onClick, host.Hide);
   var statusBox = Box(panel.transform, "Status", new Vector2(0, 1), new Vector2(12, -47), new Vector2(400, 27), Color.clear); host.status = TextLabel(statusBox.transform, "", 14, TextAnchor.MiddleLeft, new Color(.1f,.23f,.25f));
   var viewport = Box(panel.transform, "Viewport", new Vector2(0, 1), new Vector2(12, -78), new Vector2(406, 320), new Color(.97f,.96f,.92f)); viewport.AddComponent<RectMask2D>();
   var content = new GameObject("Content", typeof(RectTransform)); content.transform.SetParent(viewport.transform, false); host.content = (RectTransform)content.transform;
   host.content.anchorMin = new Vector2(0,1); host.content.anchorMax = new Vector2(1,1); host.content.pivot = new Vector2(0,1); host.content.anchoredPosition = Vector2.zero; host.content.sizeDelta = new Vector2(0,1);
   var scroll = viewport.AddComponent<ScrollRect>(); scroll.viewport = (RectTransform)viewport.transform; scroll.content = host.content; scroll.horizontal = false; scroll.scrollSensitivity = 24; scroll.movementType = ScrollRect.MovementType.Clamped;
   var row = Box(panel.transform, "Row Template", new Vector2(0,1), Vector2.zero, new Vector2(400,33), new Color(.79f,.85f,.82f)); TextLabel(row.transform, "节点", 14, TextAnchor.MiddleLeft, new Color(.1f,.23f,.25f)); host.rowTemplate = row.AddComponent<Button>(); host.rowTemplate.targetGraphic = row.GetComponent<Image>(); row.SetActive(false);
   var house = Box(panel.transform, "House Details", new Vector2(0,1), new Vector2(12,-407), new Vector2(406,160), new Color(.83f,.89f,.85f)); host.houseDetails = house;
   var hn = Box(house.transform,"House Name",new Vector2(0,1),new Vector2(8,-8),new Vector2(390,28),Color.clear); host.houseName = TextLabel(hn.transform,"",18,TextAnchor.MiddleLeft,new Color(.1f,.23f,.25f));
   var hi = Box(house.transform,"House Income",new Vector2(0,1),new Vector2(8,-41),new Vector2(390,25),Color.clear); host.houseIncome = TextLabel(hi.transform,"",15,TextAnchor.MiddleLeft,new Color(.1f,.23f,.25f));
   var hf = Box(house.transform,"House Levels",new Vector2(0,1),new Vector2(8,-70),new Vector2(390,84),Color.clear); host.houseFloors = TextLabel(hf.transform,"",14,TextAnchor.UpperLeft,new Color(.1f,.23f,.25f));
   var general = Box(panel.transform, "Object Details", new Vector2(0,1), new Vector2(12,-407), new Vector2(406,160), new Color(.92f,.91f,.85f)); host.generalDetails = general; host.generalText = TextLabel(general.transform,"",15,TextAnchor.UpperLeft,new Color(.1f,.23f,.25f));
   panel.SetActive(false); house.SetActive(false); general.SetActive(false);
  }
  static GameObject Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color) {
   var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
   var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor; rect.anchoredPosition = position; rect.sizeDelta = size; go.GetComponent<Image>().color = color; return go;
  }
  static Text TextLabel(Transform parent, string value, int size, TextAnchor align, Color? color = null) {
   var go = new GameObject("Text",typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false);
   var rect = (RectTransform)go.transform; rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=new Vector2(6,3); rect.offsetMax=new Vector2(-6,-3);
   var text=go.GetComponent<Text>(); text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.text=value; text.fontSize=size; text.color=color??Color.white; text.alignment=align; text.raycastTarget=false; return text;
  }
 }
}
