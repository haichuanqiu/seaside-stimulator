using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    // Content and layout access also used when an island has no live scene or editor.
    public sealed class BuildingWorldData
    {
        public readonly IslandLayoutRepository Layouts;
        readonly BuildingItemCatalog[] catalogs;
        public IReadOnlyList<BuildingItemCatalog> Catalogs => catalogs;
        public event Action<string,BuildingDocument,EconomyManager> Saved;

        public BuildingWorldData(IEnumerable<BuildingItemCatalog> catalogs, Func<Task> pendingWrites)
        {
            this.catalogs = catalogs.Where(c => c).Distinct().ToArray();
            Layouts = new IslandLayoutRepository(DefinitionExists,pendingWrites,CanRestore);
        }

        public BuildingDefinition Find(string id)
        {
            foreach (var catalog in catalogs)
            {
                var definition = catalog.FindDefinition(id);
                if (definition) return definition;
            }
            return null;
        }

        public bool DefinitionExists(string id) => Find(id)?.IsAvailable == true;
        public BuildingDefinition DefinitionForNode(BuildingNode node) => Find(node?.AssetId);
        public string DisplayName(BuildingNode node)
        {
            if (node == null) return null;
            string id = node is GroupNode group ? group.presetId : node.AssetId;
            if (!string.IsNullOrEmpty(id)) return Find(id)?.displayName ?? id;
            return node switch
            {
                HouseFloorNode floor when floor.index == HouseFloorNode.OutdoorIndex => GameText.Get("ui.outside"),
                HouseFloorNode floor when floor.index == HouseFloorNode.RoofIndex => GameText.Get("HouseEditorUI.Materials.PresentSurfaceTabs.3"),
                HouseFloorNode floor => GameText.Format("hierarchy.level", floor.index + 1),
                AreaNode => GameText.Get("hierarchy.area"),
                AreaLayerNode layer when layer.kind == AreaLayerKind.Structure => GameText.Get("hierarchy.shell"),
                AreaLayerNode layer when layer.kind == AreaLayerKind.Interior => GameText.Get("hierarchy.interior"),
                AreaLayerNode layer when layer.kind == AreaLayerKind.Exterior => GameText.Get("hierarchy.exterior"),
                GroupNode => GameText.Get("hierarchy.group"),
                _ => node.Type
            };
        }

        bool CanRestore(BuildingDocument document, BuildingNode node)
        {
            if (node.AssetId == null) return node is not SpatialNode;
            var definition = DefinitionForNode(node);
            return definition && definition.AcceptsSavedNode(document,node,Find);
        }

        public Task<BuildingDocument> ReadAsync(ArrivalIslandDefinition island, CancellationToken token) =>
            Layouts.ReadAsync(island.islandId,island.layoutSave ? island.layoutSave.text : null,token);
        public BuildingDocument ReadSavedLayout(ArrivalIslandDefinition island) =>
            Layouts.Read(island.islandId,island.layoutSave ? island.layoutSave.text : null);
        internal void NotifySaved(string id, BuildingDocument document, EconomyManager committedBy) =>
            Saved?.Invoke(id,document,committedBy);

        public double FacilityIncomePerMinute(BuildingDocument document, Func<string,bool> isPending = null)
        {
            var completed = new CompletedLayout(document,isPending);
            double total = 0;
            foreach (var node in document.nodes)
            {
                var definition = DefinitionForNode(node);
                if (!definition || definition.IncomePerMinute <= 0) continue;
                if (completed.Includes(node)) total += definition.IncomePerMinute;
            }
            return total;
        }
    }
}
