using CoralConstruction.Core;
using CoralConstruction.Scene;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CoralConstruction.Tests {
 public sealed class EndpointHousePanelTests {
  sealed class HouseWithFloor : HouseGroupBehavior {
   public override void PlanPlacement(ConstructionGroupPlacementContext c){base.PlanPlacement(c);c.AddNode(new ConstructionNode(ConstructionNode.NewId(),c.Id,"","一层",NodeKind.Level,LevelKind.Floor,1,Vector3.zero,Quaternion.identity,Vector3.one));}
  }
  [Test] public void EndpointPanelUsesRegisteredHousePlacementAndUndo(){
   var scene=new GameObject("test scene");var ui=new GameObject("ui");var panelObject=new GameObject("panel");panelObject.transform.SetParent(ui.transform,false);
   var housePrefab=new GameObject("house");var pathPrefab=new GameObject("path");var houseItem=ScriptableObject.CreateInstance<ConstructionItem>();var pathItem=ScriptableObject.CreateInstance<ConstructionItem>();var catalog=ScriptableObject.CreateInstance<ConstructionCatalog>();
   try{
    var anchor=new GameObject("entrance").transform;anchor.SetParent(housePrefab.transform,false);anchor.localPosition=Vector3.back;var entrance=housePrefab.AddComponent<HouseEntrance>();var e=new SerializedObject(entrance);e.FindProperty("entrance").objectReferenceValue=anchor;e.ApplyModifiedPropertiesWithoutUndo();
    var endpoints=pathPrefab.AddComponent<ConstructionPathEndpoints>();var first=new GameObject("start").transform;var last=new GameObject("end").transform;first.SetParent(pathPrefab.transform,false);last.SetParent(pathPrefab.transform,false);last.localPosition=Vector3.forward*5;var ep=new SerializedObject(endpoints);ep.FindProperty("start").objectReferenceValue=first;ep.FindProperty("end").objectReferenceValue=last;ep.ApplyModifiedPropertiesWithoutUndo();
    SetItem(houseItem,"villa",NodeKind.House,housePrefab);SetItem(pathItem,"walk",NodeKind.Path,pathPrefab);var c=new SerializedObject(catalog);var items=c.FindProperty("items");items.arraySize=2;items.GetArrayElementAtIndex(0).objectReferenceValue=houseItem;items.GetArrayElementAtIndex(1).objectReferenceValue=pathItem;c.ApplyModifiedPropertiesWithoutUndo();
    var dropdown=new GameObject("dropdown",typeof(RectTransform),typeof(Dropdown)).GetComponent<Dropdown>();dropdown.transform.SetParent(panelObject.transform,false);var button=new GameObject("confirm",typeof(RectTransform),typeof(Button)).GetComponent<Button>();button.transform.SetParent(panelObject.transform,false);var controller=ui.AddComponent<EndpointHousePanel>();var config=new SerializedObject(controller);config.FindProperty("panel").objectReferenceValue=panelObject;config.FindProperty("houseChoice").objectReferenceValue=dropdown;config.FindProperty("confirm").objectReferenceValue=button;config.ApplyModifiedPropertiesWithoutUndo();
    var doc=new ConstructionDocument();var path=new ConstructionNode("path",null,"walk","栈道",NodeKind.Path,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.Add(path);var history=new ConstructionHistory(doc);var view=scene.AddComponent<ConstructionSceneView>();view.Bind(doc,catalog);var registry=ConstructionGroupBehaviorRegistry.CreateDefault();registry.RegisterItem("villa",new HouseWithFloor());controller.Bind(doc,history,view,catalog,registry);controller.Open("path",false);Assert.IsTrue(panelObject.activeSelf);controller.Confirm();Assert.IsTrue(doc.TryGet("path",out var linked));Assert.IsNotNull(linked.EndHouseId);Assert.AreEqual(1,doc.LevelsOf(linked.EndHouseId).Count);history.Undo();Assert.IsTrue(doc.TryGet("path",out var free));Assert.IsNull(free.EndHouseId);
   }finally{Object.DestroyImmediate(ui);Object.DestroyImmediate(scene);Object.DestroyImmediate(housePrefab);Object.DestroyImmediate(pathPrefab);Object.DestroyImmediate(houseItem);Object.DestroyImmediate(pathItem);Object.DestroyImmediate(catalog);}
  }
  static void SetItem(ConstructionItem item,string id,NodeKind kind,GameObject prefab){var s=new SerializedObject(item);s.FindProperty("id").stringValue=id;s.FindProperty("displayName").stringValue=id;s.FindProperty("kind").enumValueIndex=(int)kind;s.FindProperty("prefab").objectReferenceValue=prefab;s.ApplyModifiedPropertiesWithoutUndo();}
 }
}
