using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralBay.IslandNavigation {
 public enum IslandNodeType { Region, Group, House, HouseLevel, Item }
 public enum HouseLevelType { Outdoor, Floor, Roof }

 [Serializable]
 public sealed class IslandHierarchyNode {
  public string id;
  public string parentId;
  public string displayName;
  public IslandNodeType type;
  public Transform sceneObject;
  [Min(0)] public int incomePerMinute;
  public HouseLevelType levelType;
  [Min(1)] public int floorNumber = 1;
 }

 public sealed class IslandHierarchy : MonoBehaviour {
  [SerializeField] List<IslandHierarchyNode> nodes = new List<IslandHierarchyNode>();
  readonly List<IslandHierarchyNode> runtimeNodes = new List<IslandHierarchyNode>();
  public IReadOnlyList<IslandHierarchyNode> Nodes => nodes;
  public IslandHierarchyNode Selected { get; private set; }
  public event Action<IslandHierarchyNode> SelectionChanged;

  public IslandHierarchyNode Find(string id) => nodes.Find(node => node.id == id) ?? runtimeNodes.Find(node => node.id == id);
  public List<IslandHierarchyNode> ChildrenOf(string parentId) {
   var result = nodes.FindAll(node => node.parentId == parentId && (!node.sceneObject || node.sceneObject.gameObject.activeSelf));
   result.AddRange(runtimeNodes.FindAll(node => node.parentId == parentId && (!node.sceneObject || node.sceneObject.gameObject.activeSelf)));
   return result;
  }
  public void SetRuntimeNodes(IEnumerable<IslandHierarchyNode> values) {
   string selectedId = Selected?.id; runtimeNodes.Clear();
   if (values != null) runtimeNodes.AddRange(values);
   if (!string.IsNullOrEmpty(selectedId)) Selected = Find(selectedId);
  }
  public List<IslandHierarchyNode> HouseLevels(string houseId) {
   var levels = ChildrenOf(houseId).FindAll(node => node.type == IslandNodeType.HouseLevel);
   levels.Sort((a, b) => LevelOrder(a).CompareTo(LevelOrder(b)));
   return levels;
  }
  static int LevelOrder(IslandHierarchyNode node) {
   if (node.levelType == HouseLevelType.Outdoor) return int.MinValue;
   if (node.levelType == HouseLevelType.Roof) return int.MaxValue;
   return Mathf.Max(1, node.floorNumber);
  }
  public int TotalIncomePerMinute() {
   int income = 0;
   foreach (var node in nodes) if (node.type == IslandNodeType.House && (!node.sceneObject || node.sceneObject.gameObject.activeInHierarchy)) income += Mathf.Max(0, node.incomePerMinute);
   foreach (var node in runtimeNodes) if (node.type == IslandNodeType.House) income += Mathf.Max(0, node.incomePerMinute);
   return income;
  }
  public bool Select(string id) {
   var node = Find(id);
   if (node == null) return false;
   Selected = node; SelectionChanged?.Invoke(node); return true;
  }
 }
}
