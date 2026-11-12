using CoralConstruction.Core;
using CoralConstruction.Scene;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace CoralConstruction.Tests {
 public sealed class ConstructionSceneViewTests {
  static ConstructionNode Node(string id,string parent,Vector3 p)=>new ConstructionNode(id,parent,"",id,NodeKind.Object,LevelKind.None,0,p,Quaternion.identity,Vector3.one);
  [Test] public void ProjectsHierarchyAndReparentWithoutLosingSurvivingObjects(){
   var root=new GameObject("projection");try{var view=root.AddComponent<ConstructionSceneView>();var document=new ConstructionDocument();document.Add(Node("a",null,new Vector3(10,0,0)));document.Add(Node("b","a",new Vector3(2,0,0)));view.Bind(document,null);Assert.IsTrue(view.TryGetView("b",out var child));Assert.AreEqual(new Vector3(12,0,0),child.position);document.TryGet("b",out var b);document.Update(b.WithParent(null,new Vector3(3,0,0),Quaternion.identity,Vector3.one));document.RemoveSubtree("a");Assert.IsTrue(view.TryGetView("b",out var still));Assert.AreSame(child,still);Assert.AreEqual(new Vector3(3,0,0),still.position);}finally{Object.DestroyImmediate(root);}
  }
  [Test] public void BoundPathFollowsHouseEntranceWhenHouseMoves(){
   var root=new GameObject("root");var housePrefab=new GameObject("house");var pathPrefab=new GameObject("path");var catalog=ScriptableObject.CreateInstance<ConstructionCatalog>();
   try{
    var marker=housePrefab.AddComponent<HouseEntrance>();var anchor=new GameObject("entrance").transform;anchor.SetParent(housePrefab.transform,false);anchor.localPosition=Vector3.forward*2;var markerData=new SerializedObject(marker);markerData.FindProperty("entrance").objectReferenceValue=anchor;markerData.ApplyModifiedPropertiesWithoutUndo();
    var path=pathPrefab.AddComponent<ConstructionPathEndpoints>();var start=new GameObject("start").transform;var end=new GameObject("end").transform;start.SetParent(pathPrefab.transform,false);end.SetParent(pathPrefab.transform,false);end.localPosition=Vector3.forward*4;var pathData=new SerializedObject(path);pathData.FindProperty("start").objectReferenceValue=start;pathData.FindProperty("end").objectReferenceValue=end;pathData.ApplyModifiedPropertiesWithoutUndo();
    var houseItem=ScriptableObject.CreateInstance<ConstructionItem>();var pathItem=ScriptableObject.CreateInstance<ConstructionItem>();ConfigureItem(houseItem,"house",housePrefab);ConfigureItem(pathItem,"path",pathPrefab);typeof(ConstructionCatalog).GetField("items",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(catalog,new List<ConstructionItem>{houseItem,pathItem});
    var houseNode=new ConstructionNode("house",null,"house","house",NodeKind.House,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);var pathNode=new ConstructionNode("path",null,"path","path",NodeKind.Path,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one,endHouseId:"house");var doc=new ConstructionDocument();doc.ReplaceAll(new[]{houseNode,pathNode});var view=root.AddComponent<ConstructionSceneView>();view.Bind(doc,catalog);Assert.IsTrue(view.TryGetView("path",out var projected));var projectedPath=projected.GetComponentInChildren<ConstructionPathEndpoints>();Assert.IsTrue(projectedPath.TryGet(false,out var initial,out _));Assert.AreEqual(new Vector3(0,0,2),initial);
    doc.Update(houseNode.WithTransform(new Vector3(7,0,0),Quaternion.identity,Vector3.one));Assert.IsTrue(projectedPath.TryGet(false,out var moved,out _));Assert.AreEqual(new Vector3(7,0,2),moved);
   }finally{Object.DestroyImmediate(root);Object.DestroyImmediate(housePrefab);Object.DestroyImmediate(pathPrefab);Object.DestroyImmediate(catalog);}
  }
  static void ConfigureItem(ConstructionItem item,string id,GameObject prefab){var data=new SerializedObject(item);data.FindProperty("id").stringValue=id;data.FindProperty("displayName").stringValue=id;data.FindProperty("prefab").objectReferenceValue=prefab;data.ApplyModifiedPropertiesWithoutUndo();}
 }
}
