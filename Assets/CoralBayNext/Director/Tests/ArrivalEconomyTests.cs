using CoralBayNext.Simulation;
using System;
using System.IO;
using System.Linq;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class ArrivalEconomyTests
    {
        const string DirectoryPath="Assets/CoralBayNext/Data/ArrivalIslands/";
        readonly DateTime now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
        string folder;
        BuildingWorldData buildings;
        ArrivalIslandDefinition starter, next;
        EconomyManager economy;

        [SetUp]
        public void SetUp()
        {
            folder=Path.Combine(Path.GetTempPath(),"CoralBayNext-"+Guid.NewGuid().ToString("N"));
            buildings=new BuildingWorldData(Array.Empty<BuildingItemCatalog>(),()=>System.Threading.Tasks.Task.CompletedTask);
            // Synthetic islands use empty layouts. The economy file is independent of the active game.
            starter=Island(480000);next=Island(505000);
            Open();
        }
        ArrivalIslandDefinition Island(int price)
        {
            var island=ScriptableObject.CreateInstance<ArrivalIslandDefinition>();
            island.islandId=Guid.NewGuid().ToString("N");
            island.purchasePrice=price;
            island.layoutSave=new TextAsset("{\"version\":2,\"documentId\":\"test\",\"nodes\":[]}");
            return island;
        }
        void Open()=>economy=new EconomyManager(Path.Combine(folder,"Economy.json"),500000,new[]{starter,next},buildings,now,false);
        [TearDown]
        public void TearDown()
        {
            economy?.Dispose();
            foreach(var island in new[]{starter,next})
                if(island){UnityEngine.Object.DestroyImmediate(island.layoutSave);UnityEngine.Object.DestroyImmediate(island);}
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }

        [Test]
        public void ConstructionQueueKeepsPendingPartsWithoutStoringLabels()
        {
            var ledger = new IslandEconomy(Path.Combine(folder, "queue.json"), 0, now);
            ledger.AddGroup("island", new System.Collections.Generic.List<ConstructionPart> {
                new ConstructionPart { nodeId = "seat", definitionId = "chair", price = 120 }
            });
            string saved = ledger.Capture();
            StringAssert.DoesNotContain("\"name\"", saved);
            ledger.Restore(saved);
            var entry = ledger.Entries.Single();
            Assert.IsTrue(entry.pending);
            Assert.AreEqual(120, entry.price);
            Assert.AreEqual("chair", entry.parts.Single().definitionId);
        }

        [Test]
        public void PurchasesAndPublicationSurviveReloadExactlyOnce()
        {
            Assert.That(economy.TryPurchase(next.islandId,now),Is.False);
            Assert.That(economy.Wallet,Is.EqualTo(500000));
            Assert.That(economy.TryPurchase(starter.islandId,now),Is.True);
            Assert.That(economy.PublishOnce(starter.islandId,"photo/first",27300,1820,13,now),Is.True);
            economy.Dispose();Open();
            Assert.That(economy.Owns(starter.islandId),Is.True);
            Assert.That(economy.TryPurchase(starter.islandId,now),Is.False);
            Assert.That(economy.PublishOnce(starter.islandId,"photo/first",27300,1820,13,now),Is.False);
            Assert.That(economy.Wallet,Is.EqualTo(47300));
            Assert.That(economy.GetIsland(starter.islandId).Views,Is.EqualTo(1820));
            Assert.That(economy.GetIsland(starter.islandId).Bookings,Is.EqualTo(13));
        }

        [Test]
        public void FailedPurchaseRollsBackWalletAndOwnership()
        {
            // A directory at the staging-file path fails before the atomic replace.
            string obstacle=Path.Combine(folder,"Economy.json.tmp");
            Directory.CreateDirectory(obstacle);
            Assert.That(()=>economy.TryPurchase(starter.islandId,now),Throws.Exception);
            Assert.That(economy.Wallet,Is.EqualTo(500000));
            Assert.That(economy.Owns(starter.islandId),Is.False);
            Directory.Delete(obstacle);
            Assert.That(economy.TryPurchase(starter.islandId,now),Is.True);
        }

        [Test]
        public void OpeningCatalogFundsTheNextIsland()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<ArrivalIslandCatalog>(DirectoryPath+"IslandCatalog.asset");
            var first=catalog.islands.Single(i=>i.purchasePrice<=500000);
            Assert.That(first.islandId,Is.EqualTo("postmark"));
            var pages=new[]{"first-cottage","parasol-sunset","sea-window"}.Select(id=>AssetDatabase.LoadAssetAtPath<InspirationDefinition>("Assets/CoralBayNext/Data/Inspiration/"+id+".asset")).ToArray();
            Assert.That(pages.Length,Is.EqualTo(3));
            Assert.That(pages.All(p=>p && p.photoCheckerPrefab is PostcardPhotoChecker),Is.True);
            int balance=500000-first.purchasePrice+pages.Sum(p=>p.publicationIncome)-2000;
            Assert.That(catalog.islands.Any(i=>i!=first&&i.purchasePrice<=balance),Is.True);
        }
    }
}
