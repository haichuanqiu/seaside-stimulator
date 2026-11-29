using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairDefinition : BuildingDefinition, IBuildingPlacementTool
    {
        public override string NodeKind => CoralBayNext.Model.Buildings.BezierStairNode.DefinitionId;
        public Material treadMaterial;
        public override IBuildingPlacementTool PlacementTool => this;
        public string Hint => "点击楼层放置室内楼梯，或点击室外表面确定楼梯起点。";
        public int RequiredSupports => 0;
        public void Preview(IslandBuildingEditor editor, Vector2 pointer) =>
            ((BezierStairHandler)editor.HandlerFor(id)).Preview(this, pointer);
        public void Place(IslandBuildingEditor editor, Vector2 pointer, bool repeat) =>
            ((BezierStairHandler)editor.HandlerFor(id)).Pick(this, pointer, repeat);
    }
}
