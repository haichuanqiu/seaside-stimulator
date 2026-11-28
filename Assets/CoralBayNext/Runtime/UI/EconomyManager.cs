using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // A value snapshot cannot mutate the player's economy or create an account as a side effect.
    public readonly struct IslandEconomySnapshot
    {
        public string IslandId {get;}
        public double IncomePerMinute {get;}
        public double Unclaimed {get;}
        public long Views {get;}
        public long Bookings {get;}
        public IslandEconomySnapshot(string islandId,double incomePerMinute,double unclaimed,long views=0,long bookings=0)
        {IslandId=islandId;IncomePerMinute=incomePerMinute;Unclaimed=unclaimed;Views=views;Bookings=bookings;}
    }
    public readonly struct ConstructionBudgetPreview
    {
        public long Balance {get;}
        public long EditCost {get;}
        public long ProjectedBalance=>checked(Balance-EditCost);
        public bool AllConstructed {get;}
        public bool Paused {get;}
        public ConstructionBudgetPreview(long balance,long editCost,bool allConstructed,bool paused){Balance=balance;EditCost=editCost;AllConstructed=allConstructed;Paused=paused;}
    }

    public sealed class EconomyManager : IDisposable
    {
        readonly IslandEconomy economy;
        readonly IslandBuildingEditor buildings;
        readonly HashSet<string> owned;
        readonly Dictionary<string,ArrivalIslandDefinition> islands;
        readonly string economyPath;
        bool blocked;
        readonly object writeGate = new();
        Task writer = Task.CompletedTask;
        Action nextWrite;
        readonly List<Action> patches = new();
        string writerIsland;

        // Only complete snapshots of the same island may supersede each other.
        void QueueWalkSave(string islandId, Action write, Action patch = null)
        {
            lock (writeGate)
            {
                writerIsland = islandId;
                if (patch == null) patches.Clear(); else patches.Add(patch);
                nextWrite = write;
                if (!writing)
                {
                    writing = true;
                    writer = Task.Run(DrainWrites);
                }
            }
        }
        bool writing;
        void DrainWrites()
        {
            while (true)
            {
                Action write;
                Action[] batch;
                lock (writeGate)
                {
                    batch = patches.ToArray(); patches.Clear();
                    write = nextWrite;
                    nextWrite = null;
                    if (write == null) { writing = false; return; }
                }
                try
                {
                    foreach (var patch in batch) patch();
                    write();
                }
                catch
                {
                    lock (writeGate) writing = false;
                    throw;
                }
            }
        }

        internal Task PendingLayoutWrites => writer;
        internal bool LayoutWriteInProgress => !writer.IsCompleted;
        internal void FlushLayoutWrites() => writer.GetAwaiter().GetResult();
        public event Action Changed;
        public long Wallet=>economy.Wallet;
        public int FinancialRevision {get;private set;}
        public bool ConstructionPaused=>economy.ConstructionPaused;
        public IslandEconomySnapshot GetIsland(string islandId)=>economy.GetIsland(islandId);
        public ConstructionEntry[] PendingBuildings=>economy.Entries.Where(x=>x.pending).Select(x=>x.Copy()).ToArray();
        public bool IsPending(string islandId,string nodeId)=>economy.IsPending(islandId,nodeId);

        public EconomyManager(string path,long initialWallet,IEnumerable<ArrivalIslandDefinition> islands,IslandBuildingEditor editor,DateTime now,bool useInitialOwnership=true)
        {
            if(!editor)throw new ArgumentNullException(nameof(editor));
            buildings=editor;economyPath=path;var definitions=islands.ToArray();this.islands=definitions.ToDictionary(i=>i.islandId);owned=new HashSet<string>(definitions.Where(i=>useInitialOwnership && i.initiallyOwned).Select(i=>i.islandId));
            economy=new IslandEconomy(path,initialWallet,now);owned.UnionWith(economy.Purchased);economy.Settle(now);
            foreach(var island in definitions)
            {
                if(!owned.Contains(island.islandId)){economy.SetRate(island.islandId,0,now);continue;}
                try{economy.SetRate(island.islandId,Income(island.islandId,buildings.ReadSavedLayout(island)),now);}
                catch(Exception error){Debug.LogError("无法读取岛屿收益，保留上次收益："+island.islandId+"，"+error.Message);}
            }
            economy.Save();buildings.LayoutSaved+=OnLayoutSaved;
        }
        public bool Owns(string islandId) => owned.Contains(islandId);
        public bool HasReceipt(string key) => economy.HasReceipt(key);

        public bool TryPurchase(string islandId, DateTime now)
        {
            EnsureAvailable();
            if (!islands.TryGetValue(islandId, out var island) || Owns(islandId) ||
                island.purchasePrice < 0 || Wallet < island.purchasePrice) return false;
            var before = economy.Capture();
            try
            {
                var layout = buildings.ReadSavedLayout(island);
                economy.Settle(now);
                economy.Purchase(islandId, island.purchasePrice);
                economy.SetRate(islandId, Income(islandId, layout), now);
                economy.Save();
            }
            catch { economy.Restore(before); throw; }
            owned.Add(islandId);
            NotifyChanged();
            return true;
        }

        public bool PublishOnce(string islandId, string receipt, long amount, int views, int bookings, DateTime now)
        {
            EnsureAvailable();
            if (!Owns(islandId) || views<0 || bookings<0) throw new ArgumentException("无效的岛屿宣传记录");
            if (string.IsNullOrWhiteSpace(receipt)) throw new ArgumentException(nameof(receipt));
            if (economy.HasReceipt(receipt)) return false;
            var before = economy.Capture();
            try
            {
                economy.Settle(now);
                economy.RecordPublication(islandId, receipt, amount, views, bookings);
                if (economy.ProcessQueue()) RefreshRates(now);
                economy.Save();
            }
            catch { economy.Restore(before); throw; }
            NotifyChanged();
            return true;
        }

        void OnLayoutSaved(string islandId,BuildingDocument document)
        {
            if(!owned.Contains(islandId))return;
            if (buildings.globalEconomy && ReferenceEquals(buildings.globalEconomy.Economy, this)) return; // CommitLayout already saved this rate.
            try{EnsureAvailable();economy.SetRate(islandId,Income(islandId,document),DateTime.UtcNow);economy.Save();NotifyChanged();}
            catch(Exception error){Debug.LogError("岛屿收益更新失败："+error.Message);}
        }
        void EnsureAvailable(){FlushLayoutWrites();if(blocked||ConstructionJournal.HasPending(economyPath))throw new InvalidOperationException("建筑交易尚未恢复，请重启游戏。");}
        double Income(string islandId,BuildingDocument document)=>buildings.FacilityIncomePerMinute(document,id=>economy.IsPending(islandId,id));
        void RefreshRates(DateTime now,string changedId=null,BuildingDocument changed=null)
        {
            foreach(var id in owned){var doc=id==changedId?changed:buildings.ReadSavedLayout(islands[id]);economy.SetRate(id,Income(id,doc),now);}
        }
        public void CommitLayout(string islandId,BuildingDocument previous,BuildingDocument next,BuildingStore store,DateTime now,IslandSaveAttachment attachment=null,bool background=false, ItemNode singleItem=null,bool insert=false,BuildingDocument mirror=null)
        {
            background &= attachment == null;
            if (!background || writer.IsCompleted || writerIsland != islandId) EnsureAvailable();
            if (blocked) throw new InvalidOperationException("Save unavailable.");
            if(!owned.Contains(islandId))throw new InvalidOperationException("岛屿尚未拥有。");
            string layout = null;
            if (!background) { layout = store.Encode(next); store.Decode(layout); }
            string before=economy.Capture();
            try
            {
                economy.Settle(now);
                if (singleItem == null) ApplyLayoutChanges(economy,islandId,previous,next);
                else if (!insert) economy.RemoveBuilding(islandId,singleItem.id);
                else
                {
                    var def = buildings.DefinitionForNode(singleItem);
                    if (def && def.requiresConstruction)
                    {
                        var part = new ConstructionPart {nodeId=singleItem.id,definitionId=def.id,name=singleItem.name,price=Math.Max(0,def.constructionPrice)};
                        if (!economy.AppendToPendingAncestor(islandId,singleItem,next,part))
                            economy.AddGroup(islandId,new List<ConstructionPart>{part});
                    }
                }
                var changedIslands = new HashSet<string>();
                if (singleItem == null) changedIslands.Add(islandId);
                economy.ProcessQueue(changedIslands);
                foreach (var id in changedIslands)
                {
                    var layoutForIncome = id == islandId ? next : buildings.ReadSavedLayout(islands[id]);
                    economy.SetRate(id, Income(id, layoutForIncome), now);
                }
                var finances = economy.Capture();
                if (background)
                {
                    var snapshot = singleItem == null ? next.Copy() : mirror;
                    var patchItem = (ItemNode)singleItem?.Copy();
                    QueueWalkSave(islandId, () =>
                    {
                        var json = BuildingStore.SerializeSnapshot(snapshot);
                        try { ConstructionJournal.Commit(economyPath, islandId, json, finances); }
                        catch (IOException)
                        {
                            // After the journal is durable, finish that transaction before starting another.
                            if (ConstructionJournal.HasPending(economyPath)) ConstructionJournal.Recover(economyPath);
                            else ConstructionJournal.Commit(economyPath, islandId, json, finances);
                        }
                    }, patchItem == null ? null : () => snapshot.ApplySavedItem(patchItem,insert));
                }
                else ConstructionJournal.Commit(economyPath,islandId,layout,finances,attachment);
            }
            catch
            {
                if(!background && ConstructionJournal.HasPending(economyPath)){try{ConstructionJournal.Recover(economyPath);}catch{blocked=true;throw;} }
                else {economy.Restore(before);throw;}
            }
            NotifyChanged();
        }
        void ApplyLayoutChanges(IslandEconomy target,string islandId,BuildingDocument previous,BuildingDocument next)
        {
            var beforeIds=new HashSet<string>(previous.nodes.Select(n=>n.id));var afterIds=new HashSet<string>(next.nodes.Select(n=>n.id));
            foreach(var node in previous.nodes)if(!afterIds.Contains(node.id))target.RemoveBuilding(islandId,node.id);
            target.MergePendingDescendants(islandId,next);
            var moved=new HashSet<string>(target.DetachMovedParts(islandId,next));
            target.RefreshPendingPrices(islandId,next,buildings.DefinitionForNode);
            var candidates=new HashSet<string>(next.nodes.Where(n=>!beforeIds.Contains(n.id)||moved.Contains(n.id)).Select(n=>n.id));
            var groups=new Dictionary<string,List<ConstructionPart>>();var order=new List<string>();
            foreach(var node in next.nodes)if(candidates.Contains(node.id))
            {
                var definition=buildings.DefinitionForNode(node);if(!definition || !definition.requiresConstruction)continue;
                var part=new ConstructionPart{nodeId=node.id,definitionId=definition.id,name=node.name,price=Math.Max(0,definition.constructionPrice)};
                if(target.AppendToPendingAncestor(islandId,node,next,part))continue;
                var root=node;
                for(var ancestor=next.Find(node.parentId);ancestor!=null;ancestor=next.Find(ancestor.parentId))
                    if(candidates.Contains(ancestor.id)&&ancestor is SpatialNode&&!(ancestor is ItemNode)&&buildings.DefinitionForNode(ancestor))root=ancestor;
                if(!groups.TryGetValue(root.id,out var group)){groups.Add(root.id,group=new List<ConstructionPart>());order.Add(root.id);}
                if(root==node)group.Insert(0,part);else group.Add(part);
            }
            foreach(var id in order)target.AddGroup(islandId,groups[id]);
        }
        // Reuse the paid price of saved items between edits; refunds use the purchase price.
        readonly Dictionary<string,long> paidPrices = new();
        bool simpleBudget;
        int pricesRevision = -1;
        string pricesIsland;
        internal bool TryPreviewLeaf(string island,ItemNode item,bool wasSaved,bool present,
            ConstructionBudgetPreview prior,out ConstructionBudgetPreview result)
        {
            result = default;
            if (pricesRevision != FinancialRevision || pricesIsland != island)
            {
                pricesRevision = FinancialRevision; pricesIsland = island;
                paidPrices.Clear(); simpleBudget = !economy.ConstructionPaused;
                foreach (var entry in economy.Entries)
                {
                    if (entry.pending) simpleBudget=false;
                    else if (entry.islandId == island)
                        foreach (var part in entry.parts) paidPrices[part.nodeId]=part.price;
                }
            }
            if (!simpleBudget || !prior.AllConstructed || !string.IsNullOrEmpty(item.parentId)) return false;
            var definition = buildings.DefinitionForNode(item);
            if (!definition) return false;
            long price = wasSaved ? (paidPrices.TryGetValue(item.id,out var paid) ? paid : 0)
                : definition.requiresConstruction ? Math.Max(0,definition.constructionPrice) : 0;
            long cost=checked(prior.EditCost+(present ? price : -price));
            if (cost > Wallet) return false;
            result = new ConstructionBudgetPreview(Wallet,cost,true,false);
            return true;
        }
        public ConstructionBudgetPreview PreviewLayout(string islandId,BuildingDocument previous,BuildingDocument next)
        {
            EnsureAvailable();if(!owned.Contains(islandId))throw new InvalidOperationException("岛屿尚未拥有。");
            var preview=economy.PreviewClone();var prior=preview.Entries.Where(e=>e.islandId==islandId).SelectMany(e=>e.parts.Select(p=>new {p.nodeId,p.price,e.pending})).ToDictionary(x=>x.nodeId);
            ApplyLayoutChanges(preview,islandId,previous,next);
            var after=preview.Entries.Where(e=>e.islandId==islandId).SelectMany(e=>e.parts.Select(p=>new {p.nodeId,p.price,e.pending})).ToDictionary(x=>x.nodeId);
            long cost=0;
            foreach(var entry in after){if(!prior.TryGetValue(entry.Key,out var old))cost=checked(cost+entry.Value.price);else if(old.pending)cost=checked(cost+entry.Value.price-old.price);}
            foreach(var entry in prior)if(!after.ContainsKey(entry.Key)&&!entry.Value.pending)cost=checked(cost-entry.Value.price);
            preview.ProcessQueue();return new ConstructionBudgetPreview(economy.Wallet,cost,!preview.Entries.Any(e=>e.pending),preview.ConstructionPaused);
        }
        void NotifyChanged(bool financial=true){if(financial)FinancialRevision++;if(Changed==null)return;foreach(Action listener in Changed.GetInvocationList())try{listener();}catch(Exception error){Debug.LogException(error);}}
        public void Advance(DateTime now){if(blocked)return;if(writer.IsFaulted){blocked=true;Debug.LogError("岛屿存档写入失败："+writer.Exception.GetBaseException().Message);return;}economy.Settle(now);NotifyChanged(false);}
        public void Collect(IEnumerable<string> islandIds,DateTime now)
        {
            EnsureAvailable();var before=economy.Capture();
            try{economy.Collect(islandIds.Where(owned.Contains).Distinct(),now);if(economy.ProcessQueue())RefreshRates(now);economy.Save();}
            catch{economy.Restore(before);throw;}NotifyChanged();
        }
        public void AddMoney(long amount,DateTime now)
        {
            EnsureAvailable();var before=economy.Capture();
            try{economy.Settle(now);economy.AddMoney(amount);if(economy.ProcessQueue())RefreshRates(now);economy.Save();}
            catch{economy.Restore(before);throw;}NotifyChanged();
        }
        public void SetConstructionPaused(bool value,DateTime now)
        {
            EnsureAvailable();var before=economy.Capture();
            try{economy.Settle(now);economy.SetPaused(value);if(!value&&economy.ProcessQueue())RefreshRates(now);economy.Save();}
            catch{economy.Restore(before);throw;}NotifyChanged();
        }
        public void Save(DateTime now){EnsureAvailable();economy.Settle(now);economy.Save();}
        public void Dispose(){if(buildings)buildings.LayoutSaved-=OnLayoutSaved;}
    }
}
