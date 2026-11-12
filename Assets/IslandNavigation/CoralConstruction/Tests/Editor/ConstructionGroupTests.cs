using System;
using System.Collections.Generic;
using System.Linq;
using CoralConstruction.Core;
using CoralConstruction.Scene;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralConstruction.Tests {
 public sealed class ConstructionGroupTests {
  [Test] public void GroupPlacementCopiesLayoutButKeepsItemIds(){
   var prefab=new GameObject("chair");var chair=ScriptableObject.CreateInstance<ConstructionItem>();var group=ScriptableObject.CreateInstance<ConstructionItem>();var template=ScriptableObject.CreateInstance<ConstructionGroupTemplate>();var catalog=ScriptableObject.CreateInstance<ConstructionCatalog>();
   try{
    Configure(chair,"chair",NodeKind.Object,prefab,null);Configure(group,"set",NodeKind.Group,null,template);
    var t=new SerializedObject(template);var a=t.FindProperty("parts");a.arraySize=1;var p=a.GetArrayElementAtIndex(0);p.FindPropertyRelative("id").stringValue="a";p.FindPropertyRelative("parentId").stringValue="";p.FindPropertyRelative("item").objectReferenceValue=chair;p.FindPropertyRelative("name").stringValue="chair";p.FindPropertyRelative("position").vector3Value=Vector3.right;p.FindPropertyRelative("rotation").quaternionValue=Quaternion.identity;p.FindPropertyRelative("scale").vector3Value=Vector3.one;t.ApplyModifiedPropertiesWithoutUndo();
    var c=new SerializedObject(catalog);var items=c.FindProperty("items");items.arraySize=2;items.GetArrayElementAtIndex(0).objectReferenceValue=chair;items.GetArrayElementAtIndex(1).objectReferenceValue=group;c.ApplyModifiedPropertiesWithoutUndo();
    var doc=new ConstructionDocument();var history=new ConstructionHistory(doc);var placement=new ConstructionItemPlacement(doc,history,catalog);var root=placement.Place(group,null,Vector3.right*10,Quaternion.identity,Vector3.one);
    Assert.IsTrue(doc.TryGet(root,out var label));Assert.AreEqual("",label.AssetId);Assert.AreEqual(Vector3.zero,label.LocalPosition);var placed=doc.ChildrenOf(root).Single();Assert.AreEqual("chair",placed.AssetId);Assert.AreEqual(new Vector3(11,0,0),placed.LocalPosition);
    p.FindPropertyRelative("position").vector3Value=Vector3.right*99;t.ApplyModifiedPropertiesWithoutUndo();Assert.AreEqual(new Vector3(11,0,0),doc.ChildrenOf(root).Single().LocalPosition);
    new ConstructionActions(doc,history).TransformGroup(root,Matrix4x4.Translate(Vector3.forward*3));Assert.AreEqual(new Vector3(11,0,3),doc.ChildrenOf(root).Single().LocalPosition);history.Undo();Assert.AreEqual(new Vector3(11,0,0),doc.ChildrenOf(root).Single().LocalPosition);history.Undo();Assert.AreEqual(0,doc.Count);
   }finally{UnityEngine.Object.DestroyImmediate(prefab);UnityEngine.Object.DestroyImmediate(chair);UnityEngine.Object.DestroyImmediate(group);UnityEngine.Object.DestroyImmediate(template);UnityEngine.Object.DestroyImmediate(catalog);}
  }
  [Test] public void OrdinaryGroupsRejectTransformAndAsset(){var doc=new ConstructionDocument();Assert.Throws<InvalidOperationException>(()=>doc.Add(new ConstructionNode("g",null,"prefab","g",NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one)));Assert.Throws<InvalidOperationException>(()=>doc.Add(new ConstructionNode("g",null,"","g",NodeKind.Group,LevelKind.None,0,Vector3.right,Quaternion.identity,Vector3.one)));}
  [Test] public void GroupSerializationStoresOnlyIdentityParentAndName(){var doc=new ConstructionDocument();doc.Add(new ConstructionNode("g",null,"","group",NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one));var json=ConstructionJson.Write(doc);Assert.IsFalse(json.Contains("position"));Assert.IsFalse(json.Contains("assetId"));Assert.IsTrue(ConstructionJson.Read(json).TryGet("g",out _));}
  static void Configure(ConstructionItem item,string id,NodeKind kind,GameObject prefab,ConstructionGroupTemplate template){var s=new SerializedObject(item);s.FindProperty("id").stringValue=id;s.FindProperty("displayName").stringValue=id;s.FindProperty("kind").enumValueIndex=(int)kind;s.FindProperty("prefab").objectReferenceValue=prefab;s.FindProperty("groupTemplate").objectReferenceValue=template;s.ApplyModifiedPropertiesWithoutUndo();}
 }
}
