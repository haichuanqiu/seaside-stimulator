using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal interface IWalkPointPlacementTool
    {
        string PickWalkPoint(BuildingDefinition definition, Ray ray, Transform actor, ref Transform first, ref Vector3 local);
    }

    // A model prefab can provide a different pointer interaction for placing this item.
    public interface IBuildingPlacementTool
    {
        string Hint { get; }
        int RequiredSupports { get; }
        void Preview(IslandBuildingEditor editor,Vector2 pointer);
        void Place(IslandBuildingEditor editor,Vector2 pointer,bool repeat);
    }
}
