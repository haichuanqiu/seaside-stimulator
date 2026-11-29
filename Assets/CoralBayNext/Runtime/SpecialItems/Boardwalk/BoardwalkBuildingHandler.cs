using UnityEngine.UI;
using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkBuildingHandler : SpecialBuildingHandler
    {
        public override string NodeKind => BoardwalkNode.Kind;
        public BoardwalkDefinition boardwalkDefinition;
        public BoardwalkPathEditor boardwalkEditor;
        [System.NonSerialized] public Button editBoardwalk;
        public override string DefinitionId => boardwalkDefinition ? boardwalkDefinition.id : null;
        public override bool SupportsDefinition(string id) => Owner.FindDefinition(id) is BoardwalkDefinition;
        public override Sprite Icon => boardwalkDefinition ? boardwalkDefinition.icon : null;
        public override bool IsEditing => boardwalkEditor && boardwalkEditor.IsEditing;
        public override bool BeginPlacedItemEdit(BuildingDefinition definition)
        {
            boardwalkEditor.BeginEndpointPlacement(((BoardwalkDefinition)definition).placementRailing);
            return true;
        }
        public override bool HandleSelectionAction(){if(!IsEditing)return false;boardwalkEditor.ToggleHouseMenu();return true;}
        public override void RefreshActions(BuildingNode node){if(IsEditing)boardwalkEditor.RefreshEndpointActions();}
        public override void ValidateConfiguration(){if(!boardwalkDefinition||!boardwalkDefinition.basePrefab||boardwalkDefinition.basePrefab.plankShades==null||boardwalkDefinition.basePrefab.plankShades.Length==0||!boardwalkDefinition.basePrefab.ropeMaterial)throw new InvalidOperationException("栈道定义或材质缺失。");}
        string pausedBoardwalkId;

        public override void CloseEditor()
        {
            pausedBoardwalkId = null;
            if (editBoardwalk) editBoardwalk.gameObject.SetActive(false);
            if (boardwalkEditor) boardwalkEditor.End();
        }

        public void PausePointEditing()
        {
            pausedBoardwalkId = Owner.SelectedId;
            boardwalkEditor.End();
            Owner.RefreshSelection();
            Owner.ReportDetailReturn("布置");
        }

        public void ResumePointEditing()
        {
            pausedBoardwalkId = null;
            Owner.RefreshSelection();
        }
        public override void RefreshSelection(BuildingNode node)
        {
            if (!boardwalkEditor) return;
            if (!Supports(node))
            {
                CloseEditor();
                return;
            }

            if (pausedBoardwalkId != node.id)
            {
                pausedBoardwalkId = null;
                if (boardwalkEditor.IsEditing) boardwalkEditor.SelectionChanged();
                else boardwalkEditor.Begin();
            }

            if (editBoardwalk) editBoardwalk.gameObject.SetActive(!boardwalkEditor.IsEditing);
        }
        public override void FindAnchor(BuildingNode node,Transform root,Vector3 position,ref float best,ref PathAnchorReference reference,ref Vector3 snapped)
        {
            if(!(node is BoardwalkNode path))return;
            var points=Owner.Anchors.LocalPoints(path);
            for(int i=0;i<points.Count;i++)
            {
                var world=root.TransformPoint(points[i]);var delta=world-position;if(Mathf.Abs(delta.y)>2.5f)continue;float distance=delta.x*delta.x+delta.z*delta.z;
                if(distance>=best)continue;best=distance;snapped=world;reference=new PathAnchorReference{targetId=node.id,anchor="point",pointId=path.points[i].id};
            }
        }
        public override bool TryResolvePlacement(BuildingDefinition definition,string parentId,RaycastHit hit,
            ref Vector3 position,ref float yaw,out string reason)
        {
            reason = null;
            if (definition is not BoardwalkDefinition road || !road.flagstoneMaterial) return true;
            var island = IslandController.Instance?.world?.EnvironmentTransform;
            if (island && hit.transform.IsChildOf(island) && hit.normal.y > .2f &&
                hit.point.y >= WalkWater.MeanSeaLevel && !hit.collider.GetComponentInParent<WalkWater>() &&
                hit.collider.GetComponentInParent<IIslandSeaSurface>() == null) return true;
            reason = "请选择岛上的地面铺设石板路。";
            return false;
        }

        public override bool Supports(BuildingNode node) => node is BoardwalkNode;
        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var requested = (BoardwalkDefinition)Owner.FindDefinition(definitionId);
            var definition = requested.placementDeck ? requested.placementDeck : requested;
            var id = Guid.NewGuid().ToString("N");
            var deck = new BoardwalkNode
            {
                id = id, parentId = parentId, name = definition.displayName, definitionId = definition.id,
                curve = BezierPath.Create(definition.curveKind), transform = new NodeTransform { position = position }
            };
            session.Execute("放置栈道", doc =>
            {
                doc.nodes.Add(deck);
                if (requested.placementDeck)
                    Owner.PlaceDeckRailings(doc,deck,requested.placementRailing);
            });
            return id;
        }
        public override void CreateView(BuildingNode node, GameObject root) => Instantiate(((BoardwalkDefinition)Owner.FindDefinition(((BoardwalkNode)node).definitionId)).basePrefab,root.transform,false);
        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors)
        {
            var environment = IslandController.Instance?.world?.EnvironmentTransform;
            var path = (BoardwalkNode)node;
            var definition = (BoardwalkDefinition)Owner.FindDefinition(path.definitionId);
            root.GetComponentInChildren<BoardwalkViewCurrent>().Sync(path, definition, document, anchors, environment);
        }
    }
}
