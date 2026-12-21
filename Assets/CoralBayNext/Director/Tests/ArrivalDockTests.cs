using System;
using System.IO;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using CoralBayNext.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class ArrivalDockTests
    {
        [Test]
        public void OnlySlowLargeLayoutsUseTheVoyage()
        {
            Assert.IsFalse(ArrivalPolicy.ShouldSail(0, 1, 0));
            Assert.IsFalse(ArrivalPolicy.ShouldSail(199, 1, .1f));
            Assert.IsFalse(ArrivalPolicy.ShouldSail(1000, .1, .01f));
            Assert.IsFalse(ArrivalPolicy.ShouldSail(1000, .3, .4f));
            Assert.IsTrue(ArrivalPolicy.ShouldSail(200, .3, .1f));
            Assert.IsTrue(ArrivalPolicy.ShouldSail(1600, .4, .2f));
            Assert.IsFalse(ArrivalPolicy.ShouldSail(1600, 2, .75f));
        }

        [Test]
        public void DefaultKeepsPlacementOrderThroughRepackingAndDeletion()
        {
            var data = new IslandMetadata();
            data.ReconcileDocks(new[] { "first", "second", "third" });
            Assert.AreEqual("first", data.defaultDockId);
            data.ReconcileDocks(new[] { "third", "second", "first" });
            Assert.AreEqual("first", data.defaultDockId);
            data.ReconcileDocks(new[] { "third", "second" });
            Assert.AreEqual("second", data.defaultDockId);
            data.ReconcileDocks(Array.Empty<string>());
            Assert.IsEmpty(data.defaultDockId);
        }

        [Test]
        public void MetadataRoundTripsWithoutModifyingLayoutOrOtherIslands()
        {
            var folder = Path.Combine(Path.GetTempPath(), "DockTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new IslandMetadataStore(folder, "reef");
                var data = store.Read();
                data.ReconcileDocks(new[] { "berth" });
                store.Save(data);
                var other = new IslandMetadataStore(folder, "palm");
                Assert.IsEmpty(other.Read().dockOrder);
                Assert.Throws<InvalidOperationException>(() => other.Save(data));
                Assert.AreEqual("berth", new IslandMetadataStore(folder, "reef").Read().defaultDockId);
                Assert.IsFalse(Directory.Exists(Path.Combine(folder, "BuildingLayouts")));
                Assert.Throws<ArgumentException>(() => new IslandMetadataStore(folder, "../reef"));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [TestCase(0, 0)]
        [TestCase(-9, 6)]
        [TestCase(6, 1)]
        [TestCase(3, -15)]
        public void ShallowOrUnknownBedBlocksTheEntireApproach(int x, int z)
        {
            Assert.IsTrue(DockClearance.Fits((a, b) => 2f, 2f));
            Assert.IsFalse(DockClearance.Fits((a, b) => a == x && b == z ? 1.99f : 8f, 2f));
            Assert.IsFalse(DockClearance.Fits((a, b) => a == x && b == z ? float.NaN : 8f, 2f));
        }

        [Test]
        public void RejectedPlacementDoesNotEnterHistoryOrSave()
        {
            var session = new BuildingSession(new BuildingDocument(), _ => true);
            var dock = new ItemNode { id = "dock", itemId = ArrivalDockDefinition.ItemId };
            session.ValidatePlacement += item =>
            {
                if (ArrivalDockDefinition.IsDock(item)) throw new InvalidOperationException("shallow");
            };
            Assert.Throws<InvalidOperationException>(() => session.EditLeaf(dock, true));
            Assert.Throws<InvalidOperationException>(() => session.AppendForSave(dock));
            Assert.Throws<InvalidOperationException>(() => session.EditAssembly(new BuildingNode[] { dock }, true));
            Assert.Throws<InvalidOperationException>(() => session.Execute("dock", d => d.nodes.Add(dock)));
            Assert.IsFalse(session.CanUndo);
            Assert.IsNull(session.PendingAppendId);
            Assert.IsEmpty(session.Document.nodes);
        }

        [Test]
        public void PierCanBeBuiltWithoutPurchasingOrSpawningAYacht()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var dock = catalog.FindDefinition(ArrivalDockDefinition.ItemId) as ArrivalDockDefinition;
            Assert.IsTrue(dock && dock.CanPlaceFromHandbook && dock.AllowsWaterPlacement && dock.icon);
            Assert.IsTrue(dock.prefab.GetComponent<YachtMarina>().Berth);
            var host = new GameObject("Endpoint menu test");
            try
            {
                CollectionAssert.Contains(catalog.Creatable, dock);
                Assert.IsTrue(host.AddComponent<HouseBuildingHandler>().CanAttachToBoardwalk(dock));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
            Assert.IsNull(dock.prefab.GetComponentInChildren<YachtView>(true));
            Assert.IsNotNull(Resources.Load<ArrivalVoyage>("CoralBayNext/ArrivalVoyage"));
            Assert.IsNotNull((catalog.FindDefinition("yacht-marina") as YachtDefinition).vesselPrefab);
        }
    }
}
