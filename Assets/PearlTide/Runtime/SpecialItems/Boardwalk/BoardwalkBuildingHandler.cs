using System;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class BoardwalkBuildingHandler : CurvePathBuildingHandler
    {
        public override string NodeKind => BoardwalkNode.Kind;
        public BoardwalkDefinition boardwalkDefinition;
        public BoardwalkPathEditor boardwalkEditor;
        public override string DefinitionId => boardwalkDefinition ? boardwalkDefinition.id : null;
        public override bool SupportsDefinition(string id) => Owner.FindDefinition(id) is BoardwalkDefinition;
        public override Sprite Icon => boardwalkDefinition ? boardwalkDefinition.icon : null;
        internal override CurvePathTool Tool => boardwalkEditor;
        internal override CurvePathTool BindTool(CurvePathEditorUI view)
        {
            view.AttachHouseButton.onClick.AddListener(boardwalkEditor.ToggleHouseMenu);
            return boardwalkEditor;
        }
        public override bool BeginPlacedItemEdit(BuildingDefinition definition)
        {
            boardwalkEditor.BeginEndpointPlacement(((BoardwalkDefinition)definition).placementRailing);
            return true;
        }
        public override bool HandleSelectionAction(){if(!IsEditing)return false;boardwalkEditor.ToggleHouseMenu();return true;}
        public override void RefreshActions(BuildingNode node){if(IsEditing)boardwalkEditor.RefreshEndpointActions();}
        public override void ValidateConfiguration(){if(!boardwalkDefinition||!boardwalkDefinition.basePrefab||boardwalkDefinition.basePrefab.plankShades==null||boardwalkDefinition.basePrefab.plankShades.Length==0||!boardwalkDefinition.basePrefab.ropeMaterial)throw new InvalidOperationException("栈道定义或材质缺失。");}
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
            ref Vector3 position,ref float yaw,ref Vector3 dimensions,out string reason)
        {
            reason = null;
            if (definition is not BoardwalkDefinition {curveKind:BezierPathKind.Ribbon, SupportsEntrance:false}) return true;
            var island = IslandController.Instance?.world?.EnvironmentTransform;
            if (island && hit.transform.IsChildOf(island) && hit.normal.y > .2f &&
                hit.point.y >= WalkWater.MeanSeaLevel && !hit.collider.GetComponentInParent<WalkWater>() &&
                hit.collider.GetComponentInParent<IIslandSeaSurface>() == null) return true;
            reason = GameText.Get("BoardwalkBuildingHandler.TryResolvePlacement");
            return false;
        }

        public override bool Supports(BuildingNode node) => node is BoardwalkNode;
        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
            => CreateDeck(session, (BoardwalkDefinition)Owner.FindDefinition(definitionId), parentId, position, 0f, null);

        internal static bool CanStartAtSocket(BuildingDefinition choice) =>
            choice is BoardwalkDefinition { CanPlaceFromHandbook: true, SupportsEntrance: true };

        internal string CreateFromSocket(BoardwalkDefinition requested, PathAnchorReference socket)
        {
            if (!CanStartAtSocket(requested)) throw new InvalidOperationException("该物品不能连接到入口。");
            var doc = Owner.Session.Document;
            var host = doc.Require(socket.targetId);
            // Independent paths live outside the house, in the same build area if applicable.
            var parent = doc.Find(host.parentId);
            while (parent != null && parent is not AreaLayerNode) parent = doc.Find(parent.parentId);
            var position = Owner.Anchors.SocketPoint(socket) - Vector3.up * requested.Deck.TopHeight;
            var forward = Owner.Anchors.SocketForward(socket);
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return CreateDeck(Owner.Session, requested, parent?.id ?? "", position, yaw, socket);
        }

        string CreateDeck(BuildingSession session, BoardwalkDefinition requested, string parentId,
            Vector3 position, float yaw, PathAnchorReference socket)
        {
            var definition = requested.Deck;
            var id = Guid.NewGuid().ToString("N");
            var deck = new BoardwalkNode
            {
                id = id, parentId = parentId, definitionId = definition.id,
                curve = BezierPath.Create(definition.curveKind), transform = new NodeTransform { position = position, yaw = yaw }
            };
            if(definition.steppingSlabs)deck.PathAdjustment=2f;
            deck.points[0].target = socket;
            session.Execute(GameText.Get("BoardwalkBuildingHandler.Create"), doc =>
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
