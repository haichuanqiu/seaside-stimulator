using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class BuildPlacementPreviewController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildPlacementPreviewController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal Vector3? ReceptionExit {get;private set;}
        Vector3? exitLocal;
        WorkshopForm previewForm;
        MaterialPropertyBlock invalidTint;
        GameObject previewSource;
        BuildingDefinition previewDefinition;
        bool previewDinner;
        BuildingLayoutCommands.PlacementCopy previewCopy;
        FixedBuildingProfiles[] previewProfiles;
        BezierWindow[] previewWindows;

        BoardwalkViewCurrent selectedGuideView;
        GameObject guideSelectionRoot;

        internal void RefreshSelectedOffsetGuide(BoardwalkBuildingHandler handler)
        {
            var root = _owner.editing && !_owner.placing && _owner.SelectedId != null && handler &&
                (!handler.IsEditing || handler.boardwalkEditor.GuideSelectionId == _owner.SelectedId) &&
                _owner.TryGetNodeObject(_owner.SelectedId, out var selected) ? selected : null;
            if (root == guideSelectionRoot) return;
            ClearSelectedOffsetGuide();
            guideSelectionRoot = root;
            if (root && _owner.Session.Document.Find(_owner.SelectedId) is BoardwalkNode { IsRailing: true })
            {
                selectedGuideView = root.GetComponentInChildren<BoardwalkViewCurrent>();
                if (selectedGuideView) selectedGuideView.SetOffsetGuideMaterial(_owner.CurveGuideMaterial);
            }
        }

        internal void ClearSelectedOffsetGuide()
        {
            if (selectedGuideView) selectedGuideView.SetOffsetGuideMaterial(null);
            selectedGuideView = null;
            guideSelectionRoot = null;
        }

        internal bool TryPlacementEdge(BuildingDefinition item, Vector2 pointer, out BuildingNode host, out SnapCurveEdge edge, out Vector2 range)
        {
            host = null;
            edge = null;
            range = default;
            bool fromBook = _owner.draggedCatalogRail && _owner.draggedCatalogRail == item;
            if (item is not BoardwalkDefinition { curveKind: BezierPathKind.Offset } || (!fromBook && _owner.railingMode == IslandBuildingEditor.RailingPlacement.Free)) return false;
            float nearestSquared = 16f * 16f;
            string hitDeck = null;
            if (fromBook && _owner.TryPlacementHit(_owner.sceneCamera.ScreenPointToRay(pointer),out var hit) &&
                hit.collider.GetComponentInParent<NodeView>() is NodeView view &&
                view.Definition && view.Definition.edgeProvider &&
                _owner.Session.Document.Find(view.Id) is BuildingNode hitNode &&
                (hitNode is BoardwalkNode { IsRailing:false } or BezierStairNode || hitNode.HasPart<PlatformPart>()))
            {
                hitDeck = view.Id;
                nearestSquared = float.PositiveInfinity;
            }
            bool picked = _owner.TryPickCurveEdge(pointer, hitDeck, nearestSquared, out host, out edge, out range, out float parameter);
            return picked && IslandBuildingEditor.TryOpenRailingRange(_owner.Session.Document,host.id,edge.Key,parameter,ref range);
        }

        internal void PrepareRailingGuide()
        {
            if (!_owner.railingEdge)
            {
                var go = new GameObject("Railing placement guide");
                go.transform.SetParent(_owner.transform, false);
                _owner.railingEdge = go.AddComponent<LineRenderer>();
                _owner.railingEdge.sharedMaterial = _owner.CurveGuideMaterial;
                _owner.railingEdge.startColor = _owner.railingEdge.endColor = new Color(1f, .83f, .2f);
                _owner.railingEdge.startWidth = _owner.railingEdge.endWidth = .09f;
                _owner.railingEdge.useWorldSpace = true;
            }
            _owner.railingEdge.enabled = true;
        }

        void HighlightRailingStart(Vector3 point)
        {
            PrepareRailingGuide();
            var screen = _owner.sceneCamera.WorldToScreenPoint(point);
            float radius = (_owner.sceneCamera.ScreenToWorldPoint(screen + Vector3.right*7f) - point).magnitude;
            _owner.railingEdge.loop = true;
            _owner.railingEdge.startWidth = _owner.railingEdge.endWidth = radius*.3f;
            const int sides = 24;
            _owner.railingEdge.positionCount = sides;
            for (int i=0; i<sides; i++)
            {
                float angle = i*2f*Mathf.PI/sides;
                _owner.railingEdge.SetPosition(i,point + Vector3.up*.035f +
                    radius*(Mathf.Cos(angle)*_owner.sceneCamera.transform.right + Mathf.Sin(angle)*_owner.sceneCamera.transform.up));
            }
        }

        internal void UpdatePlacementPreview()
        {
            ReceptionExit=null;
            if (_owner.railingEdge) _owner.railingEdge.enabled = false;
            if (_owner.draggedCatalogRail) { _owner.RailingPlacementFeature.PreviewCatalogRailDrag(); return; }
            if (_owner.placing && _owner.editing && _owner.FindDefinition(_owner.placingId)?.PlacementTool is { } tool && _owner.sceneCamera && IslandPointer.current != null)
            {
                tool.Preview(_owner,IslandPointer.current.position.ReadValue());
                return;
            }
            if (!_owner.Handles.Active) _owner.ClearSuspension();
            if (!_owner.placing || !_owner.editing || !_owner.sceneCamera || IslandPointer.current == null)
            {
                if (previewSource) ClearPlacementPreview();
                return;
            }
            var pointer = IslandPointer.current.position.ReadValue();
            if (!_owner.PointerInWorld(pointer)) return;
            DrawPlacementPreview(pointer);
        }

        void DrawPlacementPreview(Vector2 pointer)
        {
            var definition = _owner.catalog.FindDefinition(_owner.placingId);
            var parent = _owner.placementParent;
            if (!definition) return;
            if (TryPlacementEdge(definition, pointer, out _, out var edge, out var range))
            {
                _owner.HighlightRailingEdge(edge, range);
                return;
            }
            if (_owner.HoldingRailing && _owner.railingMode == IslandBuildingEditor.RailingPlacement.AlongEdges) return;
            bool valid = _owner.TryPlacementPose(definition, pointer, ref parent, out var point, out var angle, out var placeReason, out var hit,out var dimensions);
            if(definition is ArrivalDockDefinition && _owner.QuickMode && _owner.portUI && !_owner.HandbookOpen)
                _owner.portUI.summary.text=valid?string.Empty:placeReason;
            if (_owner.HoldingRailing)
            {
                if (valid) HighlightRailingStart(point);
                return;
            }
            if (!valid && !hit) return;
            if (!valid && invalidTint == null)
            {
                invalidTint = new MaterialPropertyBlock();
                Color tint = new Color32(225, 112, 90, 255);
                invalidTint.SetColor("_BaseColor", tint);
                invalidTint.SetColor("_Color", tint);
            }
            if (previewForm!=_owner.workshopForm || previewDefinition != definition || previewCopy != _owner.placementCopy || previewDinner!=_owner.dinnerPlacing)
            {
                ClearPlacementPreview();
                previewForm=_owner.workshopForm;
                previewDefinition = definition;
                previewDinner = _owner.dinnerPlacing;
                previewCopy = _owner.placementCopy;
                previewSource = new GameObject("Placement preview source");
                previewSource.hideFlags = HideFlags.DontSave;
                try
                {
                    if (previewCopy != null)
                        BuildDocumentPreview(previewCopy.Instantiate("",Vector3.zero,0,previewCopy.Size,null,out _));
                    else if(WorkshopForms.IsCourt(previewForm))
                    {
                        var sample=new BuildingDocument();
                        // Lift the layout above the uncut deck while aiming.
                        SunkenTerrace.Add(sample,_owner.FindDefinition,previewForm,"",Vector3.up*(SunkenTerrace.Drop+.02f),0);
                        BuildDocumentPreview(sample);
                    }
                    else if (definition is BuildingItemDefinition item)
                    {
                        var instance=IslandBuildingEditor.Instantiate(item.prefab, previewSource.transform, false);
                        if(instance.TryGetComponent<SoakingBath>(out var bath))bath.ApplyItem(item.CreateNode());
                        _owner.WorkshopFeature.DrawDinnerSeats(previewSource.transform);
                        FixedBuildingProfiles.Attach(previewSource.transform,item);
                    }
                    else
                        BuildSpecialPreview(definition);

                    previewProfiles=previewSource.GetComponentsInChildren<FixedBuildingProfiles>(true);
                    previewWindows=previewSource.GetComponentsInChildren<BezierWindow>(true);
                    var support = previewSource.GetComponentInChildren<GroundSupportPattern>();
                    foreach (var filter in previewSource.GetComponentsInChildren<MeshFilter>())
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                        var materials = renderer.sharedMaterials;
                        MaterialPropertyBlock[] paint = null;
                        if (renderer.HasPropertyBlock())
                        {
                            paint = new MaterialPropertyBlock[materials.Length];
                            for (int i=0;i<paint.Length;i++)
                            {
                                var block = new MaterialPropertyBlock();
                                renderer.GetPropertyBlock(block,i);
                                if (block.isEmpty) renderer.GetPropertyBlock(block);
                                if (!block.isEmpty) paint[i] = block;
                            }
                        }
                        _owner.previewParts.Add(new IslandBuildingEditor.PreviewPart { mesh = filter.sharedMesh, filter=filter, materials = materials, paint = paint,
                            fitPost = support && support.Matches(filter.transform), fitFromFoot = support && support.FromFoot, localMatrix = filter.transform.localToWorldMatrix });
                    }
                }
                finally
                {
                    // Retain the generated meshes for this tool, without live gameplay components or raycast targets.
                    previewSource.SetActive(false);
                }
            }
            // Copied geometry already includes the original size. Apply only destination fitting here.
            if (previewCopy != null)
                dimensions = new Vector3(dimensions.x/previewCopy.Size.x,dimensions.y/previewCopy.Size.y,dimensions.z/previewCopy.Size.z);
            bool fixedProfiles=previewProfiles.Length>0 || previewWindows.Length>0;
            if(fixedProfiles && previewSource.transform.localScale!=dimensions)
            {
                previewSource.transform.localScale=dimensions;
                foreach(var profile in previewProfiles)profile.Refresh();
                foreach(var window in previewWindows)window.RefreshFrame();
            }
            var pose = Matrix4x4.TRS(point, Quaternion.Euler(0, angle, 0), fixedProfiles?Vector3.one:dimensions);
            if(valid && definition.id=="reception-center" && exitLocal.HasValue)
                ReceptionExit=pose.MultiplyPoint3x4(exitLocal.Value);
            foreach (var part in _owner.previewParts)
            {
                var mesh=fixedProfiles?part.filter.sharedMesh:part.mesh;
                var matrix = pose * (fixedProfiles?part.filter.transform.localToWorldMatrix:part.localMatrix);
                if (part.fitPost)
                {
                    float ratio = GroundedPosts.Fit(matrix, mesh.bounds, part.fitFromFoot, null);
                    matrix *= Matrix4x4.TRS(Vector3.up * (mesh.bounds.max.y * (1f-ratio)),
                        Quaternion.identity, new Vector3(1, ratio, 1));
                }
                for (int i = 0; mesh && i < Mathf.Min(part.materials.Length, mesh.subMeshCount); i++)
                    if (part.materials[i])
                        Graphics.RenderMesh(new RenderParams(part.materials[i]) { camera = _owner.sceneCamera, receiveShadows = true, matProps = valid ? part.paint?[i] : invalidTint }, mesh, i, matrix);
            }
        }

        void BuildSpecialPreview(BuildingDefinition definition)
        {
            // Build the definition once in an isolated document, including child geometry of assembled houses.
            var sample = new BuildingSession(new BuildingDocument(), _owner.DefinitionExists);
            _owner.HandlerFor(definition.id).Create(sample, definition.id, "", Vector3.zero);
            BuildDocumentPreview(sample.Document);
        }

        void BuildDocumentPreview(BuildingDocument doc)
        {
            var roots = new Dictionary<string, GameObject>();
            exitLocal=null;
            foreach(var node in doc.nodes)
                if(node is HouseNode {definitionId:"reception-center"} lobby)
                    exitLocal=OpeningWalkways.Planks(doc,lobby).exit?.transform.position;
            var anchors = new PathAnchorResolver(doc, (id, socket) => null, _owner.FindDefinition,environment:null);
            foreach (var node in doc.nodes.OrderBy(n => IslandBuildingEditor.Depth(doc, n)))
            {
                _owner.ViewsFeature.CreateNodeView(node,roots,previewSource.transform);
                _owner.ViewsFeature.PositionView(doc,node,roots,previewSource.transform);
            }
            foreach (var node in doc.nodes)
            {
                // The placement ghost is built at the origin and moved to the pointer afterward.
                if (node is ItemNode item)
                    roots[node.id].GetComponent<NodeView>().Apply(item);
                else if (node is BoardwalkNode path && _owner.FindDefinition(path.definitionId) is BoardwalkDefinition road && road.flagstoneMaterial)
                    roots[node.id].GetComponentInChildren<BoardwalkViewCurrent>().Sync(path,road,doc,anchors,null);
                else _owner.HandlerFor(node)?.SyncView(node, roots[node.id], doc, anchors);
            }
            foreach (var house in previewSource.GetComponentsInChildren<HouseRoomConnectivity>()) house.RefreshNow();
        }

        internal void ClearPlacementPreview()
        {
            _owner.previewParts.Clear();
            previewDefinition = null;
            previewCopy = null;
            previewProfiles=null;
            previewWindows=null;
            if (previewSource) IslandBuildingEditor.Destroy(previewSource);
            previewSource = null;
        }
    }
}
