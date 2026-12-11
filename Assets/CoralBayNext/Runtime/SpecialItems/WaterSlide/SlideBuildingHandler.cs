using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class SlideBuildingHandler : BezierStairHandler
    {
        public WaterSlideDefinition slideDefinition;
        public override string NodeKind=>SlideNode.Kind;
        public override string DefinitionId=>slideDefinition.id;
        public override bool Supports(BuildingNode node)=>node is SlideNode;
        public override bool SupportsDefinition(string id)=>Owner.FindDefinition(id) is WaterSlideDefinition;
        internal override CurvePathTool BindTool(CurvePathEditorUI view)
        {
            pathTool=GetComponent<WaterSlidePathEditor>() ?? gameObject.AddComponent<WaterSlidePathEditor>();
            pathTool.stairHandler=this;
            return pathTool;
        }
        public override Sprite Icon=>slideDefinition.icon;
        public override void ValidateConfiguration(){if(!slideDefinition || !slideDefinition.basePrefab)throw new InvalidOperationException("Missing slide prefab.");}
        protected override BezierStairNode NewPathNode(string id)=>new SlideNode{definitionId=id};
        protected override void AddCompanions(BuildingDocument doc,BezierStairNode slide,string id)
        {
            if(((WaterSlideDefinition)Owner.FindDefinition(id)).withLanding)
                SlidePathOperations.AddLanding(doc,slide);
        }
        public override void CreateView(BuildingNode node,GameObject root)=>Instantiate(slideDefinition.basePrefab,root.transform,false);
        internal override void PreviewGeometry(BezierStairNode slide,GameObject root,Vector3[] controls,float width,RibbonBezierPath path)
            =>root.GetComponentInChildren<WaterSlideView>().Present(controls,width);
        public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)
        {
            var slide=(SlideNode)node;
            PreviewGeometry(slide,root,anchors.StairControls(slide),slide.width,slide.path);
        }
    }
}