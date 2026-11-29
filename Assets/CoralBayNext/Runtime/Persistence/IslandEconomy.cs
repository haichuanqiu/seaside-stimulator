using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Rates are cached with the settlement timestamp so offline income uses the last saved layout.
    public sealed class IslandEconomy
    {
        [Serializable] sealed class IslandAccount
        {
            public string islandId;
            public double incomePerMinute, unclaimed;
            public long views, bookings;
        }
        [Serializable] sealed class State
        {
            public int version=1;
            public long wallet;
            public string settledAtUtc;
            public List<IslandAccount> islands=new List<IslandAccount>();
            public List<ConstructionEntry> construction=new List<ConstructionEntry>();
            public List<string> purchases=new List<string>();
            public List<string> receipts=new List<string>();
            public bool constructionPaused;
        }
        readonly string path;
        State state;
        HashSet<string> pendingIds;
        DateTime settledAt;
        public long Wallet=>state.wallet;
        public bool ConstructionPaused=>state.constructionPaused;

        public IslandEconomy(string savePath,long initialWallet,DateTime now)
        {
            path=savePath;
            if(File.Exists(path))
            {
                state=JsonUtility.FromJson<State>(File.ReadAllText(path));
                if(state==null||state.version!=1||state.wallet<0||state.islands==null||!DateTime.TryParse(state.settledAtUtc,null,System.Globalization.DateTimeStyles.RoundtripKind,out settledAt))
                    throw new InvalidDataException("经济存档无效，未覆盖原文件。");
                var ids=new HashSet<string>();
                foreach(var account in state.islands)
                    if(account==null||string.IsNullOrEmpty(account.islandId)||!ids.Add(account.islandId)||!Valid(account.incomePerMinute)||!Valid(account.unclaimed)||account.views<0||account.bookings<0)
                        throw new InvalidDataException("岛屿经济数据无效，未覆盖原文件。");
                if(state.construction==null)state.construction=new List<ConstructionEntry>();
                state.purchases ??= new List<string>();
                state.receipts ??= new List<string>();
                NormalizeParts();
                settledAt=settledAt.ToUniversalTime();
            }
            else {state=new State{wallet=Math.Max(0,initialWallet)};settledAt=now.ToUniversalTime();}
        }
        static bool Valid(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0;
        void NormalizeParts()
        {
            var ids=new HashSet<string>();foreach(var entry in state.construction)
            {
                if(entry==null||string.IsNullOrEmpty(entry.islandId)||string.IsNullOrEmpty(entry.nodeId)||entry.price<0)throw new InvalidDataException("建筑清单数据无效。");
                if(entry.parts==null||entry.parts.Count==0)entry.parts=new List<ConstructionPart>{new ConstructionPart{nodeId=entry.nodeId,definitionId=entry.definitionId,name=entry.name,price=entry.price}};
                foreach(var part in entry.parts)if(part==null||string.IsNullOrEmpty(part.nodeId)||part.price<0||!ids.Add(entry.islandId+"/"+part.nodeId))throw new InvalidDataException("建筑清单数据无效。");
            }
        }
        public string Capture(){state.settledAtUtc=settledAt.ToString("o");return JsonUtility.ToJson(state,true);}
        public IslandEconomy PreviewClone(){var clone=(IslandEconomy)MemberwiseClone();clone.state=JsonUtility.FromJson<State>(Capture());clone.NormalizeParts();clone.pendingIds=null;return clone;}
        public void Restore(string json){state=JsonUtility.FromJson<State>(json);NormalizeParts();pendingIds=null;settledAt=DateTime.Parse(state.settledAtUtc,null,System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();}
        public IEnumerable<ConstructionEntry> Entries=>state.construction;
        public void AddMoney(long amount){if(amount<=0)throw new ArgumentOutOfRangeException(nameof(amount));state.wallet=checked(state.wallet+amount);}
        public IEnumerable<string> Purchased => state.purchases;
        public bool HasReceipt(string key) => state.receipts.Contains(key);
        public void RecordPublication(string islandId,string key,long amount,int views,int bookings)
        {
            AddMoney(amount);
            var account=Account(islandId);
            account.views=checked(account.views+views);
            account.bookings=checked(account.bookings+bookings);
            state.receipts.Add(key);
        }
        public void Purchase(string id,int price) { state.wallet=checked(state.wallet-price);state.purchases.Add(id); }
        public bool IsPending(string islandId,string nodeId)
        {
            if(pendingIds==null){pendingIds=new HashSet<string>();foreach(var entry in state.construction)if(entry.pending)foreach(var part in entry.parts)pendingIds.Add(entry.islandId+"/"+part.nodeId);}
            return pendingIds.Contains(islandId+"/"+nodeId);
        }
        public void RemoveBuilding(string islandId,string nodeId)
        {
            var entry=state.construction.Find(x=>x.islandId==islandId&&x.parts.Any(p=>p.nodeId==nodeId));if(entry==null)return;
            var part=entry.parts.Find(p=>p.nodeId==nodeId);if(!entry.pending)state.wallet=checked(state.wallet+part.price);
            entry.parts.Remove(part);entry.price-=part.price;
            if(entry.parts.Count==0)state.construction.Remove(entry);
            else if(entry.nodeId==nodeId){var first=entry.parts[0];entry.nodeId=first.nodeId;entry.definitionId=first.definitionId;entry.name=first.name;}
            pendingIds=null;
        }
        public void AddGroup(string islandId,List<ConstructionPart> parts)
        {
            if(parts.Count==0)return;long price=0;foreach(var part in parts)price=checked(price+part.price);
            if(price==0)return;
            bool pending=state.constructionPaused||state.construction.Exists(x=>x.pending)||state.wallet<price;
            if(!pending)state.wallet-=price;
            var first=parts[0];state.construction.Add(new ConstructionEntry{islandId=islandId,nodeId=first.nodeId,definitionId=first.definitionId,name=first.name,price=price,pending=pending,parts=parts});pendingIds=null;
        }
        public bool AppendToPendingAncestor(string islandId,BuildingNode node,BuildingDocument doc,ConstructionPart part)
        {
            for(var parent=doc.Find(node.parentId);parent!=null;parent=doc.Find(parent.parentId))
            {
                var entry=state.construction.Find(x=>x.pending&&x.islandId==islandId&&x.nodeId==parent.id);
                if(entry==null)continue;entry.parts.Add(part);entry.price=checked(entry.price+part.price);pendingIds=null;return true;
            }
            return false;
        }
        public void MergePendingDescendants(string islandId,BuildingDocument doc)
        {
            foreach(var root in state.construction.ToArray())
            {
                if(!root.pending||root.islandId!=islandId||doc.Find(root.nodeId)==null)continue;
                foreach(var child in state.construction.ToArray())
                {
                    if(child==root||!child.pending||child.islandId!=islandId||doc.Find(child.nodeId)==null||!doc.IsInside(child.nodeId,root.nodeId))continue;
                    root.parts.AddRange(child.parts);root.price=checked(root.price+child.price);state.construction.Remove(child);
                }
            }
            pendingIds=null;
        }
        public List<string> DetachMovedParts(string islandId,BuildingDocument doc)
        {
            var detached=new List<string>();
            foreach(var entry in state.construction.ToArray())
            {
                if(!entry.pending||entry.islandId!=islandId||doc.Find(entry.nodeId)==null)continue;
                foreach(var part in entry.parts.ToArray())
                {
                    if(part.nodeId==entry.nodeId||doc.Find(part.nodeId)==null||doc.IsInside(part.nodeId,entry.nodeId))continue;
                    entry.parts.Remove(part);entry.price-=part.price;detached.Add(part.nodeId);
                }
            }
            pendingIds=null;return detached;
        }
        public void RefreshPendingPrices(string islandId,BuildingDocument doc,Func<BuildingNode,int?> constructionPrice)
        {
            foreach(var entry in state.construction)if(entry.pending&&entry.islandId==islandId)
            {
                long price=0;
                foreach(var part in entry.parts)
                {
                    var node=doc.Find(part.nodeId);
                    if(node != null && constructionPrice(node) is int cost)
                    {
                        part.price=Math.Max(0,cost);
                        part.definitionId=node.AssetId;
                        part.name=node.name;
                    }
                    price=checked(price+part.price);
                }
                entry.price=price;
                var root=doc.Find(entry.nodeId);if(root!=null)entry.name=root.name;
            }
        }
        public void SetPaused(bool value)=>state.constructionPaused=value;
        public bool ProcessQueue(HashSet<string> completedIslands = null)
        {
            if(state.constructionPaused)return false;bool changed=false;
            foreach(var entry in state.construction)
            {
                if(!entry.pending)continue;if(state.wallet<entry.price)break;
                state.wallet-=entry.price;entry.pending=false;changed=true;
                completedIslands?.Add(entry.islandId);
            }
            if(changed)pendingIds=null;return changed;
        }
        IslandAccount Account(string islandId)
        {
            var account=state.islands.Find(item=>item.islandId==islandId);
            if(account==null){account=new IslandAccount{islandId=islandId};state.islands.Add(account);}
            return account;
        }
        public IslandEconomySnapshot GetIsland(string islandId)
        {
            var account=state.islands.Find(item=>item.islandId==islandId);
            return account==null?new IslandEconomySnapshot(islandId,0,0):new IslandEconomySnapshot(account.islandId,account.incomePerMinute,account.unclaimed,account.views,account.bookings);
        }
        public void Settle(DateTime now)
        {
            now=now.ToUniversalTime();if(now<=settledAt)return;
            double minutes=(now-settledAt).TotalMinutes;
            foreach(var account in state.islands)account.unclaimed+=account.incomePerMinute*minutes;
            settledAt=now;
        }
        public void SetRate(string islandId,double rate,DateTime now)
        {
            if(!Valid(rate))throw new ArgumentOutOfRangeException(nameof(rate));
            Settle(now);Account(islandId).incomePerMinute=rate;
        }
        public void Collect(IEnumerable<string> islandIds,DateTime now)
        {
            Settle(now);
            foreach(var id in islandIds)
            {
                var account=Account(id);long whole=(long)Math.Min(Math.Floor(account.unclaimed),long.MaxValue-state.wallet);
                state.wallet+=whole;account.unclaimed-=whole;
            }
        }
        public void Save()
        {
            state.settledAtUtc=settledAt.ToString("o");
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp";
            try
            {
                File.WriteAllText(temp,JsonUtility.ToJson(state,true));
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
