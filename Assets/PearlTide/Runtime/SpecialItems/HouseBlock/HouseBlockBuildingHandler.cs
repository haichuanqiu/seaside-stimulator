using System;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    public sealed class HouseBlockBuildingHandler : SpecialBuildingHandler
    {
        public override string NodeKind => HouseBlockNode.Kind;
        public BuildingItemCatalog catalog;
        public override BuildingItemCatalog DefinitionCatalog=>catalog;
        public override string DefinitionId => catalog?catalog.items.OfType<HouseBlockDefinition>().FirstOrDefault()?.id:null;
        public HouseBlockDefinition Definition(string id) => catalog?catalog.FindDefinition(id) as HouseBlockDefinition:null;
        public override bool SupportsDefinition(string id) => Definition(id);
        public override bool Supports(BuildingNode node) => node is HouseBlockNode;
        public override bool CapturesDrag(UnityEngine.Vector2 pixel)=>UI is HouseBlockEditorUI ui && ui.CapturesDrag(pixel);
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
            return CreateBlock(session,Definition(definitionId),parentId,new WorldPose(position,0,1),Vector3.one,0);
        }
        static string CreateBlock(BuildingSession session,HouseBlockDefinition type,string parent,WorldPose pose,Vector3 dimensions,int floor,Vector2[] footprint=null)
        {
            var block=new HouseBlockNode
            {
                id=Guid.NewGuid().ToString("N"),parentId=parent,definitionId=type.id,
                transform=new NodeTransform{position=pose.Position,yaw=pose.Yaw,scale=pose.Scale},
                floorIndex=floor,dimensions=dimensions,footprint=(Vector2[])footprint?.Clone(),roofMaterialId=type.RoofMaterial(null)?.id,
                frontEave=type.defaultEave,backEave=type.defaultEave
            };
            session.Execute(GameText.Get("HouseBlockBuildingHandler.CreateBlock"),doc=>type.AddBlock(doc,block));
            return block.id;
        }
        public override void CreateView(BuildingNode node, GameObject root)
        {
            var block = (HouseBlockNode)node;
            var template = Definition(block.definitionId);
            var geometry = new GameObject("Core Volume");
            geometry.transform.SetParent(root.transform, false);
            var view=geometry.AddComponent<HouseBlockView>();view.BuildCore(template);
        }
        public override string CreateReplacement(BuildingSession session,BuildingNode previous,BuildingDefinition target,WorldPose pose)
        {
            if(previous is not HouseBlockNode block || target is not HouseBlockDefinition next)
                return base.CreateReplacement(session,previous,target,pose);
            var old=Definition(block.definitionId);
            var dimensions=Vector3.Scale(block.dimensions,new Vector3(old.width/next.width,old.wallHeight/next.wallHeight,old.depth/next.depth));
            pose=new WorldPose(new Vector3(pose.Position.x,block.GroundY-next.wallBase*dimensions.y*pose.Scale,pose.Position.z),pose.Yaw,pose.Scale);
            return CreateBlock(session,next,block.parentId,pose,dimensions,block.floorIndex,block.footprint);
        }
        public override System.Collections.Generic.IEnumerable<string> ReplacementRemovals(BuildingNode previous,BuildingDefinition target)=>
            Array.Empty<string>();
        internal override bool SyncBeforeChildren => true;
        internal override System.Func<Awaitable> PrepareInitialView(GameObject root)
        {
            var view = root.GetComponentInChildren<HouseBlockView>(true);
            view.GetComponentInParent<HouseRoomConnectivity>().ShowLoadingBlock(view);
            return null;
        }

        public override void SyncView(BuildingNode node,GameObject root,BuildingDocument document,PathAnchorResolver anchors)
        {
            var data=(HouseBlockNode)node;var view=root.GetComponentInChildren<HouseBlockView>();view.transform.localScale=data.dimensions;view.floorIndex=data.floorIndex;view.SyncFrameLevels(document,data);view.Sync(data);
            view.SyncFrameFinishes(document,data);
            if (!view.TryGetComponent<WalkRoom>(out var room)) room = view.gameObject.AddComponent<WalkRoom>();
            room.block=view;
            room.enabled = !view.terrace && !view.openPavilion;
            room.interior = new Bounds(Vector3.up * (view.wallBase + view.InteriorHeight * .5f),
                new Vector3(view.width, view.InteriorHeight, view.depth));
            foreach(var part in view.GetComponentsInChildren<HouseVisualPart>(true))
            {
                if(view.Definition.IsFrame)
                {
                    float localY=view.transform.InverseTransformPoint(part.transform.position).y;
                    int section=0;
                    while(section+1<view.Definition.frameSections.Length && localY>=view.wallBase+view.SectionBase(section+1))section++;
                    part.floorIndex=data.floorIndex+section+(part.kind==HouseVisualPartKind.Ceiling?1:0);
                }
                else part.floorIndex=data.floorIndex+(part.kind==HouseVisualPartKind.Roof?1:0);
            }
        }
    }
}
