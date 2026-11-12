using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation.Editor {
 public static class CreateIslandNavigation {
  const string Root = "Assets/IslandNavigation/";
  static readonly Color Sea = new Color(.055f, .27f, .35f);
  static readonly Color Sand = new Color(.94f, .91f, .83f);
  static readonly Color Teal = new Color(.12f, .48f, .51f);
  static readonly Color Ink = new Color(.10f, .22f, .24f);

  [MenuItem("Tools/Coral Bay/Create Island Navigation Scene")]
  public static void Build() {
   string prefabPath = Root + "Art/IslandEnvironment.prefab";
   if (!AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)) {
    var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Resort/Environment.prefab");
    if (!source) { Debug.LogError("Environment prefab missing"); return; }
    var copy = Object.Instantiate(source);
    copy.name = "IslandEnvironment";
    foreach (var component in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (component) Object.DestroyImmediate(component);
    PrefabUtility.SaveAsPrefabAsset(copy, prefabPath);
    Object.DestroyImmediate(copy);
   }
   var terrain = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
   string[] names = { "蓝湾度假岛", "月牙礁岛", "珊瑚沙洲" };
   string[] desc = { "属于你的第一座海岛。", "拥有宁静海湾的热带岛屿。", "适合展开新设计的海岛。" };
   int[] prices = { 0, 850000, 1150000 };
   var definitions = new IslandDefinition[names.Length];
   for (int i = 0; i < names.Length; i++) {
    string path = Root + "Data/Island" + (i + 1) + ".asset";
    var definition = AssetDatabase.LoadAssetAtPath<IslandDefinition>(path);
    if (!definition) { definition = ScriptableObject.CreateInstance<IslandDefinition>(); AssetDatabase.CreateAsset(definition, path); }
    definition.id = "island-" + (i + 1); definition.displayName = names[i]; definition.description = desc[i]; definition.purchasePrice = prices[i]; definition.terrainDescription = "热带海岛（占位）"; definition.terrainPrefab = terrain;
    EditorUtility.SetDirty(definition); definitions[i] = definition;
   }
   var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
   var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
   SceneManager.MoveGameObjectToScene(cameraObject, scene);
   cameraObject.tag = "MainCamera";
   cameraObject.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
   cameraObject.GetComponent<Camera>().backgroundColor = Sea;
   var root = new GameObject("Island Navigation", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(IslandNavigationController));
   SceneManager.MoveGameObjectToScene(root, scene);
   var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
   var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1440, 900); scaler.matchWidthOrHeight = .5f;
   var controller = root.GetComponent<IslandNavigationController>(); controller.definitions = definitions;
   var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); SceneManager.MoveGameObjectToScene(events, scene);
   var main = Panel(root.transform, "Main Menu", 0, 0, 1440, 900, Sea); controller.mainPage = main;
   Label(main.transform, "CORAL BAY", 115, 115, 500, 60, 28, Color.white);
   Label(main.transform, "珊瑚湾", 115, 185, 500, 90, 64, Color.white);
   Label(main.transform, "设计属于你的海岛度假体验", 120, 290, 550, 45, 23, Color.white);
   Button(main.transform, "继续游戏", 120, 405, 300, 58, Teal, controller.ShowMap);
   Button(main.transform, "新游戏", 120, 480, 300, 58, Teal, controller.NewGame);
   Label(main.transform, "岛屿管理原型", 120, 565, 300, 40, 18, Color.white);
   Panel(main.transform, "Artwork Placeholder", 780, 140, 520, 610, new Color(.22f,.52f,.57f));

   var map = Panel(root.transform, "Island Map", 0, 0, 1440, 900, Sea); controller.mapPage = map;
   Label(map.transform, "岛屿地图", 55, 35, 400, 55, 34, Color.white);
   Button(map.transform, "返回主菜单", 55, 100, 155, 46, Teal, controller.ShowMain);
   controller.fundsLabel = Label(map.transform, "资金", 1000, 40, 370, 45, 22, Color.white);
   int[] xs = { 140, 430, 230 }; int[] ys = { 260, 190, 530 };
   controller.islandLabels = new Text[3];
   for (int i = 0; i < 3; i++) {
    var b = Button(map.transform, names[i], xs[i], ys[i], 235, 150, new Color(.22f,.55f,.52f), null);
    UnityEventTools.AddIntPersistentListener(b.onClick, controller.SelectIsland, i);
    controller.islandLabels[i] = b.GetComponentInChildren<Text>();
   }
   var detail = Panel(map.transform, "Selected Island", 920, 140, 440, 650, Sand);
   Panel(detail.transform, "Island Image Placeholder", 25, 25, 390, 150, new Color(.52f,.72f,.69f));
   controller.mapDetails = Label(detail.transform, "岛屿信息", 30, 195, 380, 290, 22, Ink);
   controller.message = Label(detail.transform, "", 30, 470, 380, 35, 17, Ink);
   controller.purchaseButton = Button(detail.transform, "购买岛屿", 30, 530, 375, 56, Teal, controller.Purchase);
   controller.overviewButton = Button(detail.transform, "管理岛屿", 30, 530, 375, 56, Teal, controller.ShowOverview);

   var overview = Panel(root.transform, "Island Overview", 0, 0, 1440, 900, new Color(.89f,.88f,.83f)); controller.overviewPage = overview;
   Button(overview.transform, "返回岛屿地图", 50, 35, 210, 48, Teal, controller.ShowMap);
   controller.overviewTitle = Label(overview.transform, "岛屿总览", 300, 34, 690, 55, 34, Ink);
   var card = Panel(overview.transform, "Island Image Placeholder", 60, 120, 600, 340, new Color(.48f,.68f,.65f));
   Label(card.transform, "岛屿预览", 220, 145, 200, 45, 24, Color.white);
   controller.overviewDetails = Label(overview.transform, "岛屿信息", 75, 490, 570, 300, 22, Ink);
   var management = Panel(overview.transform, "Island Management", 710, 120, 650, 650, Sand);
   Label(management.transform, "岛屿管理", 35, 25, 570, 50, 30, Ink);
   Label(management.transform, "岛屿名称", 35, 95, 180, 35, 20, Ink);
   var fieldObject = Panel(management.transform, "Rename Input", 35, 132, 390, 48, Color.white);
   var input = fieldObject.AddComponent<InputField>(); var inputText = Label(fieldObject.transform, "", 8, 4, 370, 40, 18, Ink); input.textComponent = inputText;
   var placeholder = Label(fieldObject.transform, "输入新名称", 8, 4, 370, 40, 18, Color.gray); input.placeholder = placeholder;
   UnityEventTools.AddPersistentListener(input.onEndEdit, controller.Rename);
   controller.planLabel = Label(management.transform, "当前方案", 35, 230, 550, 50, 23, Ink);
   Button(management.transform, "切换方案", 35, 300, 240, 55, Teal, controller.NextPlan);
   Button(management.transform, "新建方案", 300, 300, 240, 55, Teal, controller.AddPlan);
   Label(management.transform, "经营数据与岛屿设计内容将在后续接入。", 35, 410, 560, 80, 19, Ink);
   main.SetActive(true); map.SetActive(false); overview.SetActive(false);
   EditorSceneManager.MarkSceneDirty(scene);
   EditorSceneManager.SaveScene(scene, Root + "Scenes/IslandNavigation.unity");
   EditorSceneManager.CloseScene(scene, true);
   AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
   Debug.Log("Created independent island navigation scene");
  }
  static GameObject Panel(Transform parent, string name, float x, float y, float w, float h, Color color) {
   var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
   var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
   go.GetComponent<Image>().color = color; return go;
  }
  static Text Label(Transform parent, string value, float x, float y, float w, float h, int size, Color color) {
   var go = new GameObject("Text", typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
   var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
   var label = go.GetComponent<Text>(); label.text = value; label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = size; label.color = color; label.supportRichText = false; label.raycastTarget = false; return label;
  }
  static Button Button(Transform parent, string text, float x, float y, float w, float h, Color color, UnityEngine.Events.UnityAction action) {
   var go = Panel(parent, text, x, y, w, h, color); var button = go.AddComponent<Button>(); button.targetGraphic = go.GetComponent<Image>();
   var label = Label(go.transform, text, 8, 5, w-16, h-10, 20, Color.white); label.alignment = TextAnchor.MiddleCenter;
   if (action != null) UnityEventTools.AddPersistentListener(button.onClick, action); return button;
  }
 }
}
