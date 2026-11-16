using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandInspirationStateManager : MonoBehaviour
    {
        public InspirationPanel panel;
        public InspirationPanel.Progress Read(ArrivalIslandDefinition island)=>InspirationPanel.ReadProgress(island);
        public void Load(InspirationPanel.Progress progress)=>panel.SetIslandProgress(progress);
        public void Clear(){if(panel)panel.ClearIsland();}
    }
}
