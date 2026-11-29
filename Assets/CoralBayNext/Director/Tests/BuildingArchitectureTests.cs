using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class BuildingArchitectureTests
    {
        sealed class Handler : ISelectionEditor
        {
            public string NodeKind { get; }
            public string ContainerKind => null;
            public bool IsEditing => Bound != null;
            public BuildingNode Bound;
            public int Releases, Views;
            public Handler(string kind) { NodeKind = kind; }
            public void CreateView(BuildingNode node, GameObject root) => Views++;
            public void UpdateUI(BuildingNode selected, BuildingNode context) => Bound = context;
            public void ReleaseUI() { Bound = null; Releases++; }
            public void RefreshContext(BuildingNode selected, BuildingNode context) { }
            public void RefreshSelection(BuildingNode selected) { }
            public void RefreshActions(BuildingNode selected) { }
        }

        [Test]
        public void SelectingAChildKeepsItsParentContextAndReleasesOnlyUnusedEditors()
        {
            var groupEditor = new Handler("group");
            var itemEditor = new Handler("item");
            var other = new Handler("other");
            var editors = new BuildingEditorFactory<Handler>(new[] {groupEditor,itemEditor},other);
            var group = new GroupNode {id="g",name="Group"};
            var item = new ItemNode {id="i",name="Item",itemId="bed",parentId="g"};
            var doc = new BuildingDocument {nodes=new List<BuildingNode> {group,item}};
            Assert.IsFalse(editors.IsEditing);
            editors.CreateView(item,null);
            Assert.AreEqual(1,itemEditor.Views);
            Assert.IsNull(itemEditor.Bound);
            editors.Present(item,doc);
            Assert.AreSame(item,itemEditor.Bound);
            Assert.AreSame(group,groupEditor.Bound);
            editors.Present(group,doc);
            Assert.AreEqual(1,itemEditor.Releases);
            Assert.AreEqual(0,groupEditor.Releases);
            editors.Present(null,doc);
            Assert.AreEqual(1,groupEditor.Releases);
            Assert.IsFalse(editors.IsEditing);
        }

        [Test]
        public void ThousandsOfRegisteredTypesOnlyConstructTheRequestedEditor()
        {
            int count = 0;
            var factory = new BuildingEditorFactory<Handler>(Array.Empty<Handler>(),new Handler("item"));
            for (int i = 0; i < 10000; i++)
            {
                var kind = "type-" + i;
                factory.Register(kind,null,() => { count++; return new Handler(kind); });
            }
            Assert.IsTrue(factory.Registered("type-9999"));
            Assert.AreEqual(0,count);
            Assert.AreSame(factory.For("type-9999"),factory.For("type-9999"));
            Assert.AreEqual(1,count);
        }

        [Test]
        public void UnknownSavedTypeDropsItsChildrenAndKeepsTheOtherBranch()
        {
            const string json = @"{""version"":1,""documentId"":""partial-layout"",""nodes"":[{""id"":""keep"",""parentId"":"""",""name"":""Keep"",""type"":""group""},{""id"":""unknown"",""parentId"":"""",""name"":""Unsupported"",""type"":""unknown-test-kind""},{""id"":""child"",""parentId"":""unknown"",""name"":""Child"",""type"":""group""}]}";
            var store = new BuildingStore("unused",_=>true,reportRecovery:_=>{});
            CollectionAssert.AreEqual(new[] {"keep"},store.DecodeSaved(json).nodes.Select(n=>n.id));
        }

        [Test]
        public void ShippedIslandLayoutsRoundTripThroughTheRepositoryFormat()
        {
            var catalogs = new[] {"BuildingItemCatalog","HouseBlockCatalog"}.Select(name =>
                AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>($"Assets/CoralBayNext/Data/{name}.asset")).ToArray();
            foreach (var catalog in catalogs) catalog.Validate();
            var world = new BuildingWorldData(catalogs,() => System.Threading.Tasks.Task.CompletedTask);
            var store = world.Layouts.Open("catalog-round-trip-test");
            var paths = Directory.GetFiles("Assets/CoralBayNext/Data/ArrivalIslands","*-layout.json");
            Assert.IsNotEmpty(paths);
            foreach (var path in paths)
            {
                var original = store.Decode(File.ReadAllText(path));
                var restored = store.DecodeSaved(store.Encode(original));
                Assert.AreEqual(original.documentId,restored.documentId,path);
                CollectionAssert.AreEqual(original.nodes.Select(n=>n.id),restored.nodes.Select(n=>n.id),path);
            }
        }

        [TestCase("hanging-chair",1)]
        [TestCase("hammock",2)]
        public void SuspensionVariantsUseThePrefabWhenRestoringAnchors(string originalId,int supports)
        {
            var shipped = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var variant = UnityEngine.Object.Instantiate(shipped.Find(originalId));
            var catalog = ScriptableObject.CreateInstance<BuildingItemCatalog>();
            try
            {
                variant.id = "new-seat";
                catalog.Register(variant);
                var world = new BuildingWorldData(new[] {catalog},() => System.Threading.Tasks.Task.CompletedTask);
                var store = world.Layouts.Open("suspension-round-trip-test");
                var item = new ItemNode {id="seat",name="Seat",itemId=variant.id,hammockEnds=new HammockEnd[supports]};
                item.hammockEnds[0].worldPoint = Vector3.up;
                var doc = new BuildingDocument();
                doc.nodes.Add(item);
                var restored = (ItemNode)store.DecodeSaved(store.Encode(doc)).Require(item.id);
                Assert.AreEqual(supports,restored.hammockEnds.Length);
                Assert.AreEqual(Vector3.up,restored.hammockEnds[0].worldPoint);
                Assert.IsTrue(shipped.Find(originalId).CanReplaceWith(variant));
                item.hammockEnds = new HammockEnd[3-supports];
                Assert.IsFalse(variant.AcceptsSavedNode(doc,item,world.Find));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(variant);
            }
        }

        [Test]
        public void SavedLayoutRecoversWithoutAnEditorOrAnItemPrefab()
        {
            string folder=Path.Combine(Path.GetTempPath(),"CoralBay-layout-"+Guid.NewGuid().ToString("N"));
            try
            {
                string warning=null;
                var store = new BuildingStore(Path.Combine(folder,"layout.json"),_=>true,
                    (_,node)=>node.id!="broken",message=>warning=message);
                var layout = new BuildingDocument();
                layout.nodes.Add(new GroupNode {id="keep", name="Keep"});
                layout.nodes.Add(new GroupNode {id="broken",name="Broken"});
                layout.nodes.Add(new GroupNode {id="dependent",name="Dependent",parentId="broken"});
                store.Save(layout);
                var recovered=store.Load();
                CollectionAssert.AreEqual(new[] {"keep"},recovered.nodes.Select(node=>node.id));
                Assert.IsNotNull(warning);
                Assert.AreEqual(layout.documentId,recovered.documentId);
            }
            finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
        }
    }
}
