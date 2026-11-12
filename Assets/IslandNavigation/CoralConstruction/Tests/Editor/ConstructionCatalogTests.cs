using System.Linq;
using CoralConstruction.Scene;
using NUnit.Framework;
using UnityEditor;

namespace CoralConstruction.Tests {
 public sealed class ConstructionCatalogTests {
  [Test] public void VillaIsCatalogItemWithLabelsAndAnEntrance(){
   var catalog=AssetDatabase.LoadAssetAtPath<ConstructionCatalog>("Assets/IslandNavigation/CoralConstruction/Content/ConstructionCatalog.asset");Assert.IsNotNull(catalog);catalog.Validate();Assert.IsTrue(catalog.TryGetItem("seaview-villa",out var item));Assert.AreEqual("海景别墅",item.DisplayName);Assert.IsTrue(item.HasTag("房屋"));Assert.IsTrue(catalog.WithTag("海景").Contains(item));Assert.IsNotNull(item.Prefab);var entrance=item.Prefab.GetComponent<HouseEntrance>();Assert.IsNotNull(entrance);Assert.IsTrue(entrance.TryGetLocalPose(out _));
  }
 }
}
