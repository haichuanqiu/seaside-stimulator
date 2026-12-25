using UnityEngine;
namespace PearlTide.Model.Buildings
{
    public sealed class SlideNode : BezierStairNode
    {
        public const string Kind="slide";
        public string definitionId="water-slide";
        public SlideNode()
        {
            path.AutoGrade=true;
            path.SetControlPoints(new[]{new Vector3(0,3,0),new Vector3(4,3,0),new Vector3(8,-1,2),new Vector3(12,-1.6f,3)});
        }
        public override string AssetId=>definitionId;
        public override string Type=>Kind;
        public override BuildingNode Copy()=>new SlideNode{id=id,parentId=parentId,definitionId=definitionId,
            transform=transform.Copy(),path=(RibbonBezierPath)path.Copy(),startAnchor=startAnchor?.Copy(),endAnchor=endAnchor?.Copy()};
    }
}
