using CoralConstruction.Core;
using NUnit.Framework;
using UnityEngine;

namespace CoralConstruction.Tests {
 public sealed class EndpointHouseTests {
  [TestCase(0f)][TestCase(87f)][TestCase(225f)]
  public void EntranceExactlyMatchesEndpointAndFacesPath(float yaw){
   var endpoint=new Vector3(12,3,-8);var outward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
   var entrance=new HouseEntrancePose(new Vector3(1.3f,.4f,-2.7f),Quaternion.Euler(0,37,0));
   Assert.IsTrue(HouseEndpointPlacement.TryCalculate(endpoint,outward,entrance,1.7f,out var placement));
   var actual=placement.Position+placement.Rotation*(entrance.position*placement.Scale);var forward=placement.Rotation*entrance.rotation*Vector3.forward;
   Assert.Less(Vector3.Distance(endpoint,actual),.0001f);Assert.Less(Vector3.Angle(forward,-outward),.001f);
  }
  [Test] public void InvalidDirectionOrScaleIsRejected(){var e=new HouseEntrancePose(Vector3.zero,Quaternion.identity);Assert.IsFalse(HouseEndpointPlacement.TryCalculate(Vector3.zero,Vector3.up,e,1,out _));Assert.IsFalse(HouseEndpointPlacement.TryCalculate(Vector3.zero,Vector3.forward,e,0,out _));}
  [Test] public void PlaceAndBindIsOneUndoableOperation(){
   var doc=new ConstructionDocument();var path=new ConstructionNode("path",null,"","path",NodeKind.Path,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.Add(path);
   var house=new ConstructionNode("house",null,"house-preset","house",NodeKind.House,LevelKind.None,0,new Vector3(5,0,2),Quaternion.identity,Vector3.one);var history=new ConstructionHistory(doc);int changes=0;doc.Changed+=()=>changes++;
   history.Execute(new PlaceHouseAtEndpointCommand(path,false,house));Assert.AreEqual(1,changes);Assert.IsTrue(doc.TryGet("path",out var bound));Assert.AreEqual("house",bound.EndHouseId);Assert.IsTrue(doc.TryGet("house",out _));
   Assert.Throws<System.InvalidOperationException>(()=>new PlaceHouseAtEndpointCommand(bound,false,house));history.Undo();Assert.IsFalse(doc.TryGet("house",out _));Assert.IsTrue(doc.TryGet("path",out var free));Assert.IsNull(free.EndHouseId);history.Redo();Assert.IsTrue(doc.TryGet("path",out var rebound));Assert.AreEqual("house",rebound.EndHouseId);
   var restored=ConstructionJson.Read(ConstructionJson.Write(doc));Assert.IsTrue(restored.TryGet("path",out var saved));Assert.AreEqual("house",saved.EndHouseId);
  }
  [Test] public void RemovingHouseDetachesPathAndUndoRestoresLink(){
   var doc=new ConstructionDocument();var path=new ConstructionNode("p",null,"","p",NodeKind.Path,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);var house=new ConstructionNode("h",null,"","h",NodeKind.House,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);doc.ReplaceAll(new[]{path.WithHouseAtEndpoint(true,"h"),house});var history=new ConstructionHistory(doc);history.Execute(new RemoveSubtreeCommand("h"));Assert.IsTrue(doc.TryGet("p",out var free));Assert.IsNull(free.StartHouseId);history.Undo();Assert.IsTrue(doc.TryGet("p",out var linked));Assert.AreEqual("h",linked.StartHouseId);
  }
 }
}
