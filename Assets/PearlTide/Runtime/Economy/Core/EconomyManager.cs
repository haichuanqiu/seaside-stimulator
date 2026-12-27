using PearlTide.Simulation;
using System;
using System.Collections.Generic;

using System.Linq;
using System.Threading.Tasks;

using UnityEngine;

namespace PearlTide.Presentation
{
    public readonly struct IslandOffer
    {
        public readonly string islandId;
        public readonly int purchasePrice;
        public readonly bool initiallyOwned;
        public IslandOffer(string id,int price,bool owned)
        {
            islandId=id;
            purchasePrice=price;
            initiallyOwned=owned;
        }
    }

    // Storage and income are supplied by the session. No scene, prefab or layout types cross here.
    public interface IEconomyAccount
    {
        string ReadBalance();
        void SaveBalance(string json);
        Task Pending { get; }
        bool HasPendingCommit { get; }
        void Recover();
        double Income(string islandId,Func<string,bool> pending);
    }

    public sealed class EconomyManager
    {
        readonly IslandEconomy economy;
        readonly IEconomyAccount account;
        readonly HashSet<string> owned;
        readonly Dictionary<string,IslandOffer> islands;
        bool blocked;
        public Task PendingLayoutWrites => account.Pending;
        public bool LayoutWriteInProgress => !account.Pending.IsCompleted;
        public void FlushLayoutWrites() => account.Pending.GetAwaiter().GetResult();
        public event Action Changed;
        public long Wallet=>economy.Wallet;
        public int FinancialRevision {get;private set;}
        public bool ConstructionPaused=>economy.ConstructionPaused;
        public IslandEconomySnapshot GetIsland(string islandId)=>economy.GetIsland(islandId);
        public int PendingCount(string island) => economy.Entries.Count(e => e.pending && e.islandId == island);
        public (string islandId, string definitionId, long price)[] PendingBuildings =>
            economy.Entries.Where(e => e.pending).Select(e => (e.islandId, e.definitionId, e.price)).ToArray();
        public bool IsPending(string islandId,string id) => economy.IsPending(islandId,id);

        public EconomyManager(long initialWallet,IEnumerable<IslandOffer> offers,IEconomyAccount account,DateTime now,bool useInitialOwnership=true)
        {
            this.account=account ?? throw new ArgumentNullException(nameof(account));
            var definitions=offers.ToArray();
            islands=definitions.ToDictionary(i=>i.islandId);
            owned=new HashSet<string>(definitions.Where(i=>useInitialOwnership && i.initiallyOwned).Select(i=>i.islandId));
            economy=new IslandEconomy(account,initialWallet,now);
            owned.UnionWith(economy.Purchased);
            economy.Settle(now);
            foreach(var island in definitions)
            {
                if(!owned.Contains(island.islandId)){economy.SetRate(island.islandId,0,now);continue;}
                try{economy.SetRate(island.islandId,Income(island.islandId),now);}
                catch(Exception error){Debug.LogError("无法读取岛屿收益，保留上次收益："+island.islandId+"，"+error.Message);}
            }
            economy.Save();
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

                economy.Settle(now);
                economy.Purchase(islandId, island.purchasePrice);
                economy.SetRate(islandId, Income(islandId), now);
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

        void EnsureAvailable()
        {
            FlushLayoutWrites();
            if(blocked || account.HasPendingCommit)throw new InvalidOperationException("建筑交易尚未恢复，请重启游戏。");
        }

        double Income(string islandId) => account.Income(islandId,id=>IsPending(islandId,id));
        void CompleteConstruction(DateTime now,string current=null,Func<Func<string,bool>,double> updated=null,bool refresh=false)
        {
            var changed=new HashSet<string>();
            if(refresh)changed.Add(current);
            economy.ProcessQueue(changed);
            foreach(var id in changed)
            {
                double rate=id==current && updated!=null ? updated(key=>IsPending(id,key)) : Income(id);
                economy.SetRate(id,rate,now);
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
        public void CommitConstruction(string islandId, DateTime now, IEnumerable<string> previous,
            IConstructionLayout order, Func<Func<string,bool>,double> income, Action<string> commit,
            bool chained=false, ConstructionPart item=null, bool insert=false)
        {
            if(!chained)EnsureAvailable();
            if(blocked || !owned.Contains(islandId))throw new InvalidOperationException("无法在当前岛屿结算。");
            var before=economy.Capture();
            try
            {
                economy.Settle(now);
                if(item==null) economy.ApplyLayout(islandId,previous,order);
                else if(!insert) economy.RemoveBuilding(islandId,item.nodeId);
                else if(item.definitionId!=null) economy.AddSingle(islandId,item,order.ParentOf);
                CompleteConstruction(now,islandId,income,item==null);
                commit(economy.Capture());
            }
            catch
            {
                if(!chained && account.HasPendingCommit)
                {
                    try { account.Recover(); }
                    catch { blocked=true;throw; }
                }
                else { economy.Restore(before);throw; }
            }
            NotifyChanged();
        }
        PlacementBudget placementBudget;
        int pricesRevision = -1;
        string pricesIsland;

        public bool TryPreviewLeaf(string island, string itemId, int price, bool wasSaved, bool present,
            ConstructionBudgetPreview prior, out ConstructionBudgetPreview result)
        {
            result = default;

            if (pricesRevision != FinancialRevision || pricesIsland != island)
            {
                placementBudget = new PlacementBudget(economy, island);
                pricesRevision = FinancialRevision;
                pricesIsland = island;
            }
            return placementBudget.TryPreview(itemId, price,
                wasSaved, present, prior, out result);
        }

        public ConstructionBudgetPreview PreviewLayout(string islandId,IEnumerable<string> previous,IConstructionLayout next)
        {
            EnsureAvailable();if(!owned.Contains(islandId))throw new InvalidOperationException("岛屿尚未拥有。");
            return economy.Preview(islandId, previous,next);
        }
        void NotifyChanged(bool financial=true){if(financial)FinancialRevision++;if(Changed==null)return;foreach(Action listener in Changed.GetInvocationList())try{listener();}catch(Exception error){Debug.LogException(error);}}
        public void Advance(DateTime now){if(blocked)return;if(account.Pending.IsFaulted){blocked=true;Debug.LogError("岛屿存档写入失败："+account.Pending.Exception.GetBaseException().Message);return;}economy.Settle(now);NotifyChanged(false);}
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

    }
}

namespace PearlTide.Presentation
{
    // Unity serialization is confined to the save boundary.
    public sealed class IslandEconomy : ResortLedger
    {
        readonly IEconomyAccount account;

        public IslandEconomy(IEconomyAccount storage, long initialWallet, DateTime now) : base(initialWallet, now)
        {
            account = storage;
            var snapshot=storage.ReadBalance();
            if(snapshot!=null)Restore(snapshot);
        }

        public string Capture() => JsonUtility.ToJson(StateForSave(), true);
        public void Restore(string json) => LoadState(JsonUtility.FromJson<State>(json));
        public void Save() => account.SaveBalance(Capture());
    }
}
