using System;
using System.IO;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class BuildingSessionTests
    {
        static ItemNode Chair(string id, string parent = "") =>
            new ItemNode { id = id, parentId = parent, itemId = "chair" };

        static BuildingSession Session() => new BuildingSession(new BuildingDocument(), _ => true);

        [Test]
        public void ModelIsIndependentOfEditorAndPersistence()
        {
            var model = typeof(BuildingDocument).Assembly;
            Assert.AreNotEqual(model, typeof(BuildingStore).Assembly);
            var references = model.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            CollectionAssert.AreEquivalent(new[] { "CoralBayNext.Simulation" },
                references.Where(name => name.StartsWith("CoralBayNext.")));
            Assert.IsFalse(references.Any(name => name.StartsWith("UnityEditor")));
        }

        [Test]
        public void MixedHistorySurvivesRepeatedReplayAndBranching()
        {
            var session = Session();
            session.EditLeaf(Chair("one"), true);
            session.Execute("move", d => ((ItemNode)d.Require("one")).transform.position = Vector3.right);
            session.EditAssembly(new BuildingNode[] { new GroupNode { id="root" }, Chair("two","root") }, true);
            int saved = session.StateId;
            for (int i = 0; i < 3; i++)
            {
                session.Undo();
                session.Undo();
                Assert.AreEqual(Vector3.zero, session.Document.World("one").Position);
                session.Undo();
                Assert.IsEmpty(session.Document.nodes);
                session.Redo();
                session.Redo();
                session.Redo();
                Assert.AreEqual(saved, session.StateId);
                Assert.AreEqual(Vector3.right, session.Document.World("one").Position);
                Assert.AreEqual("two", session.Document.Children("root").Single().id);
            }
            session.Undo();
            session.Delete("one");
            Assert.IsFalse(session.CanRedo);
            Assert.IsEmpty(session.Document.nodes);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AutomaticCutAndPlacementShareOneUndo(bool assembly)
        {
            var session = Session();
            session.EditLeaf(Chair("fixture"), true);
            session.ClearHistory();
            if (assembly) session.EditAssembly(new BuildingNode[] { Chair("room") }, true);
            else session.EditLeaf(Chair("room"), true);
            session.ExecuteAutomatic("cut", d => d.RemoveSubtrees(new[] { "fixture" }), session.Revision);
            session.Undo();
            Assert.AreEqual("fixture", session.Document.nodes.Single().id);
            Assert.IsFalse(session.CanUndo);
            session.Redo();
            Assert.AreEqual("room", session.Document.nodes.Single().id);
        }

        [Test]
        public void FailedScopedEditAndAppendLeaveStateIntact()
        {
            var session = Session();
            session.EditLeaf(Chair("existing"), true);
            int before = session.StateId;
            Assert.Throws<InvalidOperationException>(() => session.WithUpdateScope("existing", () =>
                session.Execute("bad", d => d.nodes.Add(Chair("existing")))));
            Assert.IsNull(session.NodeUpdateScope);
            session.AppendForSave(Chair("pending"));
            Assert.Throws<InvalidOperationException>(() => session.Delete("existing"));
            Assert.Throws<InvalidOperationException>(() => session.Undo());
            Assert.IsTrue(session.RollbackAppend());
            Assert.AreEqual(before, session.StateId);
            Assert.IsNull(session.Document.Find("pending"));
            session.Undo();
            Assert.IsEmpty(session.Document.nodes);
        }

        [Test]
        public void ReverseOrderedDescendantsAndCyclesAreHandled()
        {
            var doc = new BuildingDocument();
            for (int i = 62; i >= 0; i--)
                doc.nodes.Add(new GroupNode { id = i.ToString(), parentId = i == 0 ? "" : (i-1).ToString() });
            doc.nodes.Add(Chair("leaf", "62"));
            doc.Validate(_ => true);
            doc.Require("0").parentId = "62";
            Assert.Throws<InvalidOperationException>(() => doc.Validate(_ => true));
            doc.RemoveSubtrees(new[] { "0", "20" });
            Assert.IsEmpty(doc.nodes);
        }

        [Test]
        public void CurrentLayoutRequiresItsHeaderAndBoardwalkFields()
        {
            var store = new BuildingStore("", _ => true);
            const string old = @"{""version"":1,""documentId"":""id"",""nodes"":[]}";
            Assert.Throws<InvalidDataException>(() => store.DecodeSaved(old));
            Assert.Throws<InvalidDataException>(() => store.Decode(old));
            Assert.Throws<InvalidDataException>(() => store.DecodeSaved(@"{""version"":2,""nodes"":[]}"));
            var path = new BoardwalkNode { id = "walk", definitionId = "boardwalk" };
            path.points.Add(BoardwalkPointData.Free(Vector3.zero));
            path.points.Add(BoardwalkPointData.Free(Vector3.right * 5));
            var json = store.Encode(new BuildingDocument { nodes = { path } });
            Assert.IsNotNull(store.Decode(json).Find("walk"));
            int start = json.IndexOf("\"anchorPhase\"", StringComparison.Ordinal);
            int end = json.IndexOf('}', start);
            string missing = json.Remove(json.LastIndexOf(',', start), end - json.LastIndexOf(',', start));
            Assert.Catch(() => store.Decode(missing));
        }

        [Test]
        public void QueuedWritesRespectSynchronousChangesAndIslandBoundaries()
        {
            var dir = Path.Combine(Path.GetTempPath(), "CoralBay-queue-" + Guid.NewGuid().ToString("N"));
            var queue = new LayoutWriteQueue();
            var path = Path.Combine(dir, "Economy.json");
            var finances = new IslandEconomy(path, 100, DateTime.UtcNow).Capture();
            var previous = new BuildingDocument();
            void Add(string id)
            {
                var node = Chair(id);
                queue.Enqueue(path, "first", previous, previous, finances, node, true);
                previous.ApplySavedItem(node, true);
            }
            try
            {
                Add("a");
                queue.Flush();
                queue.InvalidateReplica();
                previous.ApplySavedItem(Chair("sync"), true);
                for (int i = 0; i < 20; i++) Add("item" + i);
                queue.Enqueue(path, "first", previous, previous, finances, Chair("a"), false);
                queue.Enqueue(path, "second", previous, new BuildingDocument(), finances, null, false);
                queue.Flush();
                BuildingDocument Load(string id) => new BuildingStore(Path.Combine(dir, "BuildingLayouts", id + ".json"), _ => true).Load();
                var first = Load("first");
                Assert.AreEqual(21, first.nodes.Count);
                Assert.IsNotNull(first.Find("sync"));
                Assert.IsNull(first.Find("a"));
                Assert.IsEmpty(Load("second").nodes);
                Assert.IsFalse(ConstructionJournal.HasPending(path));
            }
            finally
            {
                queue.Flush();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
