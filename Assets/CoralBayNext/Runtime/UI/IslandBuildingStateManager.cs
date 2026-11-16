using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandBuildingStateManager : MonoBehaviour
    {
        public IslandBuildingEditor editor;
        public BuildingDocument Read(ArrivalIslandDefinition island)=>editor.ReadSavedLayout(island);
        public void Load(ArrivalIslandDefinition island,Transform root,BuildingDocument document)=>editor.LoadIsland(island,root,document);
        public void Clear(){if(editor)editor.CloseIsland();}
    }
}
