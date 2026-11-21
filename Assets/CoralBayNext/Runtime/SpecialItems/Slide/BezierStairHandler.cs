using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairHandler : SpecialBuildingHandler
    {
        public override string DefinitionId => BezierStairNode.DefinitionId;
        public override bool Supports(BuildingNode node) => node is BezierStairNode;
        public override string NodeDefinitionId(BuildingNode node) => DefinitionId;
        public override bool IsEditing => UI is BezierStairEditorUI ui && ui.Editing;
        public override void CloseEditor() { if (UI is BezierStairEditorUI ui) ui.End(); }
        public override bool CanOpenInventory(BuildingNode node) => false;

        public override void ValidateConfiguration()
        {
            if (!(Owner.FindDefinition(DefinitionId) is BezierStairDefinition definition) ||
                !(definition.editorUIPrefab is BezierStairEditorUI) || !definition.treadMaterial)
                throw new InvalidOperationException("曲线楼梯缺少编辑面板或踏步材质。");
        }

        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var stair = new BezierStairNode
            {
                id = Guid.NewGuid().ToString("N"), parentId = parentId,
                name = Owner.FindDefinition(definitionId).displayName
            };
            stair.transform.position = position;
            session.Execute("添加曲线楼梯", document =>
            {
                if (document.Find(parentId) is HouseFloorNode floor)
                {
                    var upper = document.Children(floor.parentId).OfType<HouseBlockNode>()
                        .FirstOrDefault(block => block.floorIndex == floor.index + 1);
                    if (upper != null && Owner.FindDefinition(upper.definitionId) is HouseBlockDefinition definition)
                    {
                        float landing = upper.transform.position.y + definition.wallBase * upper.dimensions.y * upper.transform.scale + .1f;
                        float rise = landing - position.y;
                        if (rise > 0f)
                            for (int i = 1; i < stair.points.Length; i++) stair.points[i].y *= rise / 3f;
                    }
                }
                document.nodes.Add(stair);
            });
            return stair.id;
        }

        public override void CreateView(BuildingNode node, GameObject root) => root.AddComponent<BezierStairView>();

        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors)
        {
            var definition = (BezierStairDefinition)Owner.FindDefinition(DefinitionId);
            root.GetComponent<BezierStairView>().Present((BezierStairNode)node, definition.treadMaterial);
        }
    }
}

