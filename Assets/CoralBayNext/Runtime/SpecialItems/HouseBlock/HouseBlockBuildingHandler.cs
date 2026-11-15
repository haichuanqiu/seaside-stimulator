using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class HouseBlockBuildingHandler : SpecialBuildingHandler
    {
        public override string DefinitionId => Owner.houseBlockCatalog?Owner.houseBlockCatalog.items.OfType<HouseBlockDefinition>().FirstOrDefault()?.id:null;
        public HouseBlockDefinition Definition(string id) => Owner.houseBlockCatalog?Owner.houseBlockCatalog.FindDefinition(id) as HouseBlockDefinition:null;
        public override bool SupportsDefinition(string id) => Definition(id);
        public override bool Supports(BuildingNode node) => node is HouseBlockNode;
        public override string NodeDefinitionId(BuildingNode node) => ((HouseBlockNode)node).definitionId;
        public override bool IsEditing => UI is HouseBlockEditorUI ui && ui.Editing;
        public override void CloseEditor(){if(UI is HouseBlockEditorUI ui)ui.End();}
        public override void RefreshSelection(BuildingNode node){if(UI is HouseBlockEditorUI ui)ui.Refresh();}
        public override void ValidateConfiguration()
        {
            var definitions=Owner.houseBlockCatalog?Owner.houseBlockCatalog.items.OfType<HouseBlockDefinition>().ToArray():Array.Empty<HouseBlockDefinition>();
            if(definitions==null||definitions.Length==0||definitions.Any(d=>!d||!d.basePrefab||!d.editorUIPrefab)||definitions.Select(d=>d.id).Distinct().Count()!=definitions.Length)throw new InvalidOperationException("房屋体块的 Definition、Base Prefab 或编辑 UI 未配置。");
        }
        public override string Create(BuildingSession session,string definitionId,string parentId,Vector3 position)
        {
            var d=Definition(definitionId);var id=Guid.NewGuid().ToString("N");
            session.Execute("创建房屋体块",doc=>doc.nodes.Add(new HouseBlockNode{id=id,parentId=parentId,name=d.displayName,definitionId=d.id,transform=new NodeTransform{position=position},frontEave=d.defaultEave,backEave=d.defaultEave}));return id;
        }
        public override void CreateView(BuildingNode node,GameObject root) => Instantiate(Definition(((HouseBlockNode)node).definitionId).basePrefab,root.transform,false);
                public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)
        {
            var data=(HouseBlockNode)node;var view=root.GetComponentInChildren<HouseBlockView>();view.transform.localScale=data.dimensions;view.Sync(data);view.floorIndex=data.floorIndex;
            foreach(var part in view.GetComponentsInChildren<HouseVisualPart>(true))part.floorIndex=data.floorIndex+(part.kind==HouseVisualPartKind.Roof?1:0);
        }
    }
}
