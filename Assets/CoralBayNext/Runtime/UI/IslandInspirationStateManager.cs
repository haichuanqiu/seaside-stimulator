using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandInspirationStateManager : MonoBehaviour
    {
        public InspirationPanel panel;
        public void Load(ArrivalIslandDefinition island, IIslandItemWriter items) =>
            panel.BindSave(new InspirationSave(island.islandId), items);
        public void Clear(){if(panel)panel.ClearIsland();}
    }
}
