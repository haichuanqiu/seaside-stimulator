using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // The active slot is resolved when opening a store, including reads of an unloaded island.
    public sealed class IslandLayoutRepository
    {
        readonly Func<string,bool> definitionExists;
        readonly Func<Task> pendingWrites;
        readonly Func<BuildingDocument,BuildingNode,bool> canRestore;
        public IslandLayoutRepository(Func<string,bool> definitionExists, Func<Task> pendingWrites,Func<BuildingDocument,BuildingNode,bool> canRestore=null)
        {
            this.definitionExists = definitionExists;
            this.pendingWrites = pendingWrites;
            this.canRestore=canRestore;
        }

        public BuildingStore Open(string id)
        {
            if (string.IsNullOrEmpty(id) || !System.Linq.Enumerable.All(id,c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                throw new InvalidDataException("Invalid island ID: " + id);
            return new BuildingStore(Path.Combine(IslandSaveSlot.ConstructionRoot,"BuildingLayouts",id+".json"),definitionExists,canRestore);
        }

        public BuildingDocument Read(string id, string defaultLayout)
        {
            pendingWrites().GetAwaiter().GetResult();
            var store = Open(id);
            return File.Exists(store.Path) ? store.Load() : store.Decode(defaultLayout);
        }

        public async Task<BuildingDocument> ReadAsync(string id, string defaultLayout, CancellationToken cancellation)
        {
            var store = Open(id);
            await pendingWrites();
            cancellation.ThrowIfCancellationRequested();
            return await store.LoadOrDefaultAsync(defaultLayout,cancellation);
        }
    }
}
