using CoralBayNext.Simulation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class EconomyManager : IDisposable
    {
        readonly IslandEconomy economy;
        readonly BuildingWorldData buildings;
        readonly HashSet<string> owned;
        readonly Dictionary<string,ArrivalIslandDefinition> islands;
        readonly string economyPath;
        bool blocked;
        readonly LayoutWriteQueue writes = new();
        internal Task PendingLayoutWrites => writes.Completion;
        internal bool LayoutWriteInProgress => !writes.Completion.IsCompleted;
        internal void FlushLayoutWrites() => writes.Flush();
        public event Action Changed;
        public long Wallet=>economy.Wallet;
        public int FinancialRevision {get;private set;}
        public bool ConstructionPaused=>economy.ConstructionPaused;
        public IslandEconomySnapshot GetIsland(string islandId)=>economy.GetIsland(islandId);
        public int PendingCount(string island) => economy.Entries.Count(e => e.pending && e.islandId == island);
        public (string islandId, string definitionId, long price)[] PendingBuildings =>
            economy.Entries.Where(e => e.pending).Select(e => (e.islandId, e.definitionId, e.price)).ToArray();
        public CompletedLayout Completed(string islandId, BuildingDocument layout) =>
            new CompletedLayout(layout, id => economy.IsPending(islandId,id));

        public EconomyManager(string path,long initialWallet,IEnumerable<ArrivalIslandDefinition> islands,BuildingWorldData data,DateTime now,bool useInitialOwnership=true)
        {
            if(data == null)throw new ArgumentNullException(nameof(data));
            buildings=data;economyPath=path;var definitions=islands.ToArray();this.islands=definitions.ToDictionary(i=>i.islandId);owned=new HashSet<string>(definitions.Where(i=>useInitialOwnership && i.initiallyOwned).Select(i=>i.islandId));
            economy=new IslandEconomy(path,initialWallet,now);owned.UnionWith(economy.Purchased);economy.Settle(now);
            foreach(var island in definitions)
            {
                if(!owned.Contains(island.islandId)){economy.SetRate(island.islandId,0,now);continue;}
                try{economy.SetRate(island.islandId,Income(island.islandId,buildings.ReadSavedLayout(island)),now);}
                catch(Exception error){Debug.LogError(GameText.Get("EconomyManager.EconomyManager.message")+island.islandId+"，"+error.Message);}
            }
            economy.Save();buildings.Saved+=OnLayoutSaved;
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
            CommitEconomy(now, () => {
                economy.Settle(now);
                economy.RecordPublication(islandId, receipt, amount, views, bookings);
            });
            return true;
        }

        void OnLayoutSaved(string islandId,BuildingDocument document, EconomyManager committedBy)
        {
            if(!owned.Contains(islandId))return;
            if (ReferenceEquals(committedBy, this)) return; // CommitLayout already saved this rate.
            try{EnsureAvailable();economy.SetRate(islandId,Income(islandId,document),DateTime.UtcNow);economy.Save();NotifyChanged();}
            catch(Exception error){Debug.LogError("岛屿收益更新失败："+error.Message);}
        }
        void EnsureAvailable(){FlushLayoutWrites();if(blocked||ConstructionJournal.HasPending(economyPath))throw new InvalidOperationException(GameText.Get("EconomyManager.EnsureAvailable.message"));}
        double Income(string islandId,BuildingDocument document)=>buildings.FacilityIncomePerMinute(document,id=>economy.IsPending(islandId,id));
        void CompleteConstruction(DateTime now, string islandId = null, BuildingDocument next = null, bool refreshLayout = false)
        {
            var changed = new HashSet<string>();
            if (refreshLayout) changed.Add(islandId);
            economy.ProcessQueue(changed);
            foreach (var id in changed)
            {
                var layout = id == islandId ? next : buildings.ReadSavedLayout(islands[id]);
                economy.SetRate(id,Income(id,layout),now);
            }
        }

        void CommitEconomy(DateTime now, Action apply)
        {
            var before = economy.Capture();
            try
            {
                apply();
                CompleteConstruction(now);
                economy.Save();
            }
            catch
            {
                economy.Restore(before);
                throw;
            }
            NotifyChanged();
        }
        public void CommitLayout(string islandId,BuildingDocument previous,BuildingDocument next,BuildingStore store,DateTime now,IslandSaveAttachment attachment=null,bool background=false, ItemNode singleItem=null,bool insert=false)
        {
            background &= attachment == null;
            if (!background || writes.Completion.IsCompleted || writes.IslandId != islandId) EnsureAvailable();
            if (blocked) throw new InvalidOperationException("Save unavailable.");
            if(!owned.Contains(islandId))throw new InvalidOperationException(GameText.Get("EconomyManager.CommitLayout.message"));
            string layout = null;
            if (!background) layout = store.Encode(next);
            string before=economy.Capture();
            try
            {
                economy.Settle(now);
                if (singleItem == null)
                    economy.ApplyLayout(islandId, previous.nodes.Select(n => n.id), new ConstructionLayout(next, buildings.DefinitionForNode));
                else if (!insert) economy.RemoveBuilding(islandId,singleItem.id);
                else
                {
                    var def = buildings.DefinitionForNode(singleItem);
                    if (def && def.requiresConstruction)
                    {
                        var part = new ConstructionPart {nodeId=singleItem.id,definitionId=def.id,price=Math.Max(0,def.constructionPrice)};
                        economy.AddSingle(islandId, part, id =>
                        {
                            var parent = next.Find(id)?.parentId;
                            return string.IsNullOrEmpty(parent) ? null : parent;
                        });
                    }
                }
                CompleteConstruction(now,islandId,next,singleItem == null);
                var finances = economy.Capture();
                if (background)
                    writes.Enqueue(economyPath, islandId, previous, next, finances, singleItem, insert);
                else
                {
                    writes.InvalidateReplica();
                    ConstructionJournal.Commit(economyPath,islandId,layout,finances,attachment);
                }
            }
            catch
            {
                if(!background && ConstructionJournal.HasPending(economyPath)){try{ConstructionJournal.Recover(economyPath);}catch{blocked=true;throw;} }
                else {economy.Restore(before);throw;}
            }
            NotifyChanged();
        }
        PlacementBudget placementBudget;
        int pricesRevision = -1;
        string pricesIsland;

        internal bool TryPreviewLeaf(string island, ItemNode item, bool wasSaved, bool present,
            ConstructionBudgetPreview prior, out ConstructionBudgetPreview result)
        {
            result = default;
            if (!string.IsNullOrEmpty(item.parentId)) return false;
            var definition = buildings.DefinitionForNode(item);
            if (!definition) return false;
            if (pricesRevision != FinancialRevision || pricesIsland != island)
            {
                placementBudget = new PlacementBudget(economy, island);
                pricesRevision = FinancialRevision;
                pricesIsland = island;
            }
            return placementBudget.TryPreview(item.id, definition.requiresConstruction ? definition.constructionPrice : 0,
                wasSaved, present, prior, out result);
        }

        public ConstructionBudgetPreview PreviewLayout(string islandId,BuildingDocument previous,BuildingDocument next)
        {
            EnsureAvailable();if(!owned.Contains(islandId))throw new InvalidOperationException(GameText.Get("EconomyManager.CommitLayout.message"));
            return economy.Preview(islandId, previous.nodes.Select(n => n.id),
                new ConstructionLayout(next, buildings.DefinitionForNode));
        }
        void NotifyChanged(bool financial=true){if(financial)FinancialRevision++;if(Changed==null)return;foreach(Action listener in Changed.GetInvocationList())try{listener();}catch(Exception error){Debug.LogException(error);}}
        public void Advance(DateTime now){if(blocked)return;if(writes.Completion.IsFaulted){blocked=true;Debug.LogError("岛屿存档写入失败："+writes.Completion.Exception.GetBaseException().Message);return;}economy.Settle(now);NotifyChanged(false);}
        public void Collect(IEnumerable<string> islandIds,DateTime now)
        {
            EnsureAvailable();
            CommitEconomy(now, () => economy.Collect(islandIds.Where(owned.Contains).Distinct(),now));
        }
        public void AddMoney(long amount,DateTime now)
        {
            EnsureAvailable();
            CommitEconomy(now, () => { economy.Settle(now); economy.AddMoney(amount); });
        }
        public void SetConstructionPaused(bool value,DateTime now)
        {
            EnsureAvailable();
            CommitEconomy(now, () => { economy.Settle(now); economy.SetPaused(value); });
        }
        public void Save(DateTime now){EnsureAvailable();economy.Settle(now);economy.Save();}
        public void Dispose(){buildings.Saved-=OnLayoutSaved;}
    }
}
