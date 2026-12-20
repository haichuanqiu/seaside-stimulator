using UnityEngine;

namespace CoralBayNext.Presentation
{
    public class BezierStairDefinition : BuildingDefinition, IBuildingPlacementTool
    {
        public override string NodeKind => CoralBayNext.Model.Buildings.BezierStairNode.DefinitionId;
        public enum StairShape { Curve, Straight, Corner }
        public StairShape initialShape;
        public Material treadMaterial;

        internal Vector3[] InitialControls(Vector3[] curve, bool indoors = false)
        {
            if(initialShape==StairShape.Curve)return curve;
            var end=curve[^1];
            if(initialShape==StairShape.Straight)
            {
                if (indoors)
                    end = Vector3.up * end.y + Vector3.forward * Vector3.ProjectOnPlane(end, Vector3.up).magnitude;
                return new[]{Vector3.zero,end/3f,end*2f/3f,end};
            }
            var half=end*.5f;
            var corner=half+new Vector3(-half.z,0,half.x);
            return new[]{Vector3.zero,corner/3f,corner*2f/3f,corner,
                Vector3.Lerp(corner,end,1f/3f),Vector3.Lerp(corner,end,2f/3f),end};
        }
        public override IBuildingPlacementTool PlacementTool => this;
        public string Hint => GameText.Get("BezierStairDefinition.Hint");
        public int RequiredSupports => 0;
        public void Preview(IslandBuildingEditor editor, Vector2 pointer) =>
            ((BezierStairHandler)editor.HandlerFor(id)).Preview(this, pointer);
        public void Place(IslandBuildingEditor editor, Vector2 pointer, bool repeat) =>
            ((BezierStairHandler)editor.HandlerFor(id)).Pick(this, pointer, repeat);
    }
}
