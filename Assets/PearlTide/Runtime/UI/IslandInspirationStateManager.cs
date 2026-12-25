using UnityEngine;
namespace PearlTide.Presentation
{
    public sealed class IslandInspirationStateManager : MonoBehaviour
    {
        public InspirationPanel panel;
        public void Load(ArrivalIslandDefinition island) =>
            panel.BindSave(new InspirationSave(island.islandId));
        public void Clear(){if(panel)panel.ClearIsland();}
    }
}
