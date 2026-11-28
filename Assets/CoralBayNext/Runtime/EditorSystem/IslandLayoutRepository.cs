using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    // The active slot is resolved when opening a store, including reads of an unloaded island.
    internal sealed class IslandLayoutRepository
    {
        readonly Func<string,bool> definitionExists;
        readonly Func<Task> pendingWrites;
        internal IslandLayoutRepository(Func<string,bool> definitionExists, Func<Task> pendingWrites)
        {
            this.definitionExists = definitionExists;
            this.pendingWrites = pendingWrites;
        }

        internal BuildingStore Open(ArrivalIslandDefinition island)
        {
            string id = island.islandId;
            if (string.IsNullOrEmpty(id) || !System.Linq.Enumerable.All(id,c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                throw new InvalidDataException("Invalid island ID: " + id);
            return new BuildingStore(Path.Combine(IslandSaveSlot.Root,"BuildingLayouts",id+".json"),definitionExists);
        }

        internal BuildingDocument Read(ArrivalIslandDefinition island)
        {
            pendingWrites().GetAwaiter().GetResult();
            var store = Open(island);
            return File.Exists(store.Path) ? store.Load() : store.Decode(island.layoutSave.text);
        }

        internal async Task<BuildingDocument> ReadAsync(ArrivalIslandDefinition island, CancellationToken cancellation)
        {
            var store = Open(island);
            var defaultLayout = island.layoutSave.text;
            await pendingWrites();
            cancellation.ThrowIfCancellationRequested();
            return await store.LoadOrDefaultAsync(defaultLayout,cancellation);
        }
    }
}
