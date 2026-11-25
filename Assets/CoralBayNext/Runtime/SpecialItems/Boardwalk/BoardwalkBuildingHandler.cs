using UnityEngine.UI;
using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkBuildingHandler : SpecialBuildingHandler
    {
        public BoardwalkDefinition boardwalkDefinition;
        public BoardwalkPathEditor boardwalkEditor;
        [System.NonSerialized] public Button editBoardwalk;
        public override string DefinitionId => boardwalkDefinition ? boardwalkDefinition.id : null;
        public override Sprite Icon => boardwalkDefinition ? boardwalkDefinition.icon : null;
        public override bool IsEditing => boardwalkEditor && boardwalkEditor.IsEditing;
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
        public override bool Supports(BuildingNode node) => node is BoardwalkNode;
        public override string NodeDefinitionId(BuildingNode node) => ((BoardwalkNode)node).definitionId;
        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var id = Guid.NewGuid().ToString("N");
            session.Execute("放置木栈道", d => d.nodes.Add(new BoardwalkNode { id = id, parentId = parentId, name = boardwalkDefinition.displayName, definitionId = DefinitionId, transform = new NodeTransform { position = position } }));
            return id;
        }
        public override void CreateView(BuildingNode node, GameObject root) => Instantiate(boardwalkDefinition.basePrefab,root.transform,false);
        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors)
        {
            var environment = IslandController.Instance?.world?.EnvironmentTransform;
            root.GetComponentInChildren<BoardwalkViewCurrent>().Sync((BoardwalkNode)node, boardwalkDefinition, document, anchors, environment);
        }
    }
}
