using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandBuildingStateManager : MonoBehaviour
    {
        public IslandBuildingEditor editor;
        public System.Threading.Tasks.Task<BuildingDocument> ReadAsync(ArrivalIslandDefinition island)=>editor.Layouts.ReadAsync(island, destroyCancellationToken);
        public Awaitable LoadAsync(ArrivalIslandDefinition island,Transform root,BuildingDocument document)=>editor.LoadIslandAsync(island,root,document);
        public void Clear(){if(editor)editor.CloseIsland();}
    }
}
