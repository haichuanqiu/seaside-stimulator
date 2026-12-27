using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PearlTide.Presentation;
using PearlTide.Simulation;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlTide.Editor
{
    // Restrict these project conventions to PearlTide's own source.
    public sealed class PearlArchitectureChecks : IPreprocessBuildWithReport
    {
        const string Root = "Assets/PearlTide";
        static readonly Regex Declaration = new(@"\bpartial\s+(?:class|struct|interface|record|void|[\w.<>,?\[\]]+\s+\w+\s*\()");
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            if (EditorBuildSettings.scenes.Any(s => s.enabled && s.path.StartsWith(Root + "/")))
                CheckSources();
        }

        [MenuItem("Tools/Pearl Tide/Verify architecture")]
        static void VerifyMenu() => Debug.Log(Verify());

        static void Require(bool ok, string message)
        {
            if (!ok) throw new BuildFailedException(message);
        }

        static void CheckSources()
        {
            foreach (var file in Directory.EnumerateFiles(Root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\','/').Contains("/ThirdParty/")) continue;
                var code = File.ReadAllText(file);
                Require(!Declaration.IsMatch(code), "请使用独立组件或协作类拆分功能 " + file);
            }

            // Check declared dependencies too. Unused references are absent from the compiled DLL.
            var targets = UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Player);
            foreach (var name in new[] { "PearlTide.Scene", "PearlTide.Economy", "PearlResort",
                "PearlResort.Contracts", "PearlResort.Navigation", "PearlResort.Tasks", "PearlResort.Cultivation" })
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
                Require(assembly != null, "Missing assembly " + name);
                var target = targets.FirstOrDefault(a => a.name == name);
                Require(target != null, "Missing player assembly " + name);
                var dependencies = assembly.GetReferencedAssemblies().Select(a => a.Name)
                    .Union(target.assemblyReferences.Select(a => a.name));
                foreach (var dep in dependencies)
                {
                    Require(dep != "PearlTide.Model" && dep != "PearlTide.BuildingEditor" &&
                        dep != "PearlTide.Persistence", name + " directly references " + dep);
                    if (name != "PearlResort")
                        Require(!dep.StartsWith("Pearl") ||
                            (name.StartsWith("PearlResort.") && dep == "PearlResort.Contracts") || (name == "PearlTide.Economy" && dep == "PearlTide.Simulation"),
                            name + " references " + dep);
                }
            }
        }

        sealed class MemoryAccount : IEconomyAccount
        {
            string balance;
            public string ReadBalance() => balance;
            public void SaveBalance(string json) => balance = json;
            public Task Pending => Task.CompletedTask;
            public bool HasPendingCommit => false;
            public void Recover() => throw new InvalidOperationException();
            public double Income(string islandId, Func<string,bool> pending) => 0;
        }

        sealed class TestOrder : IConstructionLayout
        {
            public IEnumerable<string> Ids => new[] { "chair-1" };
            public string ParentOf(string id) => null;
            public ConstructionSpec Describe(string id) => new("chair", 75, true, false);
        }

        static void VerifySettlement()
        {
            var now = new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            var account = new MemoryAccount();
            var islands = new[] { new IslandOffer("test", 0, true) };
            var wallet = new EconomyManager(500, islands, account, now);
            var order = new TestOrder();
            var empty = Array.Empty<string>();
            var quote = wallet.PreviewLayout("test",empty,order);
            Require(quote.EditCost == 75 && wallet.Wallet == 500, "Non-mutating quote");
            try
            {
                wallet.CommitConstruction("test",now,empty,order,_ => 0,_ => throw new IOException("test"));
                throw new BuildFailedException("Failed commit not reported");
            }
            catch (IOException) { }
            Require(wallet.Wallet == 500 && wallet.PendingCount("test") == 0, "Failed commit rollback");
            wallet.CommitConstruction("test",now,empty,order,_ => 0,account.SaveBalance);
            Require(wallet.Wallet == 425, "Construction charge");
            Require(wallet.PublishOnce("test","visit",10,1,1,now), "Receipt");
            var restored = new EconomyManager(0,islands,account,now);
            Require(restored.Wallet == wallet.Wallet && !restored.PublishOnce("test","visit",10,1,1,now),
                "Receipt and balance after reload");
        }

        // Use the production island loader in a preview scene, with no layout or editor.
        static void VerifyBakedIsland(GameObject source)
        {
            var definition = ScriptableObject.CreateInstance<ArrivalIslandDefinition>();
            var host = new GameObject("Test island");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, source.scene);
            var world = host.AddComponent<ArrivalIslandWorld>();
            try
            {
                host.transform.position = new Vector3(10, 0, -5);
                definition.islandId = "preview-" + Guid.NewGuid().ToString("N");
                definition.environmentPrefab = new GameObject("Test shore");
                definition.environmentPrefab.transform.SetParent(host.transform, false);
                definition.bakedBuildings = source;
                world.Open(definition);
                source.SetActive(false);
                var instance = world.worldRoot;
                var bed = instance.GetComponentsInChildren<ShoreServicePoint>().Single(p => p.IsBed);
                Require(bed.Room && bed.Room.transform.IsChildOf(instance.transform), "Baked room binding");
                Require(ShoreServicePoint.Collect(instance).Single().destination == host.transform.position + Vector3.right,
                    "Baked bed world position");
                bed.enabled = false;
                Require(ShoreServicePoint.Collect(instance).Length == 0, "Disabled baked bed");
            }
            finally
            {
                world.Close();
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        public static string Verify()
        {
            CheckSources();
            VerifySettlement();
            WorkshopChecks.VerifyPlacement();
            var catalog = Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
            Require(catalog && catalog.categories != null && catalog.categories.All(c =>
                c != null && c.islandItems != null && !string.IsNullOrEmpty(c.islandLabel)), "Workshop catalog");
            var listed = catalog.categories.SelectMany(c=>c.islandItems).ToHashSet();
            foreach (var group in catalog.categories)
            {
                if (group.filters == null || group.filters.Length == 0) continue;
                var keys = group.filters.SelectMany(f=>f.items).ToHashSet();
                Require(keys.SetEquals(group.islandItems), "分类与物品栏不一致 " + group.islandLabel);
            }
            foreach (var builder in UnityEngine.Object.FindObjectsByType<IslandBuildingEditor>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                foreach (var item in builder.Presets.Where(d=>d.IsAvailable && d.canCreateDirectly && d.CanPlaceFromHandbook))
                    Require(item.icon && listed.Contains(item.id), "建造手册物品缺少图标或未加入物品栏 " + item.id);
            }
            var ports = UnityEngine.Object.FindObjectsByType<PortView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var flow in UnityEngine.Object.FindObjectsByType<ArrivalFlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Require(flow.islandPage && flow.islandPage.GetComponent<IslandUINavigation>(), "Missing island navigation");
            var row = Resources.Load<VisualTreeAsset>("PearlResort/DeskRow").Instantiate();
            Require(row.Q<Label>("title") != null && row.Q<Label>("detail") != null &&
                row.Q("picture") != null, "Desk row bindings");
            Require(Resources.Load<VisualTreeAsset>("PearlResort/DeskAction").Instantiate()[0] is Button,
                "Desk action binding");
            var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Temporary service check") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                var suite = root.AddComponent<ShoreServicePoint>();
                suite.Bind("room", ShoreRole.Suite, Vector3.zero);
                Require(ShoreServicePoint.Collect(root).Length == 0, "Empty suite");
                var child = new GameObject("Bed");
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = Vector3.right;
                var bed = child.AddComponent<ShoreServicePoint>();
                bed.BindBed("bed");
                bed.Room = suite;
                Require(ShoreServicePoint.Collect(root).Single().destination == child.transform.position, "Bed target");
                bed.enabled = false;
                Require(ShoreServicePoint.Collect(root).Length == 0, "Disabled bed");
                bed.enabled = true;
                VerifyBakedIsland(root);
                WorkshopChecks.VerifyCoast(root.transform);
                // The baked island test disables the source. Button input requires an active canvas.
                root.SetActive(true);
                foreach (var port in ports)
                    if (port.itemScroll) WorkshopChecks.VerifyGallery(port, catalog, root.transform);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
            return "Pearl Tide architecture, financial rollback, receipts, baked island, placement rollback and UI OK";
        }
    }
}
