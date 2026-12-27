using System;
using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    public sealed class YachtBuildingHandler : SpecialBuildingHandler
    {
        public override string NodeKind => YachtNode.Kind;
        public YachtDefinition definition;
        public override string DefinitionId=>definition?definition.id:null;
        public override Sprite Icon=>definition?definition.icon:null;
        public override bool Supports(BuildingNode node)=>node is YachtNode;
        public override void ValidateConfiguration()
        {
            if (!definition || !definition.marinaPrefab || !definition.vesselPrefab || !definition.editorUIPrefab ||
                !definition.marinaPrefab.TryGetComponent<YachtMarina>(out var marina) || !marina.Berth ||
                !definition.vesselPrefab.TryGetComponent<YachtView>(out var view) || !view.HasControls)
                throw new InvalidOperationException("帆船、泊位或驾驶位配置缺失。");
        }
        public override string Create(BuildingSession session,string definitionId,string parentId,Vector3 position)
        {
            var id=Guid.NewGuid().ToString("N");
            session.Execute(GameText.Get("YachtBuildingHandler.Create"),d=>d.nodes.Add(new YachtNode{id=id,parentId=parentId,definitionId=definitionId,transform=new NodeTransform{position=position}}));return id;
        }
        public override void CreateView(BuildingNode node,GameObject root)
        {
            var marina=Instantiate(definition.marinaPrefab,root.transform,false);marina.name="Marina";
            var vessel=Instantiate(definition.vesselPrefab,root.transform,false);vessel.name="Yacht";
            vessel.GetComponent<YachtView>().Bind(marina.GetComponent<YachtMarina>(),Owner);
        }
        public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)=>root.GetComponentInChildren<YachtView>(true).Configure((YachtNode)node);
        public override bool CapturesDrag(Vector2 pixel)=>GetComponent<YachtRouteEditor>().CapturesDrag(pixel);
        public override bool IsEditing=>GetComponent<YachtRouteEditor>()&&GetComponent<YachtRouteEditor>().IsEditing;
        public override void CloseEditor(){var editor=GetComponent<YachtRouteEditor>();if(editor)editor.End();}
        public override void RefreshSelection(BuildingNode node){var editor=GetComponent<YachtRouteEditor>();if(editor)editor.SelectionChanged();}
    }
}
