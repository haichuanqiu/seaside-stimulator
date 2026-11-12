using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation {
 public sealed class IslandHierarchyUI : MonoBehaviour {
  public GameObject panel;
  public RectTransform content;
  public Button rowTemplate;
  public Text status;
  public GameObject houseDetails;
  public Text houseName;
  public Text houseIncome;
  public Text houseFloors;
  public GameObject generalDetails;
  public Text generalText;
  IslandHierarchy hierarchy;
  readonly List<GameObject> rows = new List<GameObject>();
  readonly HashSet<string> expanded = new HashSet<string>();
  LineRenderer outline;
  Material outlineMaterial;

  public void Bind(IslandHierarchy value) {
   if (hierarchy) hierarchy.SelectionChanged -= ShowDetails;
   hierarchy = value;
   if (hierarchy) hierarchy.SelectionChanged += ShowDetails;
   expanded.Clear();
   if (hierarchy) foreach (var node in hierarchy.Nodes) if (node.type == IslandNodeType.Region || node.type == IslandNodeType.Group) expanded.Add(node.id);
   ClearRows(); ClearOutline(); panel.SetActive(false);
  }
  public void Toggle() {
   if (panel.activeSelf) { Hide(); return; }
   panel.SetActive(true); Rebuild();
  }
  public void Hide() { if (panel) panel.SetActive(false); ClearOutline(); }
  void OnDestroy() { if (hierarchy) hierarchy.SelectionChanged -= ShowDetails; if (outline) Destroy(outline.gameObject); if (outlineMaterial) Destroy(outlineMaterial); }
  void ClearRows() { foreach (var row in rows) if (row) Destroy(row); rows.Clear(); }
  void Rebuild() {
   ClearRows(); houseDetails.SetActive(false); generalDetails.SetActive(false);
   if (!hierarchy) { status.text = "此方案尚未配置层级"; content.sizeDelta = new Vector2(0, 1); return; }
   status.text = "点击对象查看详情";
   AddChildren("", 0, new HashSet<string>());
   content.sizeDelta = new Vector2(0, Mathf.Max(1, rows.Count * 36));
   if (hierarchy.Selected != null) ShowDetails(hierarchy.Selected);
  }
  void AddChildren(string parentId, int depth, HashSet<string> visited) {
   foreach (var node in hierarchy.ChildrenOf(parentId)) {
    if (string.IsNullOrEmpty(node.id) || !visited.Add(node.id)) continue;
    var row = Instantiate(rowTemplate, content); row.gameObject.SetActive(true);
    var rect = (RectTransform)row.transform; rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(0, 1);
    rect.anchoredPosition = new Vector2(0, -rows.Count * 36); rect.sizeDelta = new Vector2(0, 33);
    var label = row.GetComponentInChildren<Text>();
    label.text = new string('　', depth) + Marker(node) + TypeName(node.type) + "  " + node.displayName;
    string id = node.id; row.onClick.AddListener(() => Choose(id)); rows.Add(row.gameObject);
    if (!expanded.Contains(node.id)) continue;
    if (node.type == IslandNodeType.House) {
     foreach (var level in hierarchy.HouseLevels(node.id)) AddNodeWithChildren(level, depth + 1, visited);
    } else AddChildren(node.id, depth + 1, visited);
   }
  }
  void AddNodeWithChildren(IslandHierarchyNode node, int depth, HashSet<string> visited) {
   if (string.IsNullOrEmpty(node.id) || !visited.Add(node.id)) return;
   var row = Instantiate(rowTemplate, content); row.gameObject.SetActive(true);
   var rect = (RectTransform)row.transform; rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(0, 1);
   rect.anchoredPosition = new Vector2(0, -rows.Count * 36); rect.sizeDelta = new Vector2(0, 33);
   row.GetComponentInChildren<Text>().text = new string('　', depth) + Marker(node) + TypeName(node.type) + "  " + node.displayName;
   string id = node.id; row.onClick.AddListener(() => Choose(id)); rows.Add(row.gameObject);
   if (expanded.Contains(node.id)) AddChildren(node.id, depth + 1, visited);
  }
  string Marker(IslandHierarchyNode node) => hierarchy.ChildrenOf(node.id).Count == 0 ? "  " : expanded.Contains(node.id) ? "▼ " : "▶ ";
  void Choose(string id) {
   var node = hierarchy.Find(id); if (node == null) return;
   if (hierarchy.ChildrenOf(id).Count > 0) { if (!expanded.Add(id)) expanded.Remove(id); }
   hierarchy.Select(id); Rebuild();
  }
  static string TypeName(IslandNodeType type) {
   switch (type) { case IslandNodeType.Region: return "[区]"; case IslandNodeType.Group: return "[组合]"; case IslandNodeType.House: return "[房屋]"; case IslandNodeType.HouseLevel: return "[楼层]"; default: return "[物品]"; }
  }
  void ShowDetails(IslandHierarchyNode node) {
   ShowOutline(node.sceneObject);
   bool isHouse = node.type == IslandNodeType.House;
   houseDetails.SetActive(isHouse); generalDetails.SetActive(!isHouse);
   if (isHouse) {
    houseName.text = node.displayName + "  ·  房屋";
    houseIncome.text = "房屋基础收入   $ " + node.incomePerMinute.ToString("N0") + " / 分钟";
    var levels = hierarchy.HouseLevels(node.id); var names = new List<string>();
    foreach (var level in levels) names.Add(level.displayName);
    houseFloors.text = "房屋层级\n" + string.Join("  /  ", names) + "\n\n在左侧选择楼层可查看其内容。";
   } else {
    var parent = hierarchy.Find(node.parentId);
    generalText.text = node.displayName + "\n\n类型  " + TypeName(node.type) + "\n\n所属  " + (parent != null ? parent.displayName : "方案") + "\n\n直接下级  " + hierarchy.ChildrenOf(node.id).Count;
   }
  }
  void ClearOutline() { if (outline) outline.enabled = false; }
  void ShowOutline(Transform target) {
   if (!target || !panel.activeInHierarchy) { ClearOutline(); return; }
   var renderers = target.GetComponentsInChildren<Renderer>();
   var bounds = new Bounds(); bool found = false;
   foreach (var renderer in renderers) {
    if (!renderer.enabled) continue;
    if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds);
   }
   if (!found) { ClearOutline(); return; }
   if (!outline) {
    var shader = Shader.Find("Sprites/Default"); if (!shader) return;
    var go = new GameObject("Hierarchy Selection Outline"); outline = go.AddComponent<LineRenderer>();
    outlineMaterial = new Material(shader); outline.material = outlineMaterial;
    outline.startColor = outline.endColor = new Color(1f, .78f, .15f); outline.startWidth = outline.endWidth = .08f;
    outline.useWorldSpace = true; outline.positionCount = 16;
   }
   bounds.Expand(.15f); var a = bounds.min; var b = bounds.max;
   var points = new[] { new Vector3(a.x,a.y,a.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,a.y,b.z),new Vector3(a.x,a.y,b.z),new Vector3(a.x,a.y,a.z),
    new Vector3(a.x,b.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,b.y,b.z),
    new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,a.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,b.y,a.z) };
   outline.SetPositions(points); outline.enabled = true;
  }
 }
}
