using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandBuildingStateManager : MonoBehaviour
    {
        public IslandBuildingEditor editor;
        [SerializeField] BuildingItemCatalog[] catalogs;
        [SerializeField] GlobalEconomyManager globalEconomy;
        BuildingWorldData data;
        public BuildingWorldData WorldData => data ??= new BuildingWorldData(catalogs,
            () => globalEconomy?.Economy?.PendingLayoutWrites ?? System.Threading.Tasks.Task.CompletedTask);
        public System.Threading.Tasks.Task<BuildingDocument> ReadAsync(ArrivalIslandDefinition island)=>WorldData.ReadAsync(island,destroyCancellationToken);
        public Awaitable LoadAsync(ArrivalIslandDefinition island, Transform root, BuildingDocument document,
            System.Action<float> progress = null) => editor.LoadIslandAsync(island, root, document, progress);
        public void Clear(){if(editor)editor.CloseIsland();}
    }
}
