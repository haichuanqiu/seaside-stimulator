using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBay.Building {
 public sealed class BuildingEditor : MonoBehaviour {
  [Serializable] public sealed class CatalogItem { public string kind; public GameObject prefab; }
  [Serializable] sealed class Record { public string id, kind, ownerId, sourceHouseId, displayName, waterSurfaceId, poolLegacyPath; public BuildingLevel level; public bool created, deleted; public Vector3 position, scale; public Quaternion rotation; public BuildingCurve.Data curve; }
  [Serializable] sealed class Document { public int version = 4; public List<Record> items = new List<Record>(); }
  public GameObject panel;
  public Text selectionLabel;
  public Text helpLabel;
  public Text economyLabel;
  public BuildingPositionHandles positionHandles;
  public BuildingCurveTool curveTool;
  public BuildingWaterWorld waterWorld;
  public Button curveButton;
  public CatalogItem[] catalog;
  public bool IsEditing { get; private set; }
  public event Action Changed;
  public event Action Finished;
  public event Action NavigationChanged;
  public event Action<Vector3, float> FocusRequested;
  public BuildingItem Selected => selected;
  public Camera SceneCamera => sceneCamera;
  public BuildingItem CurrentHouse { get; private set; }
  public BuildingItem CurrentBoardwalk { get; private set; }
  public BuildingLevel CurrentLevel { get; private set; } = BuildingLevel.Floor;
  public IReadOnlyCollection<BuildingItem> Items => items.Values;
  public void SetEconomySummary(string value) { if (economyLabel) economyLabel.text = value; }
  readonly Dictionary<string, BuildingItem> items = new Dictionary<string, BuildingItem>();
  readonly HashSet<string> created = new HashSet<string>();
  readonly Dictionary<string, string> sourceHouses = new Dictionary<string, string>();
  readonly HashSet<string> deleted = new HashSet<string>();
  readonly List<string> history = new List<string>();
  readonly Dictionary<Renderer, bool> hiddenWalls = new Dictionary<Renderer, bool>();
  readonly Dictionary<Collider, bool> hiddenWallColliders = new Dictionary<Collider, bool>();
  readonly Dictionary<Renderer, bool> scopeRenderers = new Dictionary<Renderer, bool>();
  readonly Dictionary<Collider, bool> scopeColliders = new Dictionary<Collider, bool>();
  readonly Dictionary<Renderer, bool> occlusionRenderers = new Dictionary<Renderer, bool>();
  readonly Dictionary<Collider, bool> occlusionColliders = new Dictionary<Collider, bool>();
  readonly HashSet<BuildingWall> occludingWalls = new HashSet<BuildingWall>();
  Transform root;
  Camera sceneCamera;
  BuildingItem selected;
  GameObject ghost;
  string placementKind, savePath;
  string previewWaterId, moveStartWaterId;
  BuildingItem previewWaterOwner;
  bool draggingPalette, moving, draggingHandle, handleChanged;
  bool wallsHidden;
  bool loadFailed;
  float moveHeight;
  Vector3 moveOffset;
  Vector3 moveStart;
  string moveSnapshot;
  float lastHouseClick;
  string lastHouseId;

  public void Bind(Transform layoutRoot, Camera camera, string profileId, string islandId, int planIndex) {
   RestoreScope(); CurrentHouse = null; CurrentBoardwalk = null; CancelPlacement(); items.Clear(); created.Clear(); sourceHouses.Clear(); deleted.Clear(); history.Clear(); selected = null; loadFailed = false;
   root = layoutRoot; sceneCamera = camera;
   if (waterWorld) waterWorld.Bind(root);
   savePath = Path.Combine(Application.persistentDataPath, "coral-building-" + SafeId(profileId) + "-" + SafeId(islandId) + "-" + planIndex + ".json");
   if (!root) return;
   foreach (var item in root.GetComponentsInChildren<BuildingItem>(true)) {
    if (string.IsNullOrEmpty(item.id) || items.ContainsKey(item.id)) { Debug.LogWarning("Invalid or duplicate building item ID", item); continue; }
    items.Add(item.id, item);
   }
   Load(); RefreshCurveBranches(); Changed?.Invoke();
  }
  static string SafeId(string value) {
   if (string.IsNullOrEmpty(value)) return "island";
   var chars = value.ToCharArray(); for (int i = 0; i < chars.Length; i++) if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_') chars[i] = '_';
   return new string(chars);
  }
  public void Unbind() { if (IsEditing) Finish(); CancelPlacement(); if(waterWorld)waterWorld.Bind(null); root = null; items.Clear(); created.Clear(); sourceHouses.Clear(); deleted.Clear(); }
  public void StartEditing() {
   if (!root || !sceneCamera) return;
   IsEditing = true; panel.SetActive(true); Select(null); helpLabel.text = "中心点移动 · 角点缩放 · Q/E 旋转 · 右键环绕 · WASD 平移";
  }
  public void Finish() {
   if (!IsEditing) return;
   if (curveTool) curveTool.End();
   CancelPlacement(); moving = false; if (draggingHandle && positionHandles) positionHandles.Cancel(); draggingHandle = false;
   if (!Save()) return;
   RestoreScope(); CurrentHouse = null; CurrentBoardwalk = null; SetWallsHidden(false); IsEditing = false; panel.SetActive(false); Select(null); Changed?.Invoke(); Finished?.Invoke();
  }
  public void BeginPlacement(string kind, bool dragging) {
   if (!IsEditing || !root) return;
   if (kind == "entrance" && !CurrentHouse) { if (helpLabel) helpLabel.text = "请先进入房屋，再添加室外入口"; return; }
   if (CurrentBoardwalk) ExitScope();
   if (curveTool) curveTool.End();
   if (CurrentHouse && kind == "house") ExitHouse();
   var entry = FindCatalog(kind); if (entry == null || !entry.prefab) return;
   CancelPlacement(); placementKind = kind; draggingPalette = dragging;
   ghost = Instantiate(entry.prefab); ghost.name = "放置预览";
   foreach (var collider in ghost.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
   ghost.SetActive(false); Select(null);
   helpLabel.text = "在岛上放置 · Q/E 旋转 · Esc 取消";
  }
  public void UpdatePlacement(Vector2 pointer) {
   if (!ghost || !sceneCamera) return;
   var prototype=ghost.GetComponent<BuildingItem>();
   if (FindSurface(pointer, placementKind == "house" || placementKind == "boardwalk" || placementKind == "slide",prototype,out var position,out previewWaterId,out previewWaterOwner)) { ghost.SetActive(true); ghost.transform.position = position; }
   else ghost.SetActive(false);
  }
  public void FinishDrag(Vector2 pointer) {
   if (!draggingPalette || !ghost) return;
   draggingPalette = false;
   if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) { CancelPlacement(); return; }
   UpdatePlacement(pointer); CommitPlacement();
  }
  void CommitPlacement() {
   if (!ghost || !ghost.activeSelf || !root) return;
   var entry = FindCatalog(placementKind); if (entry == null || !entry.prefab) return;
   Remember();
   var obj = Instantiate(entry.prefab, ghost.transform.position, ghost.transform.rotation, root);
   obj.transform.localScale = ghost.transform.localScale;
   var item = obj.GetComponent<BuildingItem>(); if (!item) item = obj.AddComponent<BuildingItem>();
   item.id = Guid.NewGuid().ToString("N"); item.kind = placementKind; item.initiallyInLayout = false;
   item.ownerId = CurrentHouse && placementKind != "house" ? CurrentHouse.id : ""; item.level = CurrentLevel;
   if(item.kind=="entrance")item.level=BuildingLevel.Outdoor;
   item.waterSurfaceId=item.canPlaceOnWater?previewWaterId:null;
   if(item.canPlaceOnWater && previewWaterOwner && previewWaterOwner.kind=="house"){item.ownerId=previewWaterOwner.id;item.level=BuildingLevel.Outdoor;}
   items.Add(item.id, item); created.Add(item.id); CancelPlacement(); if (wallsHidden) SetWallsHidden(true); Select(item); Changed?.Invoke();
   if(item.kind=="house") { SpawnDefaultEntrance(item); Changed?.Invoke(); }
  }
  void SpawnDefaultEntrance(BuildingItem house) {
   if(!house || !root)return;var setup=house.GetComponent<BuildingHouseEntranceSetup>();if(!setup || !setup.entrancePrefab)return;
   foreach(var existing in items.Values)if(existing && existing.ownerId==house.id && existing.kind=="entrance")return;
   var go=Instantiate(setup.entrancePrefab,house.transform.TransformPoint(setup.localPosition),house.transform.rotation*Quaternion.Euler(setup.localEulerAngles),root);
   go.transform.localScale=Vector3.Scale(go.transform.localScale,house.transform.lossyScale);
   var item=go.GetComponent<BuildingItem>();if(!item){Destroy(go);return;}item.id=Guid.NewGuid().ToString("N");item.kind="entrance";item.ownerId=house.id;item.level=BuildingLevel.Outdoor;item.initiallyInLayout=false;
   items.Add(item.id,item);created.Add(item.id);
  }

  CatalogItem FindCatalog(string kind) { foreach (var entry in catalog) if (entry != null && entry.kind == kind) return entry; return null; }
  public void CancelPlacement() { if (ghost) Destroy(ghost); ghost = null; placementKind = null; previewWaterId=null;previewWaterOwner=null;draggingPalette = false; }
  public void RotateLeft() { Rotate(-15); }
  public void RotateRight() { Rotate(15); }
  void Rotate(float angle) {
   if (ghost) ghost.transform.Rotate(0, angle, 0, Space.World);
   else if (selected) { Remember(); var before = selected.transform.localToWorldMatrix; var rotation = selected.transform.rotation; selected.transform.Rotate(0, angle, 0, Space.World); MoveHouseMembers(selected, before, rotation); Changed?.Invoke(); }
  }
  public void ScaleUp() { Scale(1.1f); }
  public void ScaleDown() { Scale(1 / 1.1f); }
  public void MoveUp() { MoveVertically(.25f); }
  public void MoveDown() { MoveVertically(-.25f); }
  void MoveVertically(float offset) { if (!selected) return; Remember(); var before = selected.transform.localToWorldMatrix; var rotation = selected.transform.rotation; selected.transform.position += Vector3.up * offset; if(selected.canPlaceOnWater)selected.waterSurfaceId=null; MoveHouseMembers(selected, before, rotation); Changed?.Invoke(); }
  void Scale(float factor) {
   if (!selected) return;
   Remember(); var before = selected.transform.localToWorldMatrix; var rotation = selected.transform.rotation; float next = Mathf.Clamp(selected.transform.localScale.x * factor, .2f, 4f);
   selected.transform.localScale *= next / Mathf.Max(.001f, selected.transform.localScale.x); MoveHouseMembers(selected, before, rotation); Changed?.Invoke();
  }
  public void DeleteSelected() {
   if (!selected) return;
   Remember();
   var item = selected; Select(null);
   var remove = new List<BuildingItem>(); if (item.kind == "house") foreach (var child in items.Values) if (child && child.ownerId == item.id) remove.Add(child);
   if (item.kind == "boardwalk") foreach (var child in items.Values) if (child && child != item && CurveDescendsFrom(child, item.id)) remove.Add(child);
   if (CurrentBoardwalk == item) CurrentBoardwalk = null;
   remove.Add(item);
   foreach (var target in remove) if (created.Remove(target.id)) { items.Remove(target.id); sourceHouses.Remove(target.id); Destroy(target.gameObject); } else { deleted.Add(target.id); target.gameObject.SetActive(false); }
   NavigationChanged?.Invoke(); Changed?.Invoke();
  }
  public void DuplicateSelected() {
   if (!selected || !root) return;
   Remember();
   // Clone the actual visible state, not the temporary edit-mode cutaway.
   bool restoreWalls = wallsHidden;
   if (restoreWalls) SetWallsHidden(false);
   var item = Instantiate(selected, selected.transform.position + sceneCamera.transform.right * 2, selected.transform.rotation, root);
   item.id = Guid.NewGuid().ToString("N"); item.initiallyInLayout = false;
   if(selected.kind=="pool")foreach(var region in item.GetComponentsInChildren<BuildingWaterRegion>(true))region.legacyHousePath=null;
   AlignWaterItem(item);
   var idMap = new Dictionary<string,string> { [selected.id] = item.id };
   if (selected.kind == "house") {
    string source = selected.initiallyInLayout ? selected.id : sourceHouses.TryGetValue(selected.id, out var existingSource) ? existingSource : null;
    if (!string.IsNullOrEmpty(source)) sourceHouses[item.id] = source;
   }
   var copies = new List<BuildingItem>();
   foreach (var child in items.Values) if (child && child != selected && child.gameObject.activeSelf && (selected.kind == "house" ? child.ownerId == selected.id : selected.kind == "boardwalk" && CurveDescendsFrom(child,selected.id))) {
    var clone = Instantiate(child, child.transform.position + sceneCamera.transform.right * 2, child.transform.rotation, root);
    clone.id = Guid.NewGuid().ToString("N"); if (selected.kind == "house") clone.ownerId = item.id; clone.initiallyInLayout = false; idMap[child.id] = clone.id; copies.Add(clone);
   }
   var rootCurve=item.GetComponent<BuildingCurve>(); if(rootCurve && selected.kind=="boardwalk")rootCurve.data.parentId=null;
   var allCopies=new List<BuildingItem>(copies){item};
   foreach(var copy in allCopies) {
    var curve=copy.GetComponent<BuildingCurve>();if(!curve)continue;
    if(!string.IsNullOrEmpty(curve.data.parentId) && idMap.TryGetValue(curve.data.parentId,out var parentId))curve.data.parentId=parentId;
    if(curve.data.anchorLinks==null)continue;
    for(int i=curve.data.anchorLinks.Count-1;i>=0;i--){var link=curve.data.anchorLinks[i];if(link==null)continue;if(idMap.TryGetValue(link.targetId??"",out var target))link.targetId=target;else if(selected.kind=="boardwalk")curve.data.anchorLinks.RemoveAt(i);}
   }
   if(selected.kind=="house")foreach(var copy in copies)if(copy.canPlaceOnWater && !string.IsNullOrEmpty(copy.waterSurfaceId) && copy.waterSurfaceId.StartsWith("pool:"+selected.id+"/"))copy.waterSurfaceId="pool:"+item.id+copy.waterSurfaceId.Substring(("pool:"+selected.id).Length);
   items.Add(item.id, item); created.Add(item.id); foreach (var copy in copies) { items.Add(copy.id, copy); created.Add(copy.id); }
   foreach(var copy in copies)AlignWaterItem(copy);
   if (selected.kind == "boardwalk") CurrentBoardwalk = null;
   if (restoreWalls) SetWallsHidden(true); Select(item); NavigationChanged?.Invoke(); Changed?.Invoke();
  }
  public void ToggleWalls() { RestoreScope(); SetWallsHidden(!wallsHidden); ApplyScope(); }
  public void Undo() {
   if (!IsEditing || history.Count == 0) return;
   if (curveTool) curveTool.End();
   var house = CurrentHouse; var boardwalk = CurrentBoardwalk; var level = CurrentLevel; RestoreScope(); CurrentHouse = null; CurrentBoardwalk = null;
   CancelPlacement(); moving = false; if (draggingHandle && positionHandles) positionHandles.Cancel(); draggingHandle = false; Select(null);
   int last = history.Count - 1; var snapshot = history[last]; history.RemoveAt(last);
   try {
    ApplyDocument(JsonUtility.FromJson<Document>(snapshot));
    if (house && house.gameObject.activeInHierarchy && items.TryGetValue(house.id, out var restored) && restored == house) { CurrentHouse = house; CurrentLevel = level; ApplyScope(); }
    if (boardwalk && boardwalk.gameObject.activeInHierarchy && items.TryGetValue(boardwalk.id, out var restoredPath) && restoredPath == boardwalk) CurrentBoardwalk = boardwalk;
    NavigationChanged?.Invoke(); Changed?.Invoke();
   }
   catch (Exception error) { Debug.LogException(error); helpLabel.text = "撤销失败：" + error.Message; }
  }
  void Remember() { PushHistory(JsonUtility.ToJson(CaptureDocument())); }
  public string CaptureCurveUndo() => JsonUtility.ToJson(CaptureDocument());
  public void CompleteCurveUndo(string snapshot, bool changed) { if (!changed) return; PushHistory(snapshot); Changed?.Invoke(); }
  public void StartCurveEdit() { if (!IsEditing || !curveTool || !selected) return; if (selected.kind == "boardwalk" && !CurrentBoardwalk) { EnterSelectedBoardwalk(); return; } curveTool.Begin(); }
  public Vector3 SnapCurvePoint(BuildingCurve source, Vector3 position) {
   float best = 1f; var result = position;
   foreach (var item in items.Values) {
    if (!item || !item.gameObject.activeInHierarchy) continue;
    var other = item.GetComponent<BuildingCurve>(); if (!other || other == source || other.Count < 2) continue;
    for (int i = 0; i < 2; i++) { var candidate = other.WorldPoint(i == 0 ? 0 : other.Count - 1); var d = (candidate - position).sqrMagnitude; if (d < best) { best = d; result = candidate; } }
   }
   return result;
  }
  public List<BuildingSnapAnchor> SnapAnchors() {
   var result=new List<BuildingSnapAnchor>();foreach(var item in items.Values)if(item && item.gameObject.activeInHierarchy){var anchor=item.GetComponent<BuildingSnapAnchor>();if(anchor && anchor.isActiveAndEnabled)result.Add(anchor);}return result;
  }
  public bool TrySnapAnchor(Vector3 position,out BuildingSnapAnchor result) {
   result=null;float best=1.25f*1.25f;
   foreach(var anchor in SnapAnchors()){var delta=anchor.Position-position;if(Mathf.Abs(delta.y)>2.5f)continue;float d=delta.x*delta.x+delta.z*delta.z;if(d<best){best=d;result=anchor;}}
   return result;
  }
  public void RefreshCurveLinksNow() { RefreshCurveBranches(); }
  public struct BranchAnchor { public float t; public int side; public Vector3 position, direction; }
  public static BranchAnchor CurveAnchor(BuildingCurve curve, float t, int side) {
   t = Mathf.Clamp01(t); side = side < 0 ? -1 : 1;
   var p = curve.Evaluate(t); var tangent = curve.Evaluate(Mathf.Min(1,t+.001f)) - curve.Evaluate(Mathf.Max(0,t-.001f)); tangent.y = 0;
   if (tangent.sqrMagnitude < .00001f) tangent = Vector3.forward;
   var outward = Vector3.Cross(Vector3.up,tangent.normalized) * side;
   return new BranchAnchor { t=t, side=side, position=curve.transform.TransformPoint(p + outward * curve.data.width * .5f), direction=curve.transform.TransformVector(outward).normalized };
  }
  public List<BranchAnchor> BranchAnchors(BuildingCurve curve) {
   var result = new List<BranchAnchor>(); if (!curve || curve.isSlide || curve.Count < 2) return result;
   float length = 0; var previous = curve.transform.TransformPoint(curve.Evaluate(0));
   for (int i=1;i<=32;i++) { var p=curve.transform.TransformPoint(curve.Evaluate(i/32f)); length+=Vector3.Distance(previous,p); previous=p; }
   int count = Mathf.Clamp(Mathf.FloorToInt(length / Mathf.Max(2f,curve.data.width)),1,32);
   for (int i=0;i<count;i++) { float t=(i+1f)/(count+1f); result.Add(CurveAnchor(curve,t,-1)); result.Add(CurveAnchor(curve,t,1)); }
   return result;
  }
  public Dictionary<BuildingCurve, Vector3> CaptureBranchConnections(BuildingCurve parent) {
   var result=new Dictionary<BuildingCurve,Vector3>(); var owner=parent ? parent.GetComponent<BuildingItem>() : null;
   if(!owner)return result;
   foreach(var item in items.Values) { if(!item)continue; var child=item.GetComponent<BuildingCurve>(); if(child && child.data.parentId==owner.id)result[child]=CurveAnchor(parent,child.data.parentT,child.data.parentSide).position; }
   return result;
  }
  public void RestoreBranchConnections(BuildingCurve parent,Dictionary<BuildingCurve,Vector3> connections) {
   if(!parent || connections==null)return;
   foreach(var pair in connections) {
    var child=pair.Key;if(!child)continue;float best=float.PositiveInfinity,bestT=0;
    for(int i=0;i<=256;i++) { float t=i/256f; var d=(CurveAnchor(parent,t,child.data.parentSide).position-pair.Value).sqrMagnitude;if(d<best){best=d;bestT=t;} }
    child.data.parentT=bestT;
   }
   RefreshCurveBranches();
  }
  public void CreateBranch(BuildingCurve parent, BranchAnchor anchor) {
   if (!IsEditing || !CurrentBoardwalk || !parent || parent.isSlide) return;
   var owner = parent.GetComponent<BuildingItem>(); var entry = FindCatalog("boardwalk");
   if (!owner || entry == null || !entry.prefab || !CurveBelongsToScope(owner)) return;
   Remember();
   var go = Instantiate(entry.prefab, anchor.position, Quaternion.LookRotation(anchor.direction,Vector3.up), root);
   go.name="木栈道分支";
   var item = go.GetComponent<BuildingItem>(); item.id=Guid.NewGuid().ToString("N"); item.kind="boardwalk"; item.initiallyInLayout=false; item.ownerId=owner.ownerId; item.level=owner.level;
   var branch = go.GetComponent<BuildingCurve>(); var data=branch.CopyData(); data.points=new List<Vector3>{Vector3.zero,Vector3.forward*6}; data.width=parent.data.width*Mathf.Max(.01f,parent.transform.lossyScale.x); data.parentId=owner.id; data.parentT=anchor.t; data.parentSide=anchor.side; branch.SetData(data);
   items.Add(item.id,item); created.Add(item.id); Select(item); StartCurveEdit(); Changed?.Invoke();
  }
  public BuildingItem CurveRoot(BuildingItem item) {
   var current=item; var seen=new HashSet<string>();
   while (current && seen.Add(current.id)) { var curve=current.GetComponent<BuildingCurve>(); if (!curve || string.IsNullOrEmpty(curve.data.parentId) || !items.TryGetValue(curve.data.parentId,out var parent) || !parent) break; current=parent; }
   return current;
  }
  public bool CurveBelongsToScope(BuildingItem item) => item && CurrentBoardwalk && item.kind == "boardwalk" && CurveRoot(item) == CurrentBoardwalk;
  public int CurveDepth(BuildingItem item) {
   int depth=0; var seen=new HashSet<string>();
   while(item && seen.Add(item.id)) { var curve=item.GetComponent<BuildingCurve>(); if(!curve || string.IsNullOrEmpty(curve.data.parentId) || !items.TryGetValue(curve.data.parentId,out var parent) || !parent)break; depth++; item=parent; }
   return depth;
  }
  bool CurveDescendsFrom(BuildingItem item,string ancestor) {
   var seen=new HashSet<string>();
   while(item && seen.Add(item.id)) { var curve=item.GetComponent<BuildingCurve>(); if(!curve || string.IsNullOrEmpty(curve.data.parentId))return false; if(curve.data.parentId==ancestor)return true; if(!items.TryGetValue(curve.data.parentId,out item))return false; }
   return false;
  }
  void RefreshCurveBranches() {
   RefreshAnchorLinks();
   var done=new HashSet<string>(); var visiting=new HashSet<string>();
   foreach(var item in items.Values) if(item && item.kind=="boardwalk") RefreshCurveBranch(item,done,visiting);
   foreach(var item in items.Values) {
    if(!item || item.kind!="boardwalk")continue; var curve=item.GetComponent<BuildingCurve>();if(!curve || curve.Count<2)continue;
    var openings=new List<BoardwalkMeshBuilder.Opening>();
    foreach(var child in items.Values) {
     if(!child || !child.gameObject.activeInHierarchy)continue;var c=child.GetComponent<BuildingCurve>();if(!c || c.isSlide || c.Count<2 || c.data.parentId!=item.id)continue;
     var anchor=CurveAnchor(curve,c.data.parentT,c.data.parentSide);var forward=c.transform.TransformVector(c.Evaluate(.01f)-c.Evaluate(0));forward.y=0;if(forward.sqrMagnitude<.000001f)forward=anchor.direction;forward.Normalize();
     float crossing=Mathf.Abs(Vector3.Dot(forward,anchor.direction));float width=c.transform.TransformVector(Vector3.right*c.data.width).magnitude;
     var tangent=curve.Evaluate(Mathf.Min(1,c.data.parentT+.001f))-curve.Evaluate(Mathf.Max(0,c.data.parentT-.001f));tangent.y=0;if(tangent.sqrMagnitude<.000001f)tangent=Vector3.forward;
     float scale=curve.transform.TransformVector(tangent.normalized).magnitude;
     openings.Add(new BoardwalkMeshBuilder.Opening {t=c.data.parentT,side=c.data.parentSide<0?-1:1,halfLength=Mathf.Min(12,(width*.5f+.25f)/Mathf.Max(.2f,crossing))/Mathf.Max(.001f,scale)});
    }
    bool linked=false;Vector3 extension=Vector3.zero;
    if(!string.IsNullOrEmpty(curve.data.parentId) && items.TryGetValue(curve.data.parentId,out var parent) && parent && parent.gameObject.activeInHierarchy) {
     var parentCurve=parent.GetComponent<BuildingCurve>();if(parentCurve) {
      linked=true;var anchor=CurveAnchor(parentCurve,curve.data.parentT,curve.data.parentSide);
      var forward=curve.transform.TransformVector(curve.Evaluate(.01f)-curve.Evaluate(0));forward.y=0;if(forward.sqrMagnitude<.000001f)forward=anchor.direction;forward.Normalize();
      var side=Vector3.Cross(Vector3.up,forward);float crossing=Vector3.Dot(forward,anchor.direction);
      float half=curve.transform.TransformVector(Vector3.right*curve.data.width*.5f).magnitude;
      if(crossing>.001f) {float distance=Mathf.Min(10,(half*Mathf.Abs(Vector3.Dot(side,anchor.direction))+.15f)/Mathf.Max(.08f,crossing));extension=curve.transform.InverseTransformVector(-forward*distance);}
     }
    }
    curve.ConfigureJunction(linked,extension,openings);
   }
  }
  void RefreshAnchorLinks() {
   foreach(var item in items.Values) {
    if(!item || !item.gameObject.activeInHierarchy)continue;var curve=item.GetComponent<BuildingCurve>();if(!curve || curve.Count<2)continue;
    bool start=false,end=false;
    if(curve.data.anchorLinks!=null)foreach(var link in curve.data.anchorLinks) {
     if(link==null || link.pointIndex<0 || link.pointIndex>=curve.Count || string.IsNullOrEmpty(link.targetId) || !items.TryGetValue(link.targetId,out var target) || !target || !target.gameObject.activeInHierarchy)continue;
     var anchor=target.GetComponent<BuildingSnapAnchor>();if(!anchor || !anchor.isActiveAndEnabled)continue;
     if(link.pointIndex==0)start=true;if(link.pointIndex==curve.Count-1)end=true;
     if(curveTool && curveTool.IsDraggingPoint(curve,link.pointIndex))continue;
     var local=curve.transform.InverseTransformPoint(anchor.Position)-Vector3.up*curve.data.surfaceOffset;
     if((curve.Point(link.pointIndex)-local).sqrMagnitude>.000001f)curve.SetPoint(link.pointIndex,local);
    }
    curve.ConfigureAnchorEnds(start,end);
   }
  }
  void RefreshCurveBranch(BuildingItem item,HashSet<string> done,HashSet<string> visiting) {
   if(!item || done.Contains(item.id) || !visiting.Add(item.id))return;
   var curve=item.GetComponent<BuildingCurve>();
   if(curve && !string.IsNullOrEmpty(curve.data.parentId) && items.TryGetValue(curve.data.parentId,out var parent) && parent) {
    RefreshCurveBranch(parent,done,visiting); var parentCurve=parent.GetComponent<BuildingCurve>();
    if(parentCurve && curve.Count>=2 && !visiting.Contains(parent.id)) { var anchor=CurveAnchor(parentCurve,curve.data.parentT,curve.data.parentSide); var target=anchor.position+parentCurve.transform.TransformVector(curve.data.parentOffset); var local=curve.transform.InverseTransformPoint(target)-Vector3.up*curve.data.surfaceOffset; if((curve.Point(0)-local).sqrMagnitude>.000001f)curve.SetPoint(0,local); }
   }
   visiting.Remove(item.id); done.Add(item.id);
  }
  void PushHistory(string snapshot) { if (string.IsNullOrEmpty(snapshot)) return; if (history.Count >= 30) history.RemoveAt(0); history.Add(snapshot); }
  void SetWallsHidden(bool hide) {
   wallsHidden = hide;
   if (hide && root) {
    foreach (var wall in root.GetComponentsInChildren<BuildingWall>(true)) {
     foreach (var renderer in wall.GetComponentsInChildren<Renderer>(true)) { if (!hiddenWalls.ContainsKey(renderer)) hiddenWalls.Add(renderer, renderer.enabled); renderer.enabled = false; }
     foreach (var collider in wall.GetComponentsInChildren<Collider>(true)) { if (!hiddenWallColliders.ContainsKey(collider)) hiddenWallColliders.Add(collider, collider.enabled); collider.enabled = false; }
    }
   } else if (!hide) {
    foreach (var pair in hiddenWalls) if (pair.Key) pair.Key.enabled = pair.Value;
    foreach (var pair in hiddenWallColliders) if (pair.Key) pair.Key.enabled = pair.Value;
    hiddenWalls.Clear(); hiddenWallColliders.Clear();
   }
  }
  public void SelectFromNavigation(BuildingItem item) { if (IsEditing && item && items.ContainsKey(item.id) && item.gameObject.activeInHierarchy) { Select(item); if (CurrentBoardwalk && CurveBelongsToScope(item)) StartCurveEdit(); } }
  public void EnterSelectedHouse() {
   if (!IsEditing || !selected || selected.kind != "house") return;
   RestoreScope(); CurrentHouse = selected; CurrentLevel = BuildingLevel.Floor; CancelPlacement(); Select(null); ApplyScope(); FocusRequested?.Invoke(CurrentHouse.transform.position, 30); NavigationChanged?.Invoke();
  }
  public void EnterSelectedScope() { if (!selected) return; if (selected.kind == "house") EnterSelectedHouse(); else if (selected.kind == "boardwalk") EnterSelectedBoardwalk(); }
  public void EnterSelectedBoardwalk() {
   if (!IsEditing || !selected || selected.kind != "boardwalk") return;
   CurrentBoardwalk = CurveRoot(selected); CancelPlacement(); FocusRequested?.Invoke(selected.transform.position,35); NavigationChanged?.Invoke(); if (curveTool) curveTool.Begin();
  }
  public void ExitScope() { if (CurrentBoardwalk) { if (curveTool) curveTool.End(); var previous=CurrentBoardwalk; CurrentBoardwalk = null; Select(previous && previous.gameObject.activeInHierarchy ? previous : null); NavigationChanged?.Invoke(); } else ExitHouse(); }
  public void FocusSelected() { if (selected) FocusRequested?.Invoke(selected.transform.position, selected.kind == "house" ? 45 : 18); }
  public void ExitHouse() {
   if (!CurrentHouse) return;
   if (CurrentBoardwalk) { if (curveTool) curveTool.End(); CurrentBoardwalk = null; }
   var previous = CurrentHouse; RestoreScope(); CurrentHouse = null; CancelPlacement(); Select(previous.gameObject.activeInHierarchy ? previous : null); NavigationChanged?.Invoke();
  }
  public void ShowOutdoor() { SetLevel(BuildingLevel.Outdoor); }
  public void ShowFloor() { SetLevel(BuildingLevel.Floor); }
  public void ShowRoof() { SetLevel(BuildingLevel.Roof); }
  public void NextLevel() { SetLevel(CurrentLevel == BuildingLevel.Outdoor ? BuildingLevel.Floor : CurrentLevel == BuildingLevel.Floor ? BuildingLevel.Roof : BuildingLevel.Outdoor); }
  void SetLevel(BuildingLevel level) { if (!CurrentHouse) return; RestoreScope(); CurrentLevel = level; ApplyScope(); CancelPlacement(); Select(null); NavigationChanged?.Invoke(); }
  void RestoreScope() {
   RestoreOcclusion();
   foreach (var entry in scopeRenderers) if (entry.Key) entry.Key.enabled = entry.Value;
   foreach (var entry in scopeColliders) if (entry.Key) entry.Key.enabled = entry.Value;
   scopeRenderers.Clear(); scopeColliders.Clear();
  }
  void ApplyScope() {
   if (!CurrentHouse) return;
   if (CurrentLevel != BuildingLevel.Roof) foreach (var marker in CurrentHouse.GetComponentsInChildren<BuildingRoof>(true)) HideScope(marker.transform);
   foreach (var part in CurrentHouse.GetComponentsInChildren<BuildingHousePart>(true)) if (part.level != CurrentLevel) HideScope(part.transform);
   foreach (var item in items.Values) if (item && item.ownerId == CurrentHouse.id && item.level != CurrentLevel) HideScope(item.transform);
   UpdateOcclusion();
  }
  void HideScope(Transform group) {
   foreach (var r in group.GetComponentsInChildren<Renderer>(true)) { if (!scopeRenderers.ContainsKey(r)) scopeRenderers.Add(r, r.enabled); r.enabled = false; }
   foreach (var c in group.GetComponentsInChildren<Collider>(true)) { if (!scopeColliders.ContainsKey(c)) scopeColliders.Add(c, c.enabled); c.enabled = false; }
  }
  void RestoreOcclusion() {
   foreach (var entry in occlusionRenderers) if (entry.Key) entry.Key.enabled = entry.Value;
   foreach (var entry in occlusionColliders) if (entry.Key) entry.Key.enabled = entry.Value;
   occlusionRenderers.Clear(); occlusionColliders.Clear(); occludingWalls.Clear();
  }
  void UpdateOcclusion() {
   RestoreOcclusion();
   if (!IsEditing || !CurrentHouse || CurrentLevel != BuildingLevel.Floor || !sceneCamera || wallsHidden) return;
   var center = CurrentHouse.transform.position + Vector3.up * 1.5f;
   var offsets = new[] { Vector3.zero, Vector3.right * 2, Vector3.left * 2, Vector3.forward * 2, Vector3.back * 2 };
   foreach (var offset in offsets) {
    var destination = center + CurrentHouse.transform.rotation * offset;
    var direction = destination - sceneCamera.transform.position;
    float distance = direction.magnitude;
    if (distance < .01f) continue;
    foreach (var hit in Physics.RaycastAll(sceneCamera.transform.position, direction / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) {
     var wall = hit.collider.GetComponentInParent<BuildingWall>();
     if (wall && wall.transform.IsChildOf(CurrentHouse.transform)) occludingWalls.Add(wall);
    }
   }
   foreach (var wall in occludingWalls) {
    foreach (var renderer in wall.GetComponentsInChildren<Renderer>(true)) { if (!occlusionRenderers.ContainsKey(renderer)) occlusionRenderers.Add(renderer, renderer.enabled); renderer.enabled = false; }
    foreach (var collider in wall.GetComponentsInChildren<Collider>(true)) { if (!occlusionColliders.ContainsKey(collider)) occlusionColliders.Add(collider, collider.enabled); collider.enabled = false; }
   }
  }
  void MoveHouseMembers(BuildingItem house, Matrix4x4 previous, Quaternion previousRotation) {
   if (!house || (house.kind != "house" && house.kind != "boardwalk" && house.kind != "pool")) return;
   var delta = house.transform.localToWorldMatrix * previous.inverse;
   var rotation = house.transform.rotation * Quaternion.Inverse(previousRotation);
   var poolRegion=house.kind=="pool" ? house.GetComponentInChildren<BuildingWaterRegion>(true) : null;
   foreach (var child in items.Values) {
    if (!child || child == house || !(house.kind == "house" ? child.ownerId == house.id : house.kind=="pool" ? poolRegion && child.canPlaceOnWater && !string.IsNullOrEmpty(child.waterSurfaceId) && child.waterSurfaceId==poolRegion.SurfaceId : CurveDescendsFrom(child,house.id))) continue;
    var t = child.transform; var oldRotation = t.rotation;
    var scale = t.localScale;
    scale.x *= delta.MultiplyVector(oldRotation * Vector3.right).magnitude;
    scale.y *= delta.MultiplyVector(oldRotation * Vector3.up).magnitude;
    scale.z *= delta.MultiplyVector(oldRotation * Vector3.forward).magnitude;
    t.position = delta.MultiplyPoint3x4(t.position); t.rotation = rotation * oldRotation; t.localScale = scale;
    AlignWaterItem(child);
   }
  }
  void Select(BuildingItem item) {
   if (selected != item && curveTool && curveTool.IsEditing) curveTool.End();
   selected = item; selectionLabel.text = item ? "当前选择：" + item.name.Replace("(Clone)", "") : "点击物品选择";
   if (curveButton) curveButton.interactable = item && item.GetComponent<BuildingCurve>();
   NavigationChanged?.Invoke();
  }
  void LateUpdate() {
   if (IsEditing) RefreshCurveBranches();
   if (CurrentHouse) UpdateOcclusion();
   if (positionHandles) positionHandles.Refresh(sceneCamera, IsEditing && !(curveTool && curveTool.IsEditing) ? selected : null);
  }
  void Update() {
   if (!IsEditing || Mouse.current == null || Keyboard.current == null) return;
   var mouse = Mouse.current; var key = Keyboard.current; var pointer = mouse.position.ReadValue();
   if (curveTool && curveTool.IsEditing) {
    if (key.zKey.wasPressedThisFrame && (key.leftCtrlKey.isPressed || key.rightCtrlKey.isPressed)) Undo();
    else curveTool.HandleInput(mouse,key,pointer);
    return;
   }
   if (key.escapeKey.wasPressedThisFrame) {
    if (moving || draggingHandle) { if (!string.IsNullOrEmpty(moveSnapshot)) ApplyDocument(JsonUtility.FromJson<Document>(moveSnapshot)); if (draggingHandle && positionHandles) positionHandles.End(); moving = false; draggingHandle = false; moveSnapshot = null; }
    else if (ghost) CancelPlacement(); else if (selected) Select(null); else if (CurrentBoardwalk || CurrentHouse) ExitScope(); return;
   }
   if (key.zKey.wasPressedThisFrame && (key.leftCtrlKey.isPressed || key.rightCtrlKey.isPressed)) { Undo(); return; }
   if (key.qKey.wasPressedThisFrame) Rotate(-15); if (key.eKey.wasPressedThisFrame) Rotate(15);
   if (key.deleteKey.wasPressedThisFrame) DeleteSelected();
   if (ghost) { if (!draggingPalette) { UpdatePlacement(pointer); if (mouse.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject())) CommitPlacement(); } return; }
   if (draggingHandle) {
    if (mouse.leftButton.isPressed) {
     var before = selected.transform.localToWorldMatrix; var rotation = selected.transform.rotation; handleChanged = positionHandles.Drag(pointer);
     if(selected.canPlaceOnWater && positionHandles.IsMoving && FindSurface(pointer,false,selected,out var surface,out var waterId,out var waterOwner)) {
      var p=selected.transform.position;p.y=surface.y;
      if(!string.IsNullOrEmpty(waterId) && waterWorld && !waterWorld.TryHeight(waterId,p,out _))p=surface;
      selected.transform.position=p;selected.waterSurfaceId=waterId;
      if(waterOwner && waterOwner.kind=="house"){selected.ownerId=waterOwner.id;selected.level=BuildingLevel.Outdoor;}
     }
     MoveHouseMembers(selected, before, rotation);
    }
    if (mouse.leftButton.wasReleasedThisFrame) { if (handleChanged || selected && selected.waterSurfaceId!=moveStartWaterId) { PushHistory(moveSnapshot); Changed?.Invoke(); } positionHandles.End(); draggingHandle = false; moveSnapshot = null; }
    return;
   }
   if (mouse.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject())) {
    if (selected && positionHandles && positionHandles.Begin(pointer)) { draggingHandle = true; handleChanged = false;moveStartWaterId=selected.waterSurfaceId; moveSnapshot = JsonUtility.ToJson(CaptureDocument()); return; }
    var hits = Physics.RaycastAll(sceneCamera.ScreenPointToRay(pointer), 3000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance)); BuildingItem hitItem = null;
    foreach (var hit in hits) {
     var item = hit.collider.GetComponentInParent<BuildingItem>();
     if (CurrentBoardwalk) { if (item && items.ContainsKey(item.id) && CurveBelongsToScope(item)) { hitItem = item; break; } continue; }
     if (CurrentHouse) { if (item && items.ContainsKey(item.id) && item.ownerId == CurrentHouse.id && item.level == CurrentLevel) { hitItem = item; break; } continue; }
     if (item && items.ContainsKey(item.id)) { if (!string.IsNullOrEmpty(item.ownerId) && items.TryGetValue(item.ownerId, out var owner) && owner && owner.gameObject.activeInHierarchy) item = owner; hitItem = item; break; }
     if (hit.collider) break;
    }
    if (hitItem && lastHouseId == hitItem.id && Time.unscaledTime - lastHouseClick < .4f) {
     if (!CurrentHouse && hitItem.kind == "house") { Select(hitItem); EnterSelectedHouse(); lastHouseId = null; return; }
     if (hitItem.GetComponent<BuildingCurve>()) { Select(hitItem); StartCurveEdit(); lastHouseId = null; return; }
    }
    lastHouseId = hitItem && (hitItem.kind == "house" || hitItem.GetComponent<BuildingCurve>()) ? hitItem.id : null; lastHouseClick = Time.unscaledTime;
    Select(hitItem); if (selected) {
     moving = true; moveHeight = selected.transform.position.y; moveOffset = Vector3.zero;
     moveStart = selected.transform.position; moveStartWaterId=selected.waterSurfaceId;moveSnapshot = JsonUtility.ToJson(CaptureDocument());
     var plane = new Plane(Vector3.up, new Vector3(0, moveHeight, 0)); var ray = sceneCamera.ScreenPointToRay(pointer);
     if (plane.Raycast(ray, out float t)) moveOffset = selected.transform.position - ray.GetPoint(t);
    }
   }
   if (moving && selected && mouse.leftButton.isPressed) {
    var plane = new Plane(Vector3.up, new Vector3(0, moveHeight, 0)); var ray = sceneCamera.ScreenPointToRay(pointer);
    if(selected.canPlaceOnWater && FindSurface(pointer,false,selected,out var surface,out var waterId,out var waterOwner)) {
     var target=surface+new Vector3(moveOffset.x,0,moveOffset.z);
     if(!string.IsNullOrEmpty(waterId) && waterWorld && !waterWorld.TryHeight(waterId,target,out _))target=surface;
     selected.transform.position=target;selected.waterSurfaceId=waterId;
     if(waterOwner && waterOwner.kind=="house"){selected.ownerId=waterOwner.id;selected.level=BuildingLevel.Outdoor;}
    } else if (plane.Raycast(ray, out float t) && !selected.canPlaceOnWater) { var before = selected.transform.localToWorldMatrix; var rotation = selected.transform.rotation; selected.transform.position = ray.GetPoint(t) + moveOffset; MoveHouseMembers(selected, before, rotation); }
   }
   if (moving && mouse.leftButton.wasReleasedThisFrame) { if (selected && ((selected.transform.position - moveStart).sqrMagnitude > .000001f || selected.waterSurfaceId!=moveStartWaterId)) { PushHistory(moveSnapshot); Changed?.Invoke(); } moving = false; moveSnapshot = null; }
  }
  void AlignWaterItem(BuildingItem item) { if(item && item.canPlaceOnWater && waterWorld && !string.IsNullOrEmpty(item.waterSurfaceId) && waterWorld.TryHeight(item.waterSurfaceId,item.transform.position,out float height)){var p=item.transform.position;p.y=height;item.transform.position=p;} }
  bool FindSurface(Vector2 pointer, bool house, BuildingItem prototype, out Vector3 position,out string waterId,out BuildingItem waterOwner) {
   waterId=null;waterOwner=null;
   var ray = sceneCamera.ScreenPointToRay(pointer);
   if (house) { var plane = new Plane(Vector3.up, new Vector3(0, 1.1f, 0)); if (plane.Raycast(ray, out float t)) { position = ray.GetPoint(t); return true; } }
   else {
    var hits = Physics.RaycastAll(ray, 3000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
    bool found=false;float best=3000;position=Vector3.zero;
    foreach (var hit in hits) { if(prototype && hit.transform.IsChildOf(prototype.transform))continue; if (hit.normal.y > .55f) { position = hit.point;best=hit.distance;found=true;break; } }
    if(prototype && prototype.canPlaceOnWater && waterWorld && waterWorld.Raycast(ray,best,out var waterPoint,out _,out var candidate,out var owner)){position=waterPoint;waterId=candidate;waterOwner=owner;if(owner && owner.kind=="pool" && items.TryGetValue(owner.ownerId??"",out var poolHouse))waterOwner=poolHouse;return true;}
    return found;
   }
   position = Vector3.zero; return false;
  }
  bool Save() {
   if (string.IsNullOrEmpty(savePath)) return false;
   if (loadFailed) { helpLabel.text = "原有建造存档读取失败，请检查存档后重试"; return false; }
   RefreshCurveBranches();
   var doc = CaptureDocument();
   try {
    var temp = savePath + ".tmp"; File.WriteAllText(temp, JsonUtility.ToJson(doc, true));
    if (File.Exists(savePath)) File.Replace(temp, savePath, savePath + ".bak"); else File.Move(temp, savePath);
    return true;
   } catch (Exception error) { helpLabel.text = "保存失败：" + error.Message; Debug.LogException(error); return false; }
  }
  Document CaptureDocument() {
   var doc = new Document();
   foreach (var pair in items) {
    var item = pair.Value; if (!item) continue;
    sourceHouses.TryGetValue(item.id, out var source);
    var curve = item.GetComponent<BuildingCurve>();
    var poolRegion=item.kind=="pool" ? item.GetComponentInChildren<BuildingWaterRegion>(true) : null;
    doc.items.Add(new Record { id = item.id, kind = item.kind, ownerId = item.ownerId, sourceHouseId = source, displayName = item.name, waterSurfaceId=item.canPlaceOnWater?item.waterSurfaceId:null, poolLegacyPath=poolRegion?poolRegion.legacyHousePath:null, level = item.level, created = created.Contains(item.id), deleted = deleted.Contains(item.id), position = item.transform.position, rotation = item.transform.rotation, scale = item.transform.localScale, curve = curve ? curve.CopyData() : null });
   }
   return doc;
  }
  void Load() {
   if (!File.Exists(savePath)) return;
   try {
    var doc = JsonUtility.FromJson<Document>(File.ReadAllText(savePath));
    if (doc == null || doc.version != 4 || doc.items == null) throw new InvalidDataException("Invalid building save");
    var ids = new HashSet<string>();
    foreach (var record in doc.items) {
     if (record == null || string.IsNullOrEmpty(record.id) || !ids.Add(record.id)) throw new InvalidDataException("Invalid building item ID");
     if (record.created && !items.ContainsKey(record.id) && (FindCatalog(record.kind) == null || !FindCatalog(record.kind).prefab)) throw new InvalidDataException("Missing building prefab: " + record.kind);
     if (!string.IsNullOrEmpty(record.sourceHouseId) && (!items.TryGetValue(record.sourceHouseId, out var source) || !source || !source.initiallyInLayout || source.kind != "house")) throw new InvalidDataException("Missing original house: " + record.sourceHouseId);
     if (!record.created && !items.ContainsKey(record.id)) throw new InvalidDataException("Missing original building item: " + record.id);
    }
    ApplyDocument(doc);
   } catch (Exception error) { loadFailed = true; Debug.LogError("Could not read building save: " + error.Message); }
  }
  void ApplyDocument(Document doc) {
    var present = new HashSet<string>(); foreach (var record in doc.items) present.Add(record.id);
    foreach (var id in new List<string>(created)) {
     if (present.Contains(id)) continue;
     if (items.TryGetValue(id, out var obsolete) && obsolete) { obsolete.gameObject.SetActive(false); Destroy(obsolete.gameObject); }
     items.Remove(id); created.Remove(id); sourceHouses.Remove(id); deleted.Remove(id);
    }
    deleted.Clear();
    foreach (var record in doc.items) {
     if (string.IsNullOrEmpty(record.id)) continue;
     if (!items.TryGetValue(record.id, out var item) && record.created) {
      var entry = FindCatalog(record.kind); if (entry == null || !entry.prefab) { Debug.LogWarning("Missing building prefab: " + record.kind); continue; }
      GameObject template = entry.prefab;
      if (!string.IsNullOrEmpty(record.sourceHouseId) && items.TryGetValue(record.sourceHouseId, out var source) && source) template = source.gameObject;
      var obj = Instantiate(template, root); item = obj.GetComponent<BuildingItem>(); if (!item) item = obj.AddComponent<BuildingItem>();
      item.id = record.id; item.kind = record.kind; item.initiallyInLayout = false; items.Add(item.id, item); created.Add(item.id);
     }
     if (!item) continue;
     if (record.created) created.Add(record.id);
     if (!string.IsNullOrEmpty(record.sourceHouseId)) sourceHouses[record.id] = record.sourceHouseId; else sourceHouses.Remove(record.id);
     item.ownerId = record.ownerId; item.level = record.level;
     item.waterSurfaceId=item.canPlaceOnWater?record.waterSurfaceId:null;
     if(item.kind=="pool"){var region=item.GetComponentInChildren<BuildingWaterRegion>(true);if(region)region.legacyHousePath=record.poolLegacyPath;}
     if (!string.IsNullOrEmpty(record.displayName)) item.name = record.displayName;
     item.transform.SetPositionAndRotation(record.position, record.rotation); item.transform.localScale = record.scale;
     var curve = item.GetComponent<BuildingCurve>(); if (curve && record.curve != null) curve.SetData(record.curve);
     item.gameObject.SetActive(!record.deleted);
     if (record.deleted) deleted.Add(record.id);
    }
    if (IsEditing && wallsHidden) SetWallsHidden(true);
  }
 }
}
