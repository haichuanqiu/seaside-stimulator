using CoralConstruction.Core;
using CoralConstruction.Scene;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralConstruction.Tests {
 public sealed class ConstructionGroupBehaviorTests {
  sealed class CustomHouse : HouseGroupBehavior {
   public override ConstructionGroupDisplay Describe(ConstructionDocument doc,ConstructionNode node)=>new ConstructionGroupDisplay(node,true,"定制："+node.Name,false,null,null,doc.ChildrenOf(node.Id),"额外房屋信息");
   public override void PlanPlacement(ConstructionGroupPlacementContext context){base.PlanPlacement(context);context.AddNode(new ConstructionNode(ConstructionNode.NewId(),context.Id,"","一层",NodeKind.Level,LevelKind.Floor,1,Vector3.zero,Quaternion.identity,Vector3.one));}
  }
  [Test] public void DefaultGroupsSharePresentationContractButSelectDifferentDetails(){
   var doc=new ConstructionDocument();var group=new ConstructionNode("g",null,"","组合 A",NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);var house=new ConstructionNode("h",null,"villa","海景房",NodeKind.House,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.ReplaceAll(new[]{group,house});var registry=ConstructionGroupBehaviorRegistry.CreateDefault();var normal=registry.Describe(doc,group);var special=registry.Describe(doc,house);
   Assert.IsTrue(normal.ShowInTree);Assert.AreEqual("组合 A",normal.TreeName);Assert.IsTrue(normal.CanEnter);Assert.AreEqual("group",normal.DetailViewId);Assert.AreEqual("海景房",special.TreeName);Assert.IsTrue(special.CanEnter);Assert.AreEqual("house",special.DetailViewId);
  }
  [Test] public void RegisteredHouseOverridesBothDisplayAndPlacement(){
   var prefab=new GameObject("villa");var item=ScriptableObject.CreateInstance<ConstructionItem>();var catalog=ScriptableObject.CreateInstance<ConstructionCatalog>();
   try{var i=new SerializedObject(item);i.FindProperty("id").stringValue="villa";i.FindProperty("displayName").stringValue="海景房";i.FindProperty("kind").enumValueIndex=(int)NodeKind.House;i.FindProperty("prefab").objectReferenceValue=prefab;i.ApplyModifiedPropertiesWithoutUndo();var c=new SerializedObject(catalog);var a=c.FindProperty("items");a.arraySize=1;a.GetArrayElementAtIndex(0).objectReferenceValue=item;c.ApplyModifiedPropertiesWithoutUndo();
    var doc=new ConstructionDocument();var registry=ConstructionGroupBehaviorRegistry.CreateDefault();registry.Register(NodeKind.House,new CustomHouse());var history=new ConstructionHistory(doc);var placement=new ConstructionItemPlacement(doc,history,catalog,registry);var id=placement.Place(item,null,Vector3.right,Quaternion.identity,Vector3.one);Assert.IsTrue(doc.TryGet(id,out var house));var display=registry.Describe(doc,house);Assert.AreEqual("定制：海景房",display.TreeName);Assert.IsFalse(display.CanEnter);Assert.AreEqual(id,display.Group.Id);Assert.AreEqual("额外房屋信息",display.DetailData);Assert.AreEqual(1,doc.LevelsOf(id).Count);Assert.AreEqual(Vector3.right,house.LocalPosition);
    var path=new ConstructionNode("path",null,"","栈道",NodeKind.Path,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.Add(path);var plan=placement.Prepare(item,null,Vector3.forward,Quaternion.identity,Vector3.one);history.Execute(new PlaceHouseAtEndpointCommand(path,false,plan.RootId,plan.Nodes));Assert.AreEqual(1,doc.LevelsOf(plan.RootId).Count);Assert.IsTrue(doc.TryGet("path",out var linked));Assert.AreEqual(plan.RootId,linked.EndHouseId);history.Undo();Assert.IsFalse(doc.TryGet(plan.RootId,out _));Assert.IsTrue(doc.TryGet("path",out var free));Assert.IsNull(free.EndHouseId);
   }finally{Object.DestroyImmediate(prefab);Object.DestroyImmediate(item);Object.DestroyImmediate(catalog);}
  }
  [Test] public void NavigatorOpensOnlyConfiguredDetailsAndClosesWhenRemoved(){
   var go=new GameObject("host");var panel=new GameObject("panel");panel.transform.SetParent(go.transform,false);
   try{var view=panel.AddComponent<ConstructionTextGroupDetailView>();var host=go.AddComponent<ConstructionGroupDetailHost>();var s=new SerializedObject(host);var views=s.FindProperty("views");views.arraySize=1;views.GetArrayElementAtIndex(0).objectReferenceValue=view;s.ApplyModifiedPropertiesWithoutUndo();var doc=new ConstructionDocument();doc.Add(new ConstructionNode("g",null,"","组合",NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one));var registry=ConstructionGroupBehaviorRegistry.CreateDefault();using(var nav=new ConstructionGroupNavigator(doc,registry,host)){Assert.IsTrue(nav.Enter("g"));Assert.AreEqual("g",nav.CurrentGroupId);doc.RemoveSubtree("g");Assert.IsNull(nav.CurrentGroupId);Assert.IsFalse(panel.activeSelf);Assert.IsFalse(nav.Enter("missing"));}}
   finally{Object.DestroyImmediate(go);}
  }
  [Test] public void SpecificHouseCanOverrideItsTypeWithoutChangingOtherHouses(){
   var registry=ConstructionGroupBehaviorRegistry.CreateDefault();registry.RegisterItem("villa",new CustomHouse());var doc=new ConstructionDocument();var villa=new ConstructionNode("a",null,"villa","海景房",NodeKind.House,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);var other=new ConstructionNode("b",null,"other","普通房",NodeKind.House,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.ReplaceAll(new[]{villa,other});Assert.AreEqual("定制：海景房",registry.Describe(doc,villa).TreeName);Assert.AreEqual("普通房",registry.Describe(doc,other).TreeName);Assert.AreEqual("house",registry.Describe(doc,other).DetailViewId);
   var prefab=new GameObject("villa");var item=ScriptableObject.CreateInstance<ConstructionItem>();var catalog=ScriptableObject.CreateInstance<ConstructionCatalog>();try{var i=new SerializedObject(item);i.FindProperty("id").stringValue="villa";i.FindProperty("displayName").stringValue="海景房";i.FindProperty("kind").enumValueIndex=(int)NodeKind.House;i.FindProperty("prefab").objectReferenceValue=prefab;i.ApplyModifiedPropertiesWithoutUndo();var c=new SerializedObject(catalog);var a=c.FindProperty("items");a.arraySize=1;a.GetArrayElementAtIndex(0).objectReferenceValue=item;c.ApplyModifiedPropertiesWithoutUndo();var id=new ConstructionItemPlacement(doc,new ConstructionHistory(doc),catalog,registry).Place(item,null,Vector3.zero,Quaternion.identity,Vector3.one);Assert.AreEqual(1,doc.LevelsOf(id).Count);}finally{Object.DestroyImmediate(prefab);Object.DestroyImmediate(item);Object.DestroyImmediate(catalog);}
  }
 }
}
