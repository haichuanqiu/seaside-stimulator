using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using PearlTide.Simulation;

namespace PearlTide.Presentation
{
    // Read Unity definitions only when planning needs a price or a grouping rule.
    internal sealed class ConstructionLayout : IConstructionLayout
    {
        readonly IReadOnlyDictionary<string, BuildingNode> nodes;
        readonly Dictionary<string, ConstructionSpec> specs = new();
        readonly Func<BuildingNode, BuildingDefinition> resolve;
        readonly bool free;
        public IEnumerable<string> Ids { get; }

        public ConstructionLayout(BuildingDocument document, Func<BuildingNode, BuildingDefinition> resolve, bool free=false)
        {
            this.free=free;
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
            return specs[id] = definition ? new ConstructionSpec(definition.id, free ? 0 : definition.constructionPrice,
                !free && definition.requiresConstruction, node is SpatialNode && node is not ItemNode) : default;
        }
    }
}

namespace PearlTide.Presentation
{
    // Owned by construction. Quotes are valid only during the synchronous call to the ledger.
    internal sealed class ConstructionSettlement : IEconomyAccount
    {
        readonly BuildingWorldData data;
        readonly Dictionary<string,ArrivalIslandDefinition> islands;
        readonly string path;
        readonly LayoutWriteQueue queue=new();
        internal bool FreeConstruction { get; }
        public ConstructionSettlement(BuildingWorldData data,IEnumerable<ArrivalIslandDefinition> definitions,string path,bool free=false)
        {
            FreeConstruction=free;
            this.data=data;
            islands=definitions.ToDictionary(i=>i.islandId);
            this.path=path;
        }
        public string ReadBalance()=>System.IO.File.Exists(path)?System.IO.File.ReadAllText(path):null;
        public void SaveBalance(string json)=>IslandSaveSlot.WriteAtomic(path,json);
        public System.Threading.Tasks.Task Pending=>queue.Completion;
        public bool HasPendingCommit=>ConstructionJournal.HasPending(path);
        public void Recover()=>ConstructionJournal.Recover(path);
        public double Income(string id,Func<string,bool> pending)
        {
            var island=islands[id];
            if(!island.bakedBuildings)return data.FacilityIncomePerMinute(data.ReadSavedLayout(island),pending);
            double total=0;
            foreach(var view in island.bakedBuildings.GetComponentsInChildren<NodeView>(true))
                if(view.Definition && view.Definition.IncomePerMinute>0)total+=view.Definition.IncomePerMinute;
            return total;
        }

        internal ConstructionBudgetPreview Preview(EconomyManager wallet,string id,BuildingDocument before,BuildingDocument after)=>
            wallet.PreviewLayout(id,before.nodes.Select(n=>n.id),new ConstructionLayout(after,data.DefinitionForNode,FreeConstruction));

        internal bool TryPreviewLeaf(EconomyManager wallet,string id,ItemNode item,bool saved,bool present,
            ConstructionBudgetPreview prior,out ConstructionBudgetPreview result)
        {
            result=default;
            if(!string.IsNullOrEmpty(item.parentId))return false;
            var definition=data.DefinitionForNode(item);
            return definition && wallet.TryPreviewLeaf(id,item.id,!FreeConstruction && definition.requiresConstruction?definition.constructionPrice:0,
                saved,present,prior,out result);
        }

        internal void Commit(EconomyManager wallet,string id,BuildingDocument previous,BuildingDocument next,
            BuildingStore store,DateTime now,IslandSaveAttachment attachment,bool background,ItemNode leaf,bool insert)
        {
            background &= attachment==null;
            bool chained=background && queue.IslandId==id && !Pending.IsCompleted;
            if(!chained)queue.Flush();
            var encoded=background?null:store.Encode(next);
            var quote=new ConstructionLayout(next,data.DefinitionForNode,FreeConstruction);
            ConstructionPart part=null;
            if(leaf!=null)
            {
                part=new ConstructionPart{nodeId=leaf.id};
                var def=data.DefinitionForNode(leaf);
                if(!FreeConstruction && def && def.requiresConstruction)
                {
                    part.definitionId=def.id;
                    part.price=Math.Max(0,def.constructionPrice);
                }
            }
            wallet.CommitConstruction(id,now,previous.nodes.Select(n=>n.id),quote,
                pending=>data.FacilityIncomePerMinute(next,pending),CommitBoth,chained,part,insert);
            void CommitBoth(string finances)
            {
                if(background)queue.Enqueue(path,id,previous,next,finances,leaf,insert);
                else
                {
                    queue.InvalidateReplica();
                    ConstructionJournal.Commit(path,id,encoded,finances,attachment);
                }
            }
        }
    }
}
