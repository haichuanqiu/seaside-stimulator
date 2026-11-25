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
        internal IslandLayoutRepository(Func<string,bool> definitionExists) => this.definitionExists = definitionExists;

        internal BuildingStore Open(ArrivalIslandDefinition island)
        {
            string id = island.islandId;
            if (string.IsNullOrEmpty(id) || !System.Linq.Enumerable.All(id,c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                throw new InvalidDataException("Invalid island ID: " + id);
            return new BuildingStore(Path.Combine(IslandSaveSlot.Root,"BuildingLayouts",id+".json"),definitionExists);
        }

        internal BuildingDocument Read(ArrivalIslandDefinition island)
        {
            var store = Open(island);
            return File.Exists(store.Path) ? store.Load() : store.Decode(island.layoutSave.text);
        }

        internal Task<BuildingDocument> ReadAsync(ArrivalIslandDefinition island, CancellationToken cancellation)
            => Open(island).LoadOrDefaultAsync(island.layoutSave.text,cancellation);
    }
}
