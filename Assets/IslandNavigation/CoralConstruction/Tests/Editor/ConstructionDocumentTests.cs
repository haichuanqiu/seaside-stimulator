using System;
using System.Linq;
using CoralConstruction.Core;
using NUnit.Framework;
using UnityEngine;

namespace CoralConstruction.Tests {
 public sealed class ConstructionDocumentTests {
  static ConstructionNode Node(string id,string parent,NodeKind kind,LevelKind level=LevelKind.None,int floor=0)=>new ConstructionNode(id,parent,kind==NodeKind.Group?"":"asset",id,kind,level,floor,Vector3.zero,Quaternion.identity,Vector3.one);
  [Test] public void LevelsAreSortedAndDuplicateFloorsAreRejectedAtomically(){
   var doc=new ConstructionDocument();doc.Add(Node("house",null,NodeKind.House));doc.Add(Node("roof","house",NodeKind.Level,LevelKind.Roof));doc.Add(Node("floor2","house",NodeKind.Level,LevelKind.Floor,2));doc.Add(Node("outside","house",NodeKind.Level,LevelKind.Outdoor));doc.Add(Node("floor1","house",NodeKind.Level,LevelKind.Floor,1));
   CollectionAssert.AreEqual(new[]{"outside","floor1","floor2","roof"},doc.LevelsOf("house").Select(x=>x.Id));Assert.Throws<InvalidOperationException>(()=>doc.Add(Node("duplicate","house",NodeKind.Level,LevelKind.Floor,1)));Assert.AreEqual(5,doc.Count);
  }
  [Test] public void ParentCycleCannotChangeDocument(){var doc=new ConstructionDocument();var a=Node("a",null,NodeKind.Group);var b=Node("b","a",NodeKind.Group);doc.Add(a);doc.Add(b);Assert.Throws<InvalidOperationException>(()=>doc.Update(a.WithParent("b",Vector3.zero,Quaternion.identity,Vector3.one)));Assert.IsTrue(doc.TryGet("a",out var result));Assert.IsNull(result.ParentId);}
  [Test] public void SubtreeRemovalUndoRedoRestoresIdentityAndHierarchy(){var doc=new ConstructionDocument();var history=new ConstructionHistory(doc);var house=Node("h",null,NodeKind.House);var level=Node("l","h",NodeKind.Level,LevelKind.Outdoor);var chair=Node("c","l",NodeKind.Object);history.Execute(new AddNodeCommand(house));history.Execute(new AddNodeCommand(level));history.Execute(new AddNodeCommand(chair));history.Execute(new RemoveSubtreeCommand("h"));Assert.AreEqual(0,doc.Count);history.Undo();Assert.AreEqual(3,doc.Count);Assert.AreEqual("l",doc.ChildrenOf("h")[0].Id);history.Redo();Assert.AreEqual(0,doc.Count);}
  [Test] public void JsonRoundTripPreservesIdsParentAndLocalTransform(){var doc=new ConstructionDocument();doc.Add(Node("h",null,NodeKind.House));doc.Add(new ConstructionNode("obj","h","chair","chair",NodeKind.Object,LevelKind.None,0,new Vector3(2,3,4),Quaternion.Euler(0,90,0),Vector3.one));var loaded=ConstructionJson.Read(ConstructionJson.Write(doc));Assert.IsTrue(loaded.TryGet("obj",out var obj));Assert.AreEqual("h",obj.ParentId);Assert.AreEqual(new Vector3(2,3,4),obj.LocalPosition);Assert.AreEqual("chair",obj.AssetId);}
  [Test] public void BrokenImportDoesNotMutateExistingDocument(){var doc=new ConstructionDocument();doc.Add(Node("a",null,NodeKind.Group));Assert.Throws<InvalidOperationException>(()=>doc.ReplaceAll(new[]{Node("x","missing",NodeKind.Object)}));Assert.IsTrue(doc.TryGet("a",out _));Assert.AreEqual(1,doc.Count);}
  [Test] public void ActionsUndoAndSelectionTracksRemoval(){var doc=new ConstructionDocument();var history=new ConstructionHistory(doc);var actions=new ConstructionActions(doc,history);using(var selection=new ConstructionSelection(doc)){var id="chair";history.Execute(new AddNodeCommand(new ConstructionNode(id,null,"chair","椅子",NodeKind.Object,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one)));selection.Select(id);actions.Transform(id,Vector3.right,Quaternion.identity,Vector3.one);history.Undo();Assert.IsTrue(doc.TryGet(id,out var node));Assert.AreEqual(Vector3.zero,node.LocalPosition);actions.Delete(id);Assert.IsNull(selection.SelectedId);history.Undo();Assert.IsTrue(doc.TryGet(id,out _));}}
  [Test] public void ActionsRejectHistoryFromAnotherDocument(){var a=new ConstructionDocument();var b=new ConstructionDocument();Assert.Throws<ArgumentException>(()=>new ConstructionActions(a,new ConstructionHistory(b)));}
 }
}
