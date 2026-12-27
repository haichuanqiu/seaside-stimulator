using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // One producer (the game thread), one worker. A queued write always represents
    // a complete layout plus its matching economy state, even for a one-item edit.
    public sealed class LayoutWriteQueue
    {
        readonly object gate = new();
        readonly List<Action> pendingChanges = new();
        Action pendingWrite;
        bool running;
        Exception failure;
        BuildingDocument baseline;
        BuildingDocument replica;
        public string IslandId { get; private set; }
        public Task Completion { get; private set; } = Task.CompletedTask;

        public void Flush() => Completion.GetAwaiter().GetResult();

        // A synchronous commit can modify the baseline in place.
        public void InvalidateReplica()
        {
            baseline = null;
            replica = null;
        }

        public void Enqueue(string path, string island, BuildingDocument previous, BuildingDocument next,
            string finances, ItemNode item, bool insert)
        {
            if (island != IslandId) Flush();
            bool reset = item == null || baseline != previous || IslandId != island;
            // Only the worker may inspect this private replica after handoff.
            var snapshot = reset ? (item == null ? next : previous).Copy() : replica;
            var change = (ItemNode)item?.Copy();
            lock (gate)
            {
                if (failure != null) throw new IOException("岛屿存档写入失败。", failure);
                IslandId = island;
                baseline = item == null ? next : previous;
                replica = snapshot;
                if (reset) pendingChanges.Clear();
                if (change != null) pendingChanges.Add(() => snapshot.ApplySavedItem(change, insert));
                pendingWrite = () => Write(path, island, snapshot, finances);
                if (running) return;
                running = true;
                Completion = PearlTide.Simulation.PlayerWork.Run(Drain);
            }
        }

        static void Write(string path, string island, BuildingDocument snapshot, string finances)
        {
            var json = BuildingStore.SerializeSnapshot(snapshot);
            try { ConstructionJournal.Commit(path, island, json, finances); }
            catch (IOException)
            {
                if (ConstructionJournal.HasPending(path)) ConstructionJournal.Recover(path);
                else ConstructionJournal.Commit(path, island, json, finances);
            }
        }

        void Drain()
        {
            while (true)
            {
                Action write;
                Action[] changes;
                lock (gate)
                {
                    if (pendingWrite == null) { running = false; return; }
                    write = pendingWrite;
                    pendingWrite = null;
                    changes = pendingChanges.ToArray();
                    pendingChanges.Clear();
                }
                try
                {
                    foreach (var change in changes) change();
                    write();
                }
                catch (Exception error)
                {
                    lock (gate) { failure = error; running = false; }
                    throw;
                }
            }
        }
    }
}
