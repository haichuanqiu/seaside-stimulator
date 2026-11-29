using System;
using System.IO;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CoralBayNext.Director.Tests
{
    public sealed class InspirationLandmarkTests
    {
        [Test]
        public void RetakeMovesOneItemAndOnlyTheLayoutRestoresItsMarker()
        {
            string oldSlot = IslandSaveSlot.PreferenceKey("").TrimStart('.');
            string testSlot = "LandmarkTest-" + Guid.NewGuid().ToString("N");
            IslandSaveSlot.Select(testSlot);
            string folder = IslandSaveSlot.Root;
            var fixture = new GameObject("Landmark test");
            var island = ScriptableObject.CreateInstance<ArrivalIslandDefinition>();
            var catalog = ScriptableObject.CreateInstance<ArrivalIslandCatalog>();
            var items = ScriptableObject.CreateInstance<BuildingItemCatalog>();
            var photo = new Texture2D(2, 2);
            try
            {
                var editor = fixture.AddComponent<IslandBuildingEditor>();
                var shippedItems = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
                items.Register(shippedItems.Find("sunrise-landmark"));
                editor.catalog = items;
                var panel = new GameObject("Test controls", typeof(RectTransform));
                panel.transform.SetParent(fixture.transform);
                editor.ordinaryProperties = panel.AddComponent<BuildingPropertiesUI>();
                editor.status = panel.AddComponent<Text>();
                editor.inventoryPanel = editor.replacePanel = panel;
                island.islandId = "test-island";
                island.initiallyOwned = true;
                island.layoutSave = new TextAsset("{\"version\":1,\"documentId\":\"test\",\"nodes\":[]}");
                catalog.islands.Add(island);
                editor.globalEconomy = fixture.AddComponent<GlobalEconomyManager>();
                editor.globalEconomy.Initialize(catalog, editor.WorldData, 500);
                void OpenEmpty() => editor.LoadIslandAsync(island, fixture.transform, new BuildingDocument()).GetAwaiter().GetResult();
                OpenEmpty();
                var placement = new IslandItemPlacement { definition = editor.catalog.Find("sunrise-landmark"),
                    position = new Vector3(12, 1, 4), yaw = 45f };
                var save = new InspirationSave(island.islandId);
                const string task = "beach-sunrise";
                save.Confirm(task, photo, Pose.identity, placement, editor);
                var original = save.Latest(task);
                Assert.That(editor.TryGetNodeObject(original.itemId, out var first), Is.True);
                var shot = new Pose(new Vector3(6, 3, 9), Quaternion.Euler(0, 120, 0));
                placement.position = new Vector3(21, 1, 16);
                placement.yaw = 120;
                save.Confirm(task, photo, shot, placement, editor);
                Assert.That(editor.TryGetNodeObject(original.itemId, out var moved) && moved == first, Is.True);
                Assert.That(moved.transform.position, Is.EqualTo(placement.position));
                Assert.That(editor.Store.Load().nodes.Count, Is.EqualTo(1));
                editor.CloseIsland();
                Object.DestroyImmediate(first.transform.parent.gameObject);
                var restored = new InspirationSave(island.islandId);
                var latest = restored.Latest(task);
                Assert.That(restored.IsCompleted(task), Is.True);
                Assert.That(latest.itemId, Is.EqualTo(original.itemId));
                Assert.That(latest.cameraPosition, Is.EqualTo(shot.position));
                Assert.That(Quaternion.Angle(latest.cameraRotation, shot.rotation), Is.LessThan(.1f));
                Assert.That(latest.photoFile, Is.Not.EqualTo(original.photoFile));
                Assert.That(File.Exists(Path.Combine(folder, "InspirationPhotos", island.islandId, latest.photoFile)), Is.True);
                Assert.That(fixture.GetComponentInChildren<GodViewMarker>(true), Is.Null);
                OpenEmpty();
                editor.Reload();
                Assert.That(editor.TryGetNodeObject(latest.itemId, out var root), Is.True);
                var marker = root.GetComponentInChildren<GodViewMarker>();
                Assert.That(marker.page.id, Is.EqualTo(task));
                Assert.That(marker.transform.position, Is.EqualTo(placement.position));
                Assert.That(Quaternion.Angle(marker.transform.rotation, shot.rotation), Is.LessThan(.1f));
                Assert.That(marker.bonusArea.radius, Is.EqualTo(18f));
                Assert.That(root.GetComponentInChildren<Renderer>(), Is.Null);
                Assert.That(editor.globalEconomy.Economy.PendingBuildings, Is.Empty);
                Assert.That(editor.globalEconomy.Economy.Wallet, Is.EqualTo(500));
            }
            finally
            {
                Object.DestroyImmediate(fixture);
                Object.DestroyImmediate(photo);
                Object.DestroyImmediate(island.layoutSave);
                Object.DestroyImmediate(island);
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(items);
                IslandSaveSlot.Select(oldSlot);
                if (Path.GetFileName(folder) == testSlot && Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
