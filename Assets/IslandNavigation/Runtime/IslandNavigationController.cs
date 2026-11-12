using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation {
 public sealed class IslandNavigationController : MonoBehaviour {
  [Serializable] public sealed class IslandState {
   public string id;
   public string name;
   public bool owned;
   public List<string> plans = new List<string>();
   public int activePlan;
  }
  [Serializable] sealed class SaveData {
   public int funds = 1328000;
   public string buildingProfileId;
   public List<IslandState> islands = new List<IslandState>();
  }
  public IslandDefinition[] definitions;
  public GameObject mainPage, mapPage, overviewPage;
  public Text fundsLabel, mapDetails, overviewTitle, overviewDetails, message, planLabel;
  public Button purchaseButton, overviewButton;
  public Text[] islandLabels;
  public IslandView islandView;
  SaveData data;
  int selected;
  bool buildingProfileReady = true;
  bool saveUnreadable;
  string SavePath => Path.Combine(Application.persistentDataPath, "coral-bay-island-navigation.json");

  void Awake() {
   var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" }, 18);
   foreach (var label in GetComponentsInChildren<Text>(true)) label.font = font;
   Load();
   ShowMain();
  }
  void Load() {
   try { if (File.Exists(SavePath)) { data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); if (data == null) throw new InvalidDataException("Invalid island save"); } }
   catch (Exception e) { saveUnreadable = true; Debug.LogWarning("Island save could not be read: " + e.Message); }
   if (data == null) data = new SaveData();
   if (data.islands == null) data.islands = new List<IslandState>();
   for (int i = 0; i < definitions.Length; i++) {
    var definition = definitions[i];
    if (data.islands.Exists(x => x.id == definition.id)) continue;
    data.islands.Add(new IslandState { id = definition.id, name = definition.displayName, owned = i == 0, plans = new List<string> { "方案 1" } });
   }
   if (string.IsNullOrEmpty(data.buildingProfileId)) { data.buildingProfileId = Guid.NewGuid().ToString("N"); buildingProfileReady = Save(); }
  }
  IslandState Current => data.islands.Find(x => x.id == definitions[selected].id);
  bool Save() {
   if (saveUnreadable) { if (message) message.text = "岛屿存档读取失败，请先检查存档"; return false; }
   try {
    string temp = SavePath + ".tmp"; File.WriteAllText(temp, JsonUtility.ToJson(data, true));
    if (File.Exists(SavePath)) File.Replace(temp, SavePath, SavePath + ".bak"); else File.Move(temp, SavePath);
    return true;
   }
   catch (Exception e) { Debug.LogError("Island save could not be written: " + e.Message); if (message) message.text = "保存失败，请检查存储权限"; return false; }
  }
  void Page(GameObject target) { if (islandView) islandView.Close(); mainPage.SetActive(target == mainPage); mapPage.SetActive(target == mapPage); overviewPage.SetActive(target == overviewPage); }
  public void ShowMain() { Page(mainPage); }
  public void ShowMap() { Page(mapPage); Refresh(); }
  public void ShowOverview() { if (!Current.owned) return; Page(overviewPage); Refresh(); }
  public void EnterIsland() {
   if (!Current.owned || !islandView || !definitions[selected].terrainPrefab) return;
   if (!buildingProfileReady && !(buildingProfileReady = Save())) return;
   Refresh();
   mainPage.SetActive(false); mapPage.SetActive(false); overviewPage.SetActive(false);
   islandView.Open(definitions[selected], Current.name, Current.plans[Current.activePlan], data.funds, data.buildingProfileId, Current.activePlan);
  }
  public void NewGame() { data = new SaveData { buildingProfileId = Guid.NewGuid().ToString("N") }; LoadDefaults(); selected = 0; buildingProfileReady = Save(); ShowMap(); }
  void LoadDefaults() { for (int i = 0; i < definitions.Length; i++) data.islands.Add(new IslandState { id = definitions[i].id, name = definitions[i].displayName, owned = i == 0, plans = new List<string> { "方案 1" } }); }
  public void SelectIsland(int index) { if (index < 0 || index >= definitions.Length) return; selected = index; Refresh(); }
  public void Purchase() {
   var state = Current; var definition = definitions[selected];
   if (state.owned) return;
   if (data.funds < definition.purchasePrice) { message.text = "资金不足"; return; }
   data.funds -= definition.purchasePrice; state.owned = true; Save(); Refresh();
  }
  public void Rename(string value) { if (!string.IsNullOrWhiteSpace(value)) { Current.name = value.Trim(); Save(); Refresh(); } }
  public void AddPlan() { Current.plans.Add("方案 " + (Current.plans.Count + 1)); Current.activePlan = Current.plans.Count - 1; Save(); Refresh(); }
  public void NextPlan() { if (Current.plans.Count == 0) Current.plans.Add("方案 1"); Current.activePlan = (Current.activePlan + 1) % Current.plans.Count; Save(); Refresh(); }
  void Refresh() {
   var state = Current; var definition = definitions[selected];
   if (state.plans == null || state.plans.Count == 0) state.plans = new List<string> { "方案 1" };
   state.activePlan = Mathf.Clamp(state.activePlan, 0, state.plans.Count - 1);
   fundsLabel.text = "集团资金   $ " + data.funds.ToString("N0");
   mapDetails.text = state.name + "\n\n" + definition.description + "\n\n地形  " + definition.terrainDescription + "\n\n" + (state.owned ? "已拥有" : "购买价格  $ " + definition.purchasePrice.ToString("N0"));
   overviewTitle.text = state.name;
   overviewDetails.text = "经营定位    精品 / 聚会\n\n地形    " + definition.terrainDescription + "\n\n基础收入    —\n宣传加成    —\n\n地形资源已配置";
   planLabel.text = "当前方案    " + state.plans[state.activePlan];
   purchaseButton.gameObject.SetActive(!state.owned); overviewButton.gameObject.SetActive(state.owned);
   for (int i = 0; i < islandLabels.Length && i < definitions.Length; i++) { var item = data.islands.Find(x => x.id == definitions[i].id); islandLabels[i].text = item.name + (item.owned ? "\n已拥有" : "\n未购买"); }
   message.text = "";
  }
 }
}
