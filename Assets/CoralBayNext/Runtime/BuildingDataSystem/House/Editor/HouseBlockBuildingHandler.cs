using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class HouseBlockBuildingHandler : SpecialBuildingHandler
    {
        public BuildingItemCatalog catalog;
        public override BuildingItemCatalog DefinitionCatalog=>catalog;
        public override string DefinitionId => catalog?catalog.items.OfType<HouseBlockDefinition>().FirstOrDefault()?.id:null;
        public HouseBlockDefinition Definition(string id) => catalog?catalog.FindDefinition(id) as HouseBlockDefinition:null;
        public override bool SupportsDefinition(string id) => Definition(id);
        public override bool Supports(BuildingNode node) => node is HouseBlockNode;
        public override string NodeDefinitionId(BuildingNode node) => ((HouseBlockNode)node).definitionId;
        public override bool IsEditing => UI is HouseBlockEditorUI ui && ui.Editing;
        public override void CloseEditor(){if(UI is HouseBlockEditorUI ui)ui.End();}
        public override void RefreshSelection(BuildingNode node){if(UI is HouseBlockEditorUI ui)ui.Refresh();}
        public override void ValidateConfiguration()
        {
            var definitions=catalog?catalog.items.OfType<HouseBlockDefinition>().ToArray():Array.Empty<HouseBlockDefinition>();
            if(definitions==null||definitions.Length==0||definitions.Any(d=>!d||!d.editorUIPrefab||d.width<=0||d.depth<=0||d.wallHeight<=0)||definitions.Select(d=>d.id).Distinct().Count()!=definitions.Length)throw new InvalidOperationException("房屋体块定义、尺寸或编辑 UI 未配置。");
        }
        public override string Create(BuildingSession session,string definitionId,string parentId,Vector3 position)
        {
            var d=Definition(definitionId);var id=Guid.NewGuid().ToString("N");
            session.Execute("创建房屋体块",doc=>doc.nodes.Add(new HouseBlockNode{id=id,parentId=parentId,name=d.displayName,definitionId=d.id,roofMaterialId=d.RoofMaterial(null)?.id,transform=new NodeTransform{position=position},frontEave=d.defaultEave,backEave=d.defaultEave}));return id;
        }
        public override void CreateView(BuildingNode node, GameObject root)
        {
            var block = (HouseBlockNode)node;
            var template = Definition(block.definitionId);
            var geometry = new GameObject("Core Volume");
            geometry.transform.SetParent(root.transform, false);
            var view=geometry.AddComponent<HouseBlockView>();view.BuildCore(template);view.DefinitionId=block.definitionId;view.Definition=Definition(block.definitionId);
        }
        public override void PreserveReplacementState(BuildingSession session,BuildingNode previous,BuildingDefinition target,string replacementId)
        {
            if(previous is HouseBlockNode block&&target is HouseBlockDefinition next)
            {
                var old=Definition(block.definitionId);var updated=next;
                session.Execute("保留体块尺寸",d=>{var replacement=(HouseBlockNode)d.Find(replacementId);replacement.floorIndex=block.floorIndex;replacement.coreOnly=true;replacement.dimensions=Vector3.Scale(block.dimensions,new Vector3(old.width/updated.width,old.wallHeight/updated.wallHeight,old.depth/updated.depth));});
            }
        }
        public override System.Collections.Generic.IEnumerable<string> ReplacementRemovals(BuildingNode previous,BuildingDefinition target)=>
            Array.Empty<string>();
                public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)
        {
            var data=(HouseBlockNode)node;var view=root.GetComponentInChildren<HouseBlockView>();view.transform.localScale=data.dimensions;view.Sync(data);view.floorIndex=data.floorIndex;
            if (!view.TryGetComponent<WalkRoom>(out var room)) room = view.gameObject.AddComponent<WalkRoom>();
            room.enabled = !view.terrace && !view.openPavilion;
            room.interior = new Bounds(Vector3.up * (view.wallBase + view.wallHeight * .5f),
                new Vector3(view.width, view.wallHeight, view.depth));
            foreach(var part in view.GetComponentsInChildren<HouseVisualPart>(true))part.floorIndex=data.floorIndex+(part.kind==HouseVisualPartKind.Roof?1:0);
        }
    }
}
