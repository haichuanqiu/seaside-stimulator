using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation.Editor {
 public static class AddIslandView {
  [MenuItem("Tools/Coral Bay/Add Island View")]
  public static void Install() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("Open IslandNavigation scene first"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || controller.islandView) { Debug.LogError("Island controller missing or view already exists"); return; }

   var cameraObject = new GameObject("Island View Camera", typeof(Camera));
   SceneManager.MoveGameObjectToScene(cameraObject, scene);
   var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.depth = 1; camera.farClipPlane = 3000;
   camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.38f, .72f, .80f);
   var lightObject = new GameObject("Island View Sun", typeof(Light)); SceneManager.MoveGameObjectToScene(lightObject, scene);
   lightObject.transform.rotation = Quaternion.Euler(48, -35, 0);
   var light = lightObject.GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f; light.enabled = false;

   var page = new GameObject("Island 3D View", typeof(RectTransform)); page.transform.SetParent(controller.transform, false);
   var pageRect = (RectTransform)page.transform; pageRect.anchorMin = Vector2.zero; pageRect.anchorMax = Vector2.one; pageRect.offsetMin = pageRect.offsetMax = Vector2.zero;
   var view = controller.gameObject.AddComponent<IslandView>(); controller.islandView = view; view.page = page; view.islandCamera = camera; view.islandLight = light;
   AddAxisControls(view);
   var namePanel = Panel(page.transform, "Island Info", new Vector2(0, 1), new Vector2(20, -20), new Vector2(320, 95));
   view.islandLabel = Label(namePanel.transform, "海岛", 19, TextAnchor.MiddleLeft);
   var moneyPanel = Panel(page.transform, "Funds", new Vector2(1, 1), new Vector2(-20, -20), new Vector2(310, 58));
   view.moneyLabel = Label(moneyPanel.transform, "资金", 20, TextAnchor.MiddleCenter);
   var hint = Panel(page.transform, "Camera Controls", new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(300, 36));
   Label(hint.transform, "中键 / 右键拖动旋转  ·  滚轮缩放", 15, TextAnchor.MiddleCenter);
   string[] labels = { "建造", "队列  0", "灵感", "热门视频" };
   for (int i = 0; i < labels.Length; i++) {
    var card = Panel(page.transform, labels[i] + " Placeholder", new Vector2(0, 0), new Vector2(20 + i * 105, 25), new Vector2(94, 55));
    Label(card.transform, labels[i], 17, TextAnchor.MiddleCenter);
   }
   var walk = Panel(page.transform, "Walk In Placeholder", new Vector2(1, 0), new Vector2(-20, 25), new Vector2(135, 55));
   Label(walk.transform, "Walk In", 18, TextAnchor.MiddleCenter);
   var back = Panel(page.transform, "Return to Overview", new Vector2(0, 1), new Vector2(20, -125), new Vector2(170, 48));
   Label(back.transform, "返回岛屿总览", 17, TextAnchor.MiddleCenter);
   var backButton = back.AddComponent<Button>(); backButton.targetGraphic = back.GetComponent<Image>(); UnityEventTools.AddPersistentListener(backButton.onClick, controller.ShowOverview);
   var enter = Panel(controller.overviewPage.transform, "Enter Island", new Vector2(0, 1), new Vector2(745, -610), new Vector2(540, 58));
   Label(enter.transform, "进入 3D 岛屿", 20, TextAnchor.MiddleCenter);
   var enterButton = enter.AddComponent<Button>(); enterButton.targetGraphic = enter.GetComponent<Image>(); UnityEventTools.AddPersistentListener(enterButton.onClick, controller.EnterIsland);
   page.SetActive(false);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
  }
  [MenuItem("Tools/Coral Bay/Add Axis Controls")]
  public static void InstallAxisControls() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("Open IslandNavigation scene first"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView) { Debug.LogError("Island view missing"); return; }
   if (controller.islandView.page.transform.Find("Axis Controls")) return;
   AddAxisControls(controller.islandView);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
  }
  static void AddAxisControls(IslandView view) {
   var panel = Panel(view.page.transform, "Axis Controls", new Vector2(1, 1), new Vector2(-20, -92), new Vector2(220, 100));
   var title = new GameObject("View Status", typeof(RectTransform), typeof(Text)); title.transform.SetParent(panel.transform, false);
   var titleRect = (RectTransform)title.transform; titleRect.anchorMin = new Vector2(0, 1); titleRect.anchorMax = new Vector2(1, 1); titleRect.pivot = new Vector2(.5f, 1); titleRect.anchoredPosition = new Vector2(0, -5); titleRect.sizeDelta = new Vector2(0, 29);
   view.axisLabel = title.GetComponent<Text>(); view.axisLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); view.axisLabel.text = "自由视角"; view.axisLabel.fontSize = 16; view.axisLabel.color = Color.white; view.axisLabel.alignment = TextAnchor.MiddleCenter; view.axisLabel.raycastTarget = false;
   string[] names = { "X", "Y", "Z" };
   UnityAction[] actions = { view.SelectX, view.SelectY, view.SelectZ };
   for (int i = 0; i < names.Length; i++) {
    var item = Panel(panel.transform, names[i], new Vector2(0, 1), new Vector2(8 + i * 70, -38), new Vector2(62, 52));
    item.GetComponent<Image>().color = new Color(.18f, .52f, .53f, 1);
    Label(item.transform, names[i], 20, TextAnchor.MiddleCenter);
    var button = item.AddComponent<Button>(); button.targetGraphic = item.GetComponent<Image>(); UnityEventTools.AddPersistentListener(button.onClick, actions[i]);
   }
  }
  static GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size) {
   var obj = new GameObject(name, typeof(RectTransform), typeof(Image)); obj.transform.SetParent(parent, false);
   var rect = (RectTransform)obj.transform; rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor; rect.anchoredPosition = position; rect.sizeDelta = size;
   obj.GetComponent<Image>().color = new Color(.08f, .32f, .35f, .94f); return obj;
  }
  static Text Label(Transform parent, string content, int size, TextAnchor alignment) {
   var obj = new GameObject("Text", typeof(RectTransform), typeof(Text)); obj.transform.SetParent(parent, false);
   var rect = (RectTransform)obj.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = new Vector2(10, 3); rect.offsetMax = new Vector2(-10, -3);
   var text = obj.GetComponent<Text>(); text.text = content; text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = size; text.color = Color.white; text.alignment = alignment; text.raycastTarget = false; return text;
  }
 }
}
