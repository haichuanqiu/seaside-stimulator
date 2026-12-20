using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Simulation;

namespace CoralBayNext.Presentation
{
    // Read Unity definitions only when planning needs a price or a grouping rule.
    internal sealed class ConstructionLayout : IConstructionLayout
    {
        readonly IReadOnlyDictionary<string, BuildingNode> nodes;
        readonly Dictionary<string, ConstructionSpec> specs = new();
        readonly Func<BuildingNode, BuildingDefinition> resolve;
        public IEnumerable<string> Ids { get; }

        public ConstructionLayout(BuildingDocument document, Func<BuildingNode, BuildingDefinition> resolve)
        {
            this.resolve = resolve;
            nodes = document.ReadNodeIndex();
            Ids = document.nodes.Select(n => n.id);
        }

        public string ParentOf(string id) =>
            nodes.TryGetValue(id, out var node) && !string.IsNullOrEmpty(node.parentId) ? node.parentId : null;

        public ConstructionSpec Describe(string id)
        {
            if (specs.TryGetValue(id, out var spec)) return spec;
            var node = nodes[id];
            var definition = resolve(node);
            return specs[id] = definition ? new ConstructionSpec(definition.id, definition.constructionPrice,
                definition.requiresConstruction, node is SpatialNode && node is not ItemNode) : default;
        }
    }
}
