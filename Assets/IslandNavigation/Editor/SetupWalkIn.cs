using CoralBay.WalkIn;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation.Editor {
 public static class SetupWalkIn {
  const string LayoutPath = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  [MenuItem("Tools/Coral Bay/Setup Walk In")]
  public static void Setup() {
   var scene = SceneManager.GetSceneByPath("Assets/IslandNavigation/Scenes/IslandNavigation.unity");
   if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) { Debug.LogError("Open and save IslandNavigation before setup"); return; }
   IslandNavigationController controller = null;
   foreach (var root in scene.GetRootGameObjects()) { controller = root.GetComponent<IslandNavigationController>(); if (controller) break; }
   if (!controller || !controller.islandView) { Debug.LogError("Island view missing"); return; }
   var view = controller.islandView;
   if (view.walkInPlayer) { Debug.LogError("Walk In already configured"); return; }
   var prefab = PrefabUtility.LoadPrefabContents(LayoutPath);
   try {
    var spawn = prefab.transform.Find("WalkIn Spawn");
    if (!spawn) { spawn = new GameObject("WalkIn Spawn").transform; spawn.SetParent(prefab.transform, false); spawn.localPosition = new Vector3(0, 1.6f, 15); spawn.localRotation = Quaternion.Euler(0, 180, 0); }
    foreach (Transform child in prefab.transform) {
     if (child.name != "WalkIn Slide Path") continue;
     var slide = child.GetComponent<WalkInSlide>(); if (!slide) slide = child.gameObject.AddComponent<WalkInSlide>();
     var points = new Transform[child.childCount]; for (int i = 0; i < points.Length; i++) points[i] = child.GetChild(i);
     slide.points = points;
     var trigger = child.GetComponent<SphereCollider>(); if (!trigger) trigger = child.gameObject.AddComponent<SphereCollider>();
     trigger.isTrigger = true; trigger.radius = 2.5f; trigger.center = child.InverseTransformPoint(points[0].position);
    }
    PrefabUtility.SaveAsPrefabAsset(prefab, LayoutPath);
   } finally { PrefabUtility.UnloadPrefabContents(prefab); }
   var definition = AssetDatabase.LoadAssetAtPath<IslandDefinition>("Assets/IslandNavigation/Data/Island2.asset");
   definition.layoutPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LayoutPath); EditorUtility.SetDirty(definition);
   var player = new GameObject("WalkIn Player", typeof(CharacterController), typeof(WalkInPlayer)); SceneManager.MoveGameObjectToScene(player, scene);
   var capsule = player.GetComponent<CharacterController>(); capsule.height = 1.8f; capsule.radius = .3f; capsule.center = new Vector3(0, .9f, 0);
   var cameraObject = new GameObject("WalkIn Camera", typeof(Camera), typeof(AudioListener)); cameraObject.transform.SetParent(player.transform, false); cameraObject.transform.localPosition = new Vector3(0, 1.65f, 0);
   var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.depth = 3; camera.farClipPlane = 3000; cameraObject.GetComponent<AudioListener>().enabled = false;
   var walk = player.GetComponent<WalkInPlayer>(); walk.playerCamera = camera; view.walkInPlayer = walk;
   var walkButtonObject = view.page.transform.Find("Walk In Placeholder").gameObject;
   var button = walkButtonObject.AddComponent<Button>(); button.targetGraphic = walkButtonObject.GetComponent<Image>(); UnityEventTools.AddPersistentListener(button.onClick, view.BeginWalkIn); view.walkInButton = button;
   var hud = new GameObject("WalkIn HUD", typeof(RectTransform)); hud.transform.SetParent(controller.transform, false);
   var rect = (RectTransform)hud.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
   var banner = new GameObject("Instructions", typeof(RectTransform), typeof(Image)); banner.transform.SetParent(hud.transform, false);
   var bannerRect = (RectTransform)banner.transform; bannerRect.anchorMin = bannerRect.anchorMax = new Vector2(0, 1); bannerRect.pivot = new Vector2(0, 1); bannerRect.anchoredPosition = new Vector2(20, -20); bannerRect.sizeDelta = new Vector2(420, 66);
   banner.GetComponent<Image>().color = new Color(.08f, .32f, .35f, .85f); banner.GetComponent<Image>().raycastTarget = false;
   var labelObject = new GameObject("Text", typeof(RectTransform), typeof(Text)); labelObject.transform.SetParent(banner.transform, false);
   var labelRect = (RectTransform)labelObject.transform; labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one; labelRect.offsetMin = new Vector2(10, 4); labelRect.offsetMax = new Vector2(-10, -4);
   var label = labelObject.GetComponent<Text>(); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = 17; label.color = Color.white; label.text = "WASD 移动  ·  鼠标观察  ·  空格跳跃\n滑梯附近按 E 体验  ·  Esc 返回岛屿"; label.raycastTarget = false;
   view.walkInPage = hud; hud.SetActive(false);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
  }
 }
}
