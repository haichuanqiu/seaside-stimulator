using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PearlTide.Simulation
{
    // Rates are cached with the settlement timestamp so offline income uses the last saved layout.
    public class ResortLedger
    {
        [Serializable] protected sealed class IslandAccount
        {
            public string islandId;
            public double incomePerMinute, unclaimed;
            public long views, bookings;
        }
        [Serializable] protected sealed class State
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
        State state;
        HashSet<(string island, string node)> pendingIds;
        DateTime settledAt;
        public long Wallet=>state.wallet;
        public bool ConstructionPaused=>state.constructionPaused;

        public ResortLedger(long initialWallet, DateTime now)
        {
            state = new State { wallet = Math.Max(0, initialWallet) };
            settledAt = now.ToUniversalTime();
        }

        protected void LoadState(State loaded)
        {
            if (loaded == null || loaded.version != 1 || loaded.wallet < 0 || loaded.islands == null ||
                loaded.construction == null || loaded.purchases == null || loaded.receipts == null ||
                !DateTime.TryParse(loaded.settledAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var timestamp))
                throw new InvalidDataException("经济存档无效，未覆盖原文件。");
            var ids = new HashSet<string>();
            foreach (var account in loaded.islands)
                if (account == null || string.IsNullOrEmpty(account.islandId) || !ids.Add(account.islandId) ||
                    !Valid(account.incomePerMinute) || !Valid(account.unclaimed) || account.views < 0 || account.bookings < 0)
                    throw new InvalidDataException("岛屿经济数据无效，未覆盖原文件。");
            ValidateParts(loaded);
            state = loaded;
            pendingIds = null;
            settledAt = timestamp.ToUniversalTime();
        }

        protected State StateForSave()
        {
            state.settledAtUtc = settledAt.ToString("o");
            return state;
        }

        static bool Valid(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0;
        static void ValidateParts(State state)
        {
            var ids = new HashSet<(string, string)>();
            foreach (var entry in state.construction)
            {
                if (entry == null || string.IsNullOrEmpty(entry.islandId) || string.IsNullOrEmpty(entry.nodeId) ||
                    entry.price < 0 || entry.parts == null || entry.parts.Count == 0)
                    throw new InvalidDataException("建筑清单数据无效。");
                foreach (var part in entry.parts)
                    if (part == null || string.IsNullOrEmpty(part.nodeId) || part.price < 0 ||
                        !ids.Add((entry.islandId, part.nodeId)))
                        throw new InvalidDataException("建筑清单数据无效。");
            }
        }

        ResortLedger CopyConstructionQueue()
        {
            var result = new ResortLedger(Wallet, settledAt);
            result.state.constructionPaused = ConstructionPaused;
            foreach (var entry in state.construction) result.state.construction.Add(entry.Copy());
            return result;
        }

        public IEnumerable<ConstructionEntry> Entries => state.construction;
        public IEnumerable<string> Purchased => state.purchases;
        public bool HasReceipt(string key) => state.receipts.Contains(key);

        public void AddMoney(long amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            state.wallet = checked(state.wallet + amount);
        }

        public void RecordPublication(string islandId, string key, long amount, int views, int bookings)
        {
            if (views < 0 || bookings < 0 || string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("无效的岛屿宣传记录");
            if (HasReceipt(key)) return;
            var account = Account(islandId);
            var nextViews = checked(account.views + views);
            var nextBookings = checked(account.bookings + bookings);
            AddMoney(amount);
            account.views = nextViews;
            account.bookings = nextBookings;
            state.receipts.Add(key);
        }

        public void Purchase(string id, int price)
        {
            if (price < 0 || price > Wallet || state.purchases.Contains(id))
                throw new InvalidOperationException("无法购买岛屿。");
            state.wallet -= price;
            state.purchases.Add(id);
        }

        public bool IsPending(string islandId, string nodeId)
        {
            if (pendingIds == null)
            {
                pendingIds = new();
                foreach (var entry in state.construction)
                    if (entry.pending)
                        foreach (var part in entry.parts) pendingIds.Add((entry.islandId, part.nodeId));
            }
            return pendingIds.Contains((islandId, nodeId));
        }

        public void RemoveBuilding(string islandId, string nodeId)
        {
            var entry = state.construction.Find(x => x.islandId == islandId && x.parts.Any(p => p.nodeId == nodeId));
            if (entry == null) return;
            var part = entry.parts.Find(p => p.nodeId == nodeId);
            if (!entry.pending) state.wallet = checked(Wallet + part.price);
            entry.parts.Remove(part);
            entry.price -= part.price;
            if (entry.parts.Count == 0) state.construction.Remove(entry);
            else if (entry.nodeId == nodeId)
            {
                var first = entry.parts[0];
                entry.nodeId = first.nodeId;
                entry.definitionId = first.definitionId;
            }
            pendingIds = null;
        }

        public void AddGroup(string islandId, List<ConstructionPart> parts) =>
            EnqueueGroup(islandId, parts, ConstructionPaused || state.construction.Exists(x => x.pending));

        bool EnqueueGroup(string islandId, List<ConstructionPart> parts, bool defer)
        {
            long price = 0;
            foreach (var part in parts) price = checked(price + part.price);
            if (price == 0) return defer;
            bool pending = defer || Wallet < price;
            if (!pending) state.wallet -= price;
            var first = parts[0];
            state.construction.Add(new ConstructionEntry
            {
                islandId = islandId, nodeId = first.nodeId, definitionId = first.definitionId,
                price = price, pending = pending, parts = parts
            });
            pendingIds = null;
            return pending;
        }

        public void SetPaused(bool value) => state.constructionPaused = value;

        public bool ProcessQueue(HashSet<string> completedIslands = null)
        {
            if (ConstructionPaused) return false;
            bool changed = false;
            foreach (var entry in state.construction)
            {
                if (!entry.pending) continue;
                if (Wallet < entry.price) break;
                state.wallet -= entry.price;
                entry.pending = false;
                changed = true;
                completedIslands?.Add(entry.islandId);
            }
            if (changed) pendingIds = null;
            return changed;
        }

        IslandAccount Account(string islandId)
        {
            var account = state.islands.Find(item => item.islandId == islandId);
            if (account != null) return account;
            account = new IslandAccount { islandId = islandId };
            state.islands.Add(account);
            return account;
        }

        public IslandEconomySnapshot GetIsland(string islandId)
        {
            var account = state.islands.Find(item => item.islandId == islandId);
            return account == null ? new IslandEconomySnapshot(islandId, 0, 0) :
                new IslandEconomySnapshot(islandId, account.incomePerMinute, account.unclaimed, account.views, account.bookings);
        }

        public void Settle(DateTime now)
        {
            now = now.ToUniversalTime();
            if (now <= settledAt) return;
            double minutes = (now - settledAt).TotalMinutes;
            foreach (var account in state.islands) account.unclaimed += account.incomePerMinute * minutes;
            settledAt = now;
        }

        public void SetRate(string islandId, double rate, DateTime now)
        {
            if (!Valid(rate)) throw new ArgumentOutOfRangeException(nameof(rate));
            Settle(now);
            Account(islandId).incomePerMinute = rate;
        }

        public void Collect(IEnumerable<string> islandIds, DateTime now)
        {
            Settle(now);
            foreach (var id in islandIds)
            {
                var account = Account(id);
                long whole = (long)Math.Min(Math.Floor(account.unclaimed), long.MaxValue - Wallet);
                state.wallet += whole;
                account.unclaimed -= whole;
            }
        }
        public ConstructionBudgetPreview Preview(string island, IEnumerable<string> previous, IConstructionLayout next)
        {
            var preview = CopyConstructionQueue();
            preview.ApplyLayout(island, previous, next);
            var paid = new Dictionary<string, (long price, bool pending)>();
            foreach (var entry in Entries)
                if (entry.islandId == island)
                    foreach (var part in entry.parts) paid.Add(part.nodeId, (part.price, entry.pending));

            long cost = 0;
            checked
            {
                foreach (var entry in preview.Entries)
                {
                    if (entry.islandId != island) continue;
                    foreach (var part in entry.parts)
                    {
                        if (!paid.TryGetValue(part.nodeId, out var old)) cost += part.price;
                        else if (old.pending) cost += part.price - old.price;
                        paid.Remove(part.nodeId);
                    }
                }
                foreach (var removed in paid.Values)
                    if (!removed.pending) cost -= removed.price;
            }
            preview.ProcessQueue();
            return new ConstructionBudgetPreview(Wallet, cost, !preview.Entries.Any(e => e.pending), ConstructionPaused);
        }

        public void ApplyLayout(string island, IEnumerable<string> previous, IConstructionLayout next)
        {
            var before = new HashSet<string>(previous);
            var after = new HashSet<string>(next.Ids);
            foreach (var id in before)
                if (!after.Contains(id)) RemoveBuilding(island, id);

            var pending = state.construction.Where(e => e.pending && e.islandId == island && after.Contains(e.nodeId))
                .ToDictionary(e => e.nodeId);
            // Fold each nested order directly into its outermost pending ancestor.
            // A single snapshot avoids scanning the queue for every root/child pair.
            var merged = new HashSet<ConstructionEntry>();
            foreach (var child in pending.Values)
            {
                var root = child;
                for (var p = next.ParentOf(child.nodeId); p != null; p = next.ParentOf(p))
                    if (pending.TryGetValue(p, out var ancestor)) root = ancestor;
                if (root == child) continue;
                root.parts.AddRange(child.parts);
                merged.Add(child);
            }
            state.construction.RemoveAll(merged.Contains);
            foreach (var child in merged) pending.Remove(child.nodeId);
            foreach (var entry in pending.Values)
            {
                entry.parts.RemoveAll(part =>
                {
                    for (var id = part.nodeId; id != null; id = next.ParentOf(id))
                        if (id == entry.nodeId) return false;
                    before.Remove(part.nodeId); // Requeue the moved item under its new owner.
                    return true;
                });
                long total = 0;
                foreach (var part in entry.parts)
                {
                    var spec = next.Describe(part.nodeId);
                    if (spec.DefinitionId != null)
                    {
                        part.price = spec.Price;
                        part.definitionId = spec.DefinitionId;
                    }
                    if (part.nodeId == entry.nodeId) entry.definitionId = part.definitionId;
                    total = checked(total + part.price);
                }
                entry.price = total;
            }
            pendingIds = null;

            var groups = new Dictionary<string, List<ConstructionPart>>();
            var ordered = new List<List<ConstructionPart>>();
            foreach (var id in next.Ids)
            {
                if (before.Contains(id)) continue;
                var spec = next.Describe(id);
                if (!spec.RequiresConstruction) continue;
                var part = new ConstructionPart { nodeId = id, definitionId = spec.DefinitionId, price = spec.Price };
                string root = id;
                for (var p = next.ParentOf(id); p != null; p = next.ParentOf(p))
                {
                    if (pending.TryGetValue(p, out var entry))
                    {
                        Append(entry, part);
                        root = null;
                        break;
                    }
                    if (!before.Contains(p) && next.Describe(p).GroupsChildren) root = p;
                }
                if (root == null) continue;
                if (!groups.TryGetValue(root, out var group))
                {
                    groups.Add(root, group = new List<ConstructionPart>());
                    ordered.Add(group);
                }
                if (root == id) group.Insert(0, part);
                else group.Add(part);
            }
            // The queue is global. Once a group is deferred, every later group waits.
            bool defer = ConstructionPaused || state.construction.Exists(entry => entry.pending);
            foreach (var parts in ordered) defer = EnqueueGroup(island, parts, defer);
        }

        public void AddSingle(string island, ConstructionPart part, Func<string,string> parentOf)
        {
            for (var p = parentOf(part.nodeId); p != null; p = parentOf(p))
            {
                var entry = state.construction.Find(x => x.pending && x.islandId == island && x.nodeId == p);
                if (entry == null) continue;
                Append(entry, part);
                return;
            }
            AddGroup(island, new List<ConstructionPart> { part });
        }

        void Append(ConstructionEntry entry, ConstructionPart part)
        {
            entry.price = checked(entry.price + part.price);
            entry.parts.Add(part);
            pendingIds = null;
        }
    }
}
