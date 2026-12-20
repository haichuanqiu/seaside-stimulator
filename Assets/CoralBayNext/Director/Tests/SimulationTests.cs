using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Simulation;
using NUnit.Framework;

namespace CoralBayNext.Director.Tests
{
    public sealed class SimulationTests
    {
        static readonly DateTime Start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        sealed class Layout : IConstructionLayout
        {
            readonly Dictionary<string, (string parent, int price)> nodes = new();
            public IEnumerable<string> Ids => nodes.Keys;
            public string ParentOf(string id) => nodes[id].parent;
            public ConstructionSpec Describe(string id) => new(id, nodes[id].price, true, true);

            public Layout(params (string id, string parent, int price)[] rows)
            {
                foreach (var row in rows) nodes.Add(row.id, (row.parent, row.price));
            }
        }

        sealed class Link : IBuildingLink
        {
            public string Id { get; }
            public string ParentId { get; }
            public Link(string id, string parent = null) { Id = id; ParentId = parent; }
        }

        [Test]
        public void HierarchyResolvesUnorderedChildrenAndRejectsBrokenLinks()
        {
            var root = new Link("room");
            var child = new Link("chair", "room");
            var tree = new BuildingHierarchy<Link>(new[] { child, root });
            tree.Validate((parent, item) => parent == root && item == child);
            Assert.Throws<InvalidOperationException>(() => tree.Validate((parent, item) => false));
            tree.Remove(root);
            Assert.Throws<InvalidOperationException>(() => tree.Validate((parent, item) => true));
            CollectionAssert.AreEquivalent(new[] { "room", "chair" }, tree.DescendantIds(new[] { "room" }));
            tree.Add(new Link("room", "chair"));
            Assert.Throws<InvalidOperationException>(() => tree.Validate((parent, item) => true));
        }

        [Test]
        public void HierarchyChecksDepthEvenWhenAncestorsWereAlreadyIndexed()
        {
            int limit = BuildingHierarchy<Link>.MaxDepth;
            var tree = new BuildingHierarchy<Link>(Enumerable.Range(0, limit)
                .Select(i => new Link(i.ToString(), i == 0 ? null : (i - 1).ToString())));
            tree.Validate((parent, item) => true);
            tree.Add(new Link("overflow", (limit - 1).ToString()));
            Assert.Throws<InvalidOperationException>(() => tree.Validate((parent, item) => true));
        }

        [Test]
        public void SimulationUsesNoEngineOrPresentationAssembly()
        {
            var references = typeof(ResortLedger).Assembly.GetReferencedAssemblies();
            Assert.IsFalse(references.Any(r => r.Name.StartsWith("Unity") || r.Name.StartsWith("CoralBayNext")));
        }

        [Test]
        public void PendingHousesMergeAndSplitWithoutDoubleCharging()
        {
            var ledger = new ResortLedger(1000, Start);
            ledger.SetPaused(true);
            var initial = new Layout(("A", null, 100), ("B", null, 50), ("C", "B", 5));
            var merged = new Layout(("A", null, 100), ("B", "A", 50), ("C", "B", 7));
            ledger.ApplyLayout("bay", Array.Empty<string>(), initial);
            Assert.AreEqual(2, ledger.Preview("bay", initial.Ids, merged).EditCost);
            Assert.AreEqual(2, ledger.Entries.Count());
            ledger.ApplyLayout("bay", initial.Ids, merged);
            Assert.AreEqual(157, ledger.Entries.Single().price);
            ledger.ApplyLayout("bay", merged.Ids, initial);
            Assert.AreEqual(2, ledger.Entries.Count());
            ledger.SetPaused(false);
            Assert.IsTrue(ledger.ProcessQueue());
            Assert.AreEqual(845, ledger.Wallet);
            Assert.IsFalse(ledger.IsPending("bay", "C"));
        }

        [Test]
        public void FastAndFullPreviewRefundOriginalPriceWithoutChangingBalance()
        {
            var ledger = new ResortLedger(100, Start);
            var original = new Layout(("chair", null, 25));
            ledger.ApplyLayout("bay", Array.Empty<string>(), original);
            var prior = ledger.Preview("bay", original.Ids, original);
            var index = new PlacementBudget(ledger, "bay");
            Assert.IsTrue(index.TryPreview("chair", 90, true, false, prior, out var refund));
            var full = ledger.Preview("bay", original.Ids, new Layout());
            Assert.AreEqual(full.EditCost, refund.EditCost);
            Assert.AreEqual(100, refund.ProjectedBalance);
            Assert.AreEqual(75, ledger.Wallet);
        }

        [Test]
        public void PendingOrdersInAnotherIslandBlockImmediatePlacement()
        {
            var ledger = new ResortLedger(100, Start);
            ledger.ApplyLayout("reef", Array.Empty<string>(), new Layout(("hotel", null, 120)));
            var plan = new Layout(("chair", null, 10));
            var preview = ledger.Preview("bay", Array.Empty<string>(), plan);
            Assert.IsFalse(preview.AllConstructed);
            Assert.IsFalse(new PlacementBudget(ledger, "bay").TryPreview("chair", 10, false, true,
                new ConstructionBudgetPreview(100, 0, true, false), out _));
            ledger.ApplyLayout("bay", Array.Empty<string>(), plan);
            Assert.IsTrue(ledger.IsPending("bay", "chair"));
            Assert.AreEqual(100, ledger.Wallet);
        }

        [Test]
        public void ChangingRatesSettlesPreviousPeriodAndPreservesFractionalIncome()
        {
            var ledger = new ResortLedger(0, Start);
            ledger.SetRate("bay", 3, Start);
            ledger.SetRate("bay", 2, Start.AddSeconds(30));
            ledger.Collect(new[] { "bay" }, Start.AddSeconds(90));
            Assert.AreEqual(3, ledger.Wallet);
            Assert.AreEqual(0.5, ledger.GetIsland("bay").Unclaimed);
        }
    }
}
