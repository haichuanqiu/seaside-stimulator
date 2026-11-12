using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CoralBay.WalkIn;
using UnityEngine.Rendering.Universal;
using CoralBay.Building;
using System.Collections.Generic;
using System;
using UnityEngine.Events;

namespace CoralBay.IslandNavigation {
 public sealed class IslandView : MonoBehaviour {
  [Serializable] public sealed class InspirationScopeEvent : UnityEvent<string,string,int> {}
  public InspirationScopeEvent inspirationOpened = new InspirationScopeEvent();
  public UnityEvent inspirationClosed = new UnityEvent();
  public GameObject page;
  public Camera islandCamera;
  public Light islandLight;
  public Text islandLabel;
  public Text moneyLabel;
  public Text axisLabel;
  public WalkInPlayer walkInPlayer;
  public GameObject walkInPage;
  public Button walkInButton;
  public IslandHierarchyUI hierarchyUI;
  public BuildingEditor buildingEditor;
  GameObject terrain;
  GameObject layout;
  Vector3 target;
  float yaw = -35f;
  float pitch = 40f;
  float distance = 170f;
  bool rotating;
  int axis;
  int axisSign = 1;
  int currentFunds;
  readonly WalkInFloatingSession floatingSession=new WalkInFloatingSession();
  void Awake() {
   if (walkInPlayer) {
    walkInPlayer.Exited += EndWalkIn;
    ConfigureCamera(walkInPlayer.playerCamera, 72, .12f);
   }
   ConfigureCamera(islandCamera, 48, .3f);
   if (buildingEditor) { buildingEditor.Finished += EndBuilding; buildingEditor.Changed += RefreshBuildingIncome; buildingEditor.FocusRequested += FocusBuilding; }
   if (walkInPage) {
    var instructions = walkInPage.GetComponentInChildren<Text>(true);
    if (instructions) instructions.text = "WASD 行走  ·  Shift 跑步  ·  鼠标观察\n空格 跳跃 / 上浮  ·  Ctrl 下潜  ·  F 滑梯  ·  Esc 返回";
   }
  }
  static void ConfigureCamera(Camera camera, float fov, float near) {
   if (!camera) return;
   var data = camera.GetComponent<UniversalAdditionalCameraData>();
   if (!data) data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
   data.renderPostProcessing = true; camera.clearFlags = CameraClearFlags.Skybox;
   camera.backgroundColor = new Color(.63f, .83f, .85f); camera.fieldOfView = fov;
   camera.nearClipPlane = near; camera.farClipPlane = 3000;
  }
  void OnDestroy() { if (walkInPlayer) walkInPlayer.Exited -= EndWalkIn; if (buildingEditor) { buildingEditor.Finished -= EndBuilding; buildingEditor.Changed -= RefreshBuildingIncome; buildingEditor.FocusRequested -= FocusBuilding; } }

  public void Open(IslandDefinition definition, string islandName, string plan, int funds, string buildingProfileId, int planIndex) {
   Close();
   if (!definition.terrainPrefab) { Debug.LogWarning("Island has no terrain prefab: " + definition.name); return; }
   terrain = Instantiate(definition.terrainPrefab);
   terrain.name = "Island Terrain Preview";
   if (definition.layoutPrefab) layout = Instantiate(definition.layoutPrefab);
   if (!layout) layout = new GameObject("Island Layout");
   currentFunds = funds;
   inspirationOpened.Invoke(buildingProfileId,definition.id,planIndex);
   if (buildingEditor) buildingEditor.Bind(layout.transform, islandCamera, buildingProfileId, definition.id, planIndex);
   var hierarchy = layout ? layout.GetComponent<IslandHierarchy>() : null;
   if (hierarchyUI) hierarchyUI.Bind(hierarchy);
   if (walkInButton) walkInButton.interactable = layout && layout.transform.Find("WalkIn Spawn");
   target = terrain.transform.TransformPoint(definition.viewTarget);
   distance = Mathf.Clamp(definition.viewDistance, 35f, 500f);
   yaw = -35f; pitch = 40f; axis = 0; UpdateAxisLabel();
   islandLabel.text = islandName + "\n精品 · 聚会  |  " + plan;
   moneyLabel.text = "$ " + funds.ToString("N0") + "   收入 $ " + (hierarchy ? hierarchy.TotalIncomePerMinute().ToString("N0") : "0") + "/分";
   RefreshBuildingIncome();
   bool hasSun = false;
   foreach (var light in terrain.GetComponentsInChildren<Light>()) {
    if (light.enabled && light.type == LightType.Directional) { hasSun = true; break; }
   }
   islandCamera.enabled = true; islandLight.enabled = !hasSun; page.SetActive(true);
   UpdateCamera();
  }
  public void Close() {
   inspirationClosed.Invoke();
   if (buildingEditor) buildingEditor.Unbind();
   if (hierarchyUI) hierarchyUI.Bind(null);
   if (walkInPlayer && walkInPlayer.IsActive) walkInPlayer.Exit();
   if (layout) Destroy(layout);
   layout = null;
   if (terrain) Destroy(terrain);
   terrain = null; rotating = false;
   if (page) page.SetActive(false);
   if (islandCamera) islandCamera.enabled = false;
   if (islandLight) islandLight.enabled = false;
   if (walkInPage) walkInPage.SetActive(false);
   RenderSettings.fog = false;
   Shader.SetGlobalVector("_SeasideSwimmer", new Vector4(0, -20000, 0, 0));
  }
  public void BeginWalkIn() {
   if (!layout || !walkInPlayer) return;
   if (walkInPlayer.IsActive) return;
   var spawn = layout.transform.Find("WalkIn Spawn");
   if (!spawn) return;
   if (hierarchyUI) hierarchyUI.Hide();
   walkInPlayer.ConfigureWater(layout.GetComponentsInChildren<WalkInWater>());
   page.SetActive(false); islandCamera.enabled = false;
   if (walkInPage) walkInPage.SetActive(true);
   walkInPlayer.Enter(spawn);
   floatingSession.Begin(layout.transform, walkInPlayer.transform, buildingEditor ? buildingEditor.waterWorld : null);
  }
  public void BeginBuilding() {
   if (!buildingEditor || !layout) return;
   if (hierarchyUI) hierarchyUI.Hide();
   buildingEditor.StartEditing();
   if (buildingEditor.IsEditing) page.SetActive(false);
  }
  void EndBuilding() { if (terrain) { if (hierarchyUI && layout) hierarchyUI.Bind(layout.GetComponent<IslandHierarchy>()); page.SetActive(true); UpdateCamera(); } }
  void FocusBuilding(Vector3 position, float viewDistance) { target = position; distance = viewDistance; axis = 0; UpdateAxisLabel(); UpdateCamera(); }
  void RefreshBuildingIncome() {
   if (!layout || !moneyLabel) return;
   var hierarchy = layout.GetComponent<IslandHierarchy>();
   if (!hierarchy) hierarchy = layout.AddComponent<IslandHierarchy>();
   var extra = new List<IslandHierarchyNode>();
   string region = hierarchy.Find("water-villas") != null ? "water-villas" : "built-region";
   if (region == "built-region") extra.Add(new IslandHierarchyNode { id = region, parentId = "", displayName = "建造区", type = IslandNodeType.Region });
   extra.Add(new IslandHierarchyNode { id = "built-items", parentId = region, displayName = "新增物品", type = IslandNodeType.Group });
   if (buildingEditor) foreach (var item in buildingEditor.Items) {
    if (!item || !item.gameObject.activeSelf || item.initiallyInLayout) continue;
    string id = "building-" + item.id; bool house = item.kind == "house";
    extra.Add(new IslandHierarchyNode { id = id, parentId = "built-items", displayName = item.name.Replace("(Clone)", ""), type = house ? IslandNodeType.House : IslandNodeType.Item, sceneObject = item.transform, incomePerMinute = house ? 100 : 0 });
    if (!house) continue;
    extra.Add(new IslandHierarchyNode { id = id + "-outside", parentId = id, displayName = "室外", type = IslandNodeType.HouseLevel, levelType = HouseLevelType.Outdoor });
    extra.Add(new IslandHierarchyNode { id = id + "-floor-1", parentId = id, displayName = "一层", type = IslandNodeType.HouseLevel, levelType = HouseLevelType.Floor, floorNumber = 1 });
    extra.Add(new IslandHierarchyNode { id = id + "-roof", parentId = id, displayName = "屋顶", type = IslandNodeType.HouseLevel, levelType = HouseLevelType.Roof });
   }
   hierarchy.SetRuntimeNodes(extra);
   moneyLabel.text = "$ " + currentFunds.ToString("N0") + "   收入 $ " + hierarchy.TotalIncomePerMinute().ToString("N0") + "/分";
   if (buildingEditor) buildingEditor.SetEconomySummary(moneyLabel.text);
  }
  void EndWalkIn() {
   floatingSession.End();
   if (walkInPage) walkInPage.SetActive(false);
   if (terrain) { page.SetActive(true); islandCamera.enabled = true; }
  }
  void Update() {
   if (!terrain) return;
   bool walking = walkInPlayer && walkInPlayer.IsActive;
   float fogOffset = walking ? 0 : distance;
   RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
   RenderSettings.fogColor = new Color(.63f, .83f, .85f);
   RenderSettings.fogStartDistance = fogOffset + 80; RenderSettings.fogEndDistance = fogOffset + 420;
   Shader.SetGlobalVector("_SeasideDistanceFog", new Vector4(fogOffset + 80, fogOffset + 420, 0, 0));
   var swimmer = walking && walkInPlayer.IsSwimming ? walkInPlayer.transform.position : new Vector3(0, -20000, 0);
   Shader.SetGlobalVector("_SeasideSwimmer", new Vector4(swimmer.x, swimmer.y, swimmer.z, walking && walkInPlayer.IsSwimming ? 1 : 0));
   Shader.SetGlobalVector("_SeasideYacht", new Vector4(0, -20000, 0, 0));
   if (walking || Mouse.current == null) return;
   var mouse = Mouse.current;
   if (buildingEditor && buildingEditor.IsEditing && Keyboard.current != null && (!EventSystem.current || !EventSystem.current.currentSelectedGameObject || !EventSystem.current.currentSelectedGameObject.GetComponent<InputField>())) {
    var keys = Keyboard.current;
    var move = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0, (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
    target += Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(move, 1) * distance * .28f * Time.deltaTime;
   }
   if ((mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) rotating = true;
   if (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed) rotating = false;
   if (rotating) {
    var delta = mouse.delta.ReadValue();
    if (delta.sqrMagnitude > 0 && axis != 0) {
     var angles = islandCamera.transform.eulerAngles;
     yaw = angles.y; pitch = Mathf.DeltaAngle(0, angles.x); axis = 0; UpdateAxisLabel();
    }
    yaw += delta.x * .2f; pitch = Mathf.Clamp(pitch - delta.y * .2f, -89f, 89f);
   }
   if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()) distance = Mathf.Clamp(distance * Mathf.Exp(-mouse.scroll.ReadValue().y * .003f), buildingEditor && buildingEditor.IsEditing ? 5f : 35f, 500f);
   UpdateCamera();
  }
  public void SelectX() { SelectAxis(1); }
  public void SelectY() { SelectAxis(2); }
  public void SelectZ() { SelectAxis(3); }
  void SelectAxis(int selected) {
   axisSign = axis == selected ? -axisSign : 1;
   axis = selected; rotating = false;
   UpdateAxisLabel(); UpdateCamera();
  }
  void UpdateAxisLabel() {
   if (axisLabel) axisLabel.text = axis == 0 ? "自由视角" : (axisSign > 0 ? "+" : "−") + "XYZ"[axis - 1];
  }
  void UpdateCamera() {
   if (axis != 0) {
    var direction = (axis == 1 ? Vector3.right : axis == 2 ? Vector3.up : Vector3.forward) * axisSign;
    var up = axis == 2 ? Vector3.forward : Vector3.up;
    islandCamera.transform.SetPositionAndRotation(target + direction * distance, Quaternion.LookRotation(-direction, up));
    return;
   }
   var rotation = Quaternion.Euler(pitch, yaw, 0);
   islandCamera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
  }
 }
}
