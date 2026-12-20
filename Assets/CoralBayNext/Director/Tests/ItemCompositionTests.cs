using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class ItemCompositionTests
    {
        const string Root = "Assets/CoralBayNext/";
        static BuildingItemDefinition Definition(string path) =>
            AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(Root+"Runtime/SpecialItems/"+path+".asset");

        [Test]
        public void MaterialCardKeepsLocalBindingsAfterInstantiation()
        {
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/UI/HouseBuilding/HouseEditPanel.prefab");
            var button = panel.GetComponentInChildren<HouseMaterialPalette>(true).materialCardTemplate;
            var copy = UnityEngine.Object.Instantiate(button);
            try
            {
                var card = copy.GetComponent<HouseMaterialCard>();
                Assert.IsTrue(card.face.transform.IsChildOf(copy.transform));
                Assert.IsTrue(card.sample.transform.IsChildOf(copy.transform));
                Assert.IsTrue(card.label.transform.IsChildOf(copy.transform));
                Assert.AreSame(card.sample,card.hint.icon);
                Assert.AreSame(card.label,card.hint.caption);
                Assert.AreNotSame(card.face,card.sample);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy.gameObject); }
        }

        [Test]
        public void ShapeEditRefitsOnlyUnmodifiedAttachments()
        {
            var basin = Definition("PrivatePool/pool-basin").CreateNode();
            basin.id = "pool";
            var doc = new BuildingDocument { nodes = { basin } };
            PoolAssembly.Split(doc,basin,"fitted");
            var fitted = (ItemNode)doc.Require("fitted");
            var moved = (ItemNode)fitted.Copy();
            moved.id = "manual";
            moved.transform.position += Vector3.forward;
            var original = fitted.transform.position;
            var manual = moved.transform.position;
            doc.nodes.Add(moved);
            basin.EditShape(doc, () => basin.dimensions = new Vector3(2,1,1));
            Assert.AreNotEqual(original, fitted.transform.position);
            Assert.AreEqual(manual, moved.transform.position);
        }

        [Test]
        public void PlainChairDoesNotPersistUnrelatedState()
        {
            var chair = Definition("UnderseaRestaurant/restaurant-chair");
            var seat = chair.CreateNode();
            seat.id = "seat";
            Assert.IsEmpty(seat.Parts);
            var store = new BuildingStore("unused", id => id == chair.id);
            var json = store.Encode(new BuildingDocument { nodes = { seat } });
            StringAssert.DoesNotContain("parts",json);
            StringAssert.DoesNotContain("waterLevel",json);
            StringAssert.DoesNotContain("openings",json);
            seat.AddPart(new PoolPart());
            Assert.IsFalse(chair.AcceptsSavedNode(null,seat,null));
        }

        [Test]
        public void AllAuthoredItemsRoundTripWithTheirOwnParts()
        {
            var definitions = AssetDatabase.FindAssets("t:BuildingItemDefinition",new[]{Root+"Runtime/SpecialItems"})
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>).ToArray();
            Assert.IsNotEmpty(definitions);
            var store = new BuildingStore("unused", _ => true);
            foreach (var definition in definitions)
            {
                var item = definition.CreateNode();
                item.id = "sample";
                var document = store.Decode(store.Encode(new BuildingDocument { nodes = { item } }));
                var copy = (ItemNode)document.Require(item.id);
                CollectionAssert.AreEqual(item.Parts.Select(ItemParts.Key),copy.Parts.Select(ItemParts.Key),definition.id);
                Assert.IsTrue(definition.AcceptsSavedNode(document,copy,null),definition.id);
                foreach (var part in item.Parts)
                    Assert.IsFalse(copy.Parts.Contains(part));
            }
        }

        [Test]
        public void PoolEditDoesNotMutateUndoSnapshotOrPrefabDefaults()
        {
            var definition = Definition("PrivatePool/pool-basin");
            var basin = definition.CreateNode();
            basin.id = "pool";
            basin.RequirePart<PoolPart>().shape = PlatformOutline.Rectangle();
            Assert.Throws<InvalidOperationException>(() => basin.AddPart(new PlatformPart()));
            var session = new BuildingSession(new BuildingDocument { nodes = { basin } }, _ => true);
            PoolPart Current() => ((ItemNode)session.Document.Require("pool")).RequirePart<PoolPart>();
            session.Execute("edit", doc => {
                var part = ((ItemNode)doc.Require("pool")).RequirePart<PoolPart>();
                part.waterLevel = 0;
                part.shape.Split(0,0,.5f);
            });
            var edited = Current().shape;
            session.Undo();
            Assert.AreEqual(PoolAssembly.DefaultWaterLevel,Current().waterLevel);
            Assert.AreNotSame(edited,Current().shape);
            Assert.IsFalse(PlatformOutline.SameShape(edited,Current().shape));
            session.Redo();
            Assert.AreEqual(0,Current().waterLevel);
            Assert.IsNull(definition.CreateNode().RequirePart<PoolPart>().shape);
        }

        [Test]
        public void CurtainFollowsCopiedWindowAndReleasesWhenWindowIsDeleted()
        {
            var window = Definition("VillaWindow/villa-window").CreateNode();
            var curtain = Definition("VillaWindow/villa-window-curtain").CreateNode();
            Assert.IsInstanceOf<CurtainFixtureDefinition>(Definition("VillaWindow/villa-window"));
            window.id = "window";
            curtain.id = "curtain";
            curtain.dimensions = Vector3.one * 2;
            curtain.RequirePart<CurtainPart>().windowId = window.id;
            var copy = (ItemNode)BuildingSession.CopyWithIds(curtain,new Dictionary<string,string> {
                [curtain.id] = "other", [window.id] = "host"
            });
            Assert.AreEqual("host",copy.RequirePart<CurtainPart>().windowId);
            var session = new BuildingSession(new BuildingDocument { nodes = { window, curtain } }, _ => true);
            ItemNode Current() => (ItemNode)session.Document.Require(curtain.id);
            session.Delete(window.id);
            Assert.IsNull(Current().RequirePart<CurtainPart>().windowId);
            Assert.AreEqual(Vector3.one,Current().dimensions);
            session.Undo();
            Assert.AreEqual("window",Current().RequirePart<CurtainPart>().windowId);
        }

        [Test]
        public void RecoveryNeverConvertsAnOldLayoutIntoAnEmptyIsland()
        {
            var store = new BuildingStore("unused", _ => true);
            Assert.Throws<InvalidDataException>(() => store.DecodeSaved(@"{""documentId"":""old"",""version"":1,""nodes"":[]}"));
            Assert.Throws<InvalidDataException>(() => store.DecodeSaved(@"{""version"":1,""nodes"":["));
            Assert.Throws<InvalidDataException>(() => store.DecodeSaved(@"{""nodes"":[]}"));
        }

        [Test]
        public void EveryStartingIslandUsesCurrentSchema()
        {
            var store = new BuildingStore("unused", _ => true);
            var files = Directory.GetFiles(Root+"Data/ArrivalIslands","*-layout.json");
            Assert.IsNotEmpty(files);
            foreach (var file in files)
            {
                var doc = store.Decode(File.ReadAllText(file));
                Assert.AreEqual(BuildingDocument.CurrentVersion,doc.version,file);
                Assert.AreEqual(doc.nodes.Count,store.DecodeSaved(store.Encode(doc)).nodes.Count,file);
            }
        }

        [TestCase("SeaPlatform/undersea-platform",true)]
        [TestCase("SeaPlatform/sea-platform",false)]
        [TestCase("HouseEntrance/house-entrance",true)]
        public void OnlyDryItemsActivateTheirAuthoredVolume(string path,bool expected)
        {
            var definition = Definition(path);
            var instance = UnityEngine.Object.Instantiate(definition.prefab);
            try
            {
                var air = instance.GetComponentInChildren<PlatformAir>(true);
                var volume = air.GetComponentInChildren<WalkDryVolume>(true);
                air.ApplyItem(definition.CreateNode());
                Assert.AreEqual(expected,volume.gameObject.activeSelf);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        [Test]
        public void UnpaidAncestorSuppressesVisibilityAndIncomeTogether()
        {
            var catalog = ScriptableObject.CreateInstance<BuildingItemCatalog>();
            var house = ScriptableObject.CreateInstance<HouseDefinition>();
            try
            {
                house.id = "income";
                house.incomePerMinute = 7;
                catalog.Register(house);
                var world = new BuildingWorldData(new[] { catalog },null);
                var root = new GroupNode { id = "root" };
                var child = new HouseNode { id = "unit", parentId = root.id, definitionId = house.id };
                var doc = new BuildingDocument { nodes = { root,child } };
                var pending = new HashSet<string> { root.id };
                var completed = new CompletedLayout(doc,pending.Contains);
                Assert.IsFalse(completed.Includes(child.id));
                Assert.AreEqual(0,world.FacilityIncomePerMinute(doc,pending.Contains));
                pending.Clear();
                Assert.IsTrue(completed.Includes(child.id));
                Assert.AreEqual(house.incomePerMinute,world.FacilityIncomePerMinute(doc,pending.Contains));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(house);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ShippedHousesHaveOneConfiguredContainerAndFoundation()
        {
            var guids = AssetDatabase.FindAssets("t:HouseDefinition",new[]{Root+"Runtime/SpecialItems"});
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<HouseDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(definition.defaultBlock,definition.id);
                Assert.IsTrue(definition.foundation.Includes<PlatformPart>(),definition.id);
                Assert.IsTrue(definition.contentPrefab.GetComponent<HouseView>(),definition.id);
                Assert.AreEqual(1,definition.contentPrefab.GetComponents<HouseRoomConnectivity>().Length,definition.id);
            }
        }

        [Test]
        public void BoatAndMarinaHaveAuthoredInteractionAnchors()
        {
            var prefabs = AssetDatabase.FindAssets("t:Prefab",new[]{Root+"Prefabs/Yacht"})
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
            var marinas = prefabs.Select(p => p.GetComponent<YachtMarina>()).Where(m => m).ToArray();
            Assert.GreaterOrEqual(marinas.Length, 2);
            foreach (var marina in marinas) Assert.IsTrue(marina.Berth, marina.name);
            Assert.IsTrue(prefabs.Select(p=>p.GetComponent<YachtView>()).Single(v=>v).HasControls);
        }
    }
}
