using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBay.Building {
 public sealed class BuildingNavigation : MonoBehaviour {
  public BuildingEditor editor;
  public Text title;
  public Text pageLabel;
  public Text levelLabel;
  public GameObject levelButtons;
  public Button enterButton;
  public Button backButton;
  public Button[] rows;
  int page;
  readonly List<BuildingItem> visible = new List<BuildingItem>();
  void Awake() { if (editor) { editor.Changed += Refresh; editor.NavigationChanged += Refresh; } }
  void OnDestroy() { if (editor) { editor.Changed -= Refresh; editor.NavigationChanged -= Refresh; } }
  void OnEnable() { Refresh(); }
  public void PreviousPage() { page = Mathf.Max(0, page - 1); Refresh(); }
  public void NextPage() { if ((page + 1) * rows.Length < visible.Count) page++; Refresh(); }
  public void Refresh() {
   if (!editor || rows == null || rows.Length == 0) return;
   var house = editor.CurrentHouse;
   var boardwalk = editor.CurrentBoardwalk;
   title.text = boardwalk ? "岛屿  ›  " + boardwalk.name.Replace("(Clone)", "") + "  ›  路径与分支" : house ? "岛屿  ›  " + house.name.Replace("(Clone)", "") + "  ›  " + LevelName(editor.CurrentLevel) : "岛屿  ›  物品";
   if (levelButtons) levelButtons.SetActive(house && !boardwalk);
   if (levelLabel && house) levelLabel.text = "当前：" + LevelName(editor.CurrentLevel) + "   ↻ 点击切换";
   if (backButton) backButton.gameObject.SetActive(house || boardwalk);
   if (enterButton) {
    bool enter = !boardwalk && editor.Selected && ((!house && editor.Selected.kind == "house") || editor.Selected.kind == "boardwalk");
    enterButton.gameObject.SetActive(enter); var text=enterButton.GetComponentInChildren<Text>(); if(text && enter)text.text=editor.Selected.kind=="boardwalk" ? "进入木栈道" : "进入选中房屋";
   }
   visible.Clear();
   foreach (var item in editor.Items) {
    if (!item || !item.gameObject.activeInHierarchy) continue;
    var curve=item.GetComponent<BuildingCurve>(); bool branch=curve && !string.IsNullOrEmpty(curve.data.parentId);
    if (boardwalk ? editor.CurveBelongsToScope(item) : house ? item.ownerId == house.id && item.level == editor.CurrentLevel && !branch : (item.kind == "house" || string.IsNullOrEmpty(item.ownerId)) && !branch) visible.Add(item);
   }
   visible.Sort((a,b) => { int depth=editor.CurveDepth(a).CompareTo(editor.CurveDepth(b)); return depth != 0 ? depth : string.Compare(a.name,b.name,System.StringComparison.Ordinal); });
   page = Mathf.Clamp(page, 0, Mathf.Max(0, (visible.Count - 1) / rows.Length));
   pageLabel.text = visible.Count == 0 ? "暂无物品" : (page + 1) + " / " + ((visible.Count + rows.Length - 1) / rows.Length);
   for (int i = 0; i < rows.Length; i++) {
    int index = page * rows.Length + i; bool show = index < visible.Count;
    rows[i].gameObject.SetActive(show); rows[i].onClick.RemoveAllListeners();
    if (!show) continue;
    var item = visible[index]; var label = rows[i].GetComponentInChildren<Text>();
    int depth=editor.CurveDepth(item);
    string name=boardwalk ? (depth==0 ? "主路径" : "分支 " + index) : item.name.Replace("(Clone)", "");
    if (label) label.text = (editor.Selected == item ? "●  " : "    ") + (boardwalk ? new string('　',Mathf.Min(3,depth)) : "") + name + (item.kind == "house" || item.kind == "boardwalk" && !boardwalk ? "  ›" : "");
    rows[i].onClick.AddListener(() => editor.SelectFromNavigation(item));
   }
  }
  static string LevelName(BuildingLevel level) => level == BuildingLevel.Outdoor ? "室外" : level == BuildingLevel.Roof ? "屋顶" : "一层";
 }
}
