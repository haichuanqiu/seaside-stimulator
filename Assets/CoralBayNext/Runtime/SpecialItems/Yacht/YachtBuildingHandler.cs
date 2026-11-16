using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class YachtBuildingHandler : SpecialBuildingHandler
    {
        public YachtDefinition definition;
        public override string DefinitionId=>definition?definition.id:null;
        public override Sprite Icon=>definition?definition.icon:null;
        public override bool Supports(BuildingNode node)=>node is YachtNode;
        public override string NodeDefinitionId(BuildingNode node)=>((YachtNode)node).definitionId;
        public override void ValidateConfiguration(){if(!definition||!definition.marinaPrefab||!definition.vesselPrefab||!definition.editorUIPrefab)throw new InvalidOperationException("帆船配置缺失。");}
        public override string Create(BuildingSession session,string definitionId,string parentId,Vector3 position)
        {
            var id=Guid.NewGuid().ToString("N");
            session.Execute("放置帆船码头",d=>d.nodes.Add(new YachtNode{id=id,parentId=parentId,name=definition.displayName,definitionId=definitionId,transform=new NodeTransform{position=position}}));return id;
        }
        public override void CreateView(BuildingNode node,GameObject root)
        {
            var marina=Instantiate(definition.marinaPrefab,root.transform,false);marina.name="Marina";
            var vessel=Instantiate(definition.vesselPrefab,root.transform,false);vessel.name="Yacht";
            var view=root.AddComponent<YachtView>();view.marina=marina.transform;view.vessel=vessel.transform;view.editor=Owner;
        }
        public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)=>root.GetComponent<YachtView>().Configure((YachtNode)node);
        public override bool IsEditing=>GetComponent<YachtRouteEditor>()&&GetComponent<YachtRouteEditor>().IsEditing;
        public override void CloseEditor(){var editor=GetComponent<YachtRouteEditor>();if(editor)editor.End();}
        public override void RefreshSelection(BuildingNode node){var editor=GetComponent<YachtRouteEditor>();if(editor)editor.SelectionChanged();}
    }
}
