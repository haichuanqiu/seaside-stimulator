using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        struct PreviewPart
        {
            public Mesh mesh;
            public MeshFilter filter;
            public Matrix4x4 localMatrix;
            public bool fitPost, fitFromFoot;
            public Material[] materials;
            public MaterialPropertyBlock[] paint;
        }

        MaterialPropertyBlock invalidTint;
        GameObject previewSource;
        BuildingDefinition previewDefinition;
        BuildingLayoutCommands.PlacementCopy previewCopy;
        readonly List<PreviewPart> previewParts = new List<PreviewPart>();
        FixedBuildingProfiles[] previewProfiles;
        BezierWindow[] previewWindows;

        LineRenderer railingEdge;
        Material railingEdgeMaterial;
        Material CurveGuideMaterial => railingEdgeMaterial ? railingEdgeMaterial :
            railingEdgeMaterial=new Material(Shader.Find("Sprites/Default"));

        BoardwalkViewCurrent selectedGuideView;
        GameObject guideSelectionRoot;

        void RefreshSelectedOffsetGuide(BoardwalkBuildingHandler handler)
        {
            var root = editing && !placing && SelectedId != null && handler &&
                (!handler.IsEditing || handler.boardwalkEditor.GuideSelectionId == SelectedId) &&
                TryGetNodeObject(SelectedId, out var selected) ? selected : null;
            if (root == guideSelectionRoot) return;
            ClearSelectedOffsetGuide();
            guideSelectionRoot = root;
            if (root && Session.Document.Find(SelectedId) is BoardwalkNode { IsRailing: true })
            {
                selectedGuideView = root.GetComponentInChildren<BoardwalkViewCurrent>();
                if (selectedGuideView) selectedGuideView.SetOffsetGuideMaterial(CurveGuideMaterial);
            }
        }

        void ClearSelectedOffsetGuide()
        {
            if (selectedGuideView) selectedGuideView.SetOffsetGuideMaterial(null);
            selectedGuideView = null;
            guideSelectionRoot = null;
        }

        void OnDisable() { EndHeldTurn(false); ClearSelectedOffsetGuide(); CancelCatalogRailDrag(); }

        bool TryPlacementEdge(BuildingDefinition item, Vector2 pointer, out BuildingNode host, out SnapCurveEdge edge, out Vector2 range)
        {
            host = null;
            edge = null;
            range = default;
            bool fromBook = draggedCatalogRail && draggedCatalogRail == item;
            if (item is not BoardwalkDefinition { curveKind: BezierPathKind.Offset } || (!fromBook && railingMode == RailingPlacement.Free)) return false;
            float nearestSquared = 16f * 16f;
            string hitDeck = null;
            if (fromBook && TryPlacementHit(sceneCamera.ScreenPointToRay(pointer),out var hit) &&
                hit.collider.GetComponentInParent<NodeView>() is NodeView view &&
                view.Definition && view.Definition.edgeProvider &&
                Session.Document.Find(view.Id) is (BoardwalkNode { IsRailing:false } or BezierStairNode or ItemNode { IsSeaPlatform:true }))
            {
                hitDeck = view.Id;
                nearestSquared = float.PositiveInfinity;
            }
            bool picked = TryPickCurveEdge(pointer, hitDeck, nearestSquared, out host, out edge, out range, out float parameter);
            return picked && TryOpenRailingRange(Session.Document,host.id,edge.Key,parameter,ref range);
        }

        internal bool TryPickCurveEdge(Vector2 pointer, string hitDeck, float nearestSquared,
            out BuildingNode host, out SnapCurveEdge edge, out Vector2 range, out float parameter, Camera camera = null, bool attachment = false)
        {
            host = null;
            edge = null;
            range = default;
            parameter = 0;
            foreach (var node in Session.Document.nodes)
            {
                if (hitDeck != null && node.id != hitDeck) continue;
                if (!objects.TryGetValue(node.id, out var root) || !root.activeInHierarchy) continue;
                var definition = root.GetComponent<NodeView>().Definition;
                if (!definition || !definition.edgeProvider) continue;
                var provider = definition.edgeProvider;
                var edges = attachment ? provider.AttachmentEdges(Session.Document,node,definition,Anchors)
                    : provider.RailingEdges(Session.Document,node,definition,Anchors);
                foreach (var candidate in edges)
                {
                    var viewCamera = camera ? camera : sceneCamera;
                    Vector2 section;
                    float hitT;
                    bool found = attachment
                        ? candidate.TryPickAttachment(viewCamera, pointer, ref nearestSquared, out section, out hitT)
                        : candidate.TryPick(viewCamera, pointer, ref nearestSquared, out section, out hitT);
                    if (!found) continue;
                    host = node;
                    edge = candidate;
                    range = section;
                    parameter = hitT;
                }
            }
            return edge != null;
        }

        void PrepareRailingGuide()
        {
            if (!railingEdge)
            {
                var go = new GameObject("Railing placement guide");
                go.transform.SetParent(transform, false);
                railingEdge = go.AddComponent<LineRenderer>();
                railingEdge.sharedMaterial = CurveGuideMaterial;
                railingEdge.startColor = railingEdge.endColor = new Color(1f, .83f, .2f);
                railingEdge.startWidth = railingEdge.endWidth = .09f;
                railingEdge.useWorldSpace = true;
            }
            railingEdge.enabled = true;
        }

        internal void HighlightRailingEdge(SnapCurveEdge edge, Vector2 range)
        {
            PrepareRailingGuide();
            railingEdge.loop = false;
            railingEdge.startWidth = railingEdge.endWidth = .09f;
            int count = edge.SampleCount(range);
            railingEdge.positionCount = count + 1;
            for (int i = 0; i <= count; i++)
                railingEdge.SetPosition(i, edge.WorldPoint(Mathf.Lerp(range.x, range.y, i/(float)count)) + Vector3.up*.025f);
        }

        void HighlightRailingStart(Vector3 point)
        {
            PrepareRailingGuide();
            var screen = sceneCamera.WorldToScreenPoint(point);
            float radius = (sceneCamera.ScreenToWorldPoint(screen + Vector3.right*7f) - point).magnitude;
            railingEdge.loop = true;
            railingEdge.startWidth = railingEdge.endWidth = radius*.3f;
            const int sides = 24;
            railingEdge.positionCount = sides;
            for (int i=0; i<sides; i++)
            {
                float angle = i*2f*Mathf.PI/sides;
                railingEdge.SetPosition(i,point + Vector3.up*.035f +
                    radius*(Mathf.Cos(angle)*sceneCamera.transform.right + Mathf.Sin(angle)*sceneCamera.transform.up));
            }
        }

        internal bool PointerInWorld(Vector2 pointer) => sceneCamera.pixelRect.Contains(pointer) &&
            !(EventSystem.current && EventSystem.current.IsPointerOverGameObject());

        void UpdatePlacementPreview()
        {
            if (railingEdge) railingEdge.enabled = false;
            if (draggedCatalogRail) { PreviewCatalogRailDrag(); return; }
            if (placing && editing && FindDefinition(placingId)?.PlacementTool is { } tool && sceneCamera && Mouse.current != null)
            {
                tool.Preview(this,Mouse.current.position.ReadValue());
                return;
            }
            if (!movingChairAnchor && !movingBed) ClearHammockTool();
            if (!placing || !editing || !sceneCamera || Mouse.current == null)
            {
                if (previewSource) ClearPlacementPreview();
                return;
            }
            var pointer = Mouse.current.position.ReadValue();
            if (!PointerInWorld(pointer)) return;
            DrawPlacementPreview(pointer);
        }

        void DrawPlacementPreview(Vector2 pointer)
        {
            var definition = catalog.FindDefinition(placingId);
            var parent = placementParent;
            if (!definition) return;
            if (TryPlacementEdge(definition, pointer, out _, out var edge, out var range))
            {
                HighlightRailingEdge(edge, range);
                return;
            }
            if (HoldingRailing && railingMode == RailingPlacement.AlongEdges) return;
            bool valid = TryPlacementPose(definition, pointer, ref parent, out var point, out var angle, out _, out var hit,out var dimensions);
            if (HoldingRailing)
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
            if (previewDefinition != definition || previewCopy != placementCopy)
            {
                ClearPlacementPreview();
                previewDefinition = definition;
                previewCopy = placementCopy;
                previewSource = new GameObject("Placement preview source");
                previewSource.hideFlags = HideFlags.DontSave;
                try
                {
                    if (previewCopy != null)
                        BuildDocumentPreview(previewCopy.Instantiate("",Vector3.zero,0,previewCopy.Size,null,out _));
                    else if (definition is BuildingItemDefinition item)
                    {
                        Instantiate(item.prefab, previewSource.transform, false);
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
                        previewParts.Add(new PreviewPart { mesh = filter.sharedMesh, filter=filter, materials = materials, paint = paint,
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
            foreach (var part in previewParts)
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
                        Graphics.RenderMesh(new RenderParams(part.materials[i]) { camera = sceneCamera, receiveShadows = true, matProps = valid ? part.paint?[i] : invalidTint }, mesh, i, matrix);
            }
        }

        void BuildSpecialPreview(BuildingDefinition definition)
        {
            // Build the definition once in an isolated document, including child geometry of assembled houses.
            var sample = new BuildingSession(new BuildingDocument(), DefinitionExists);
            HandlerFor(definition.id).Create(sample, definition.id, "", Vector3.zero);
            BuildDocumentPreview(sample.Document);
        }

        void BuildDocumentPreview(BuildingDocument doc)
        {
            var roots = new Dictionary<string, GameObject>();
            var anchors = new PathAnchorResolver(doc, (id, socket) => null, FindDefinition);
            foreach (var node in doc.nodes.OrderBy(n => Depth(doc, n)))
            {
                var parent = doc.Find(node.parentId);
                var holder = parent == null ? previewSource.transform :
                    HandlerFor(parent)?.ChildParent(parent, roots[parent.id]) ?? roots[parent.id].transform;
                var root = new GameObject(DisplayName(node));
                roots.Add(node.id, root);
                root.transform.SetParent(holder, false);
                var key = NodeDefinitionId(node);
                root.AddComponent<NodeView>().Bind(node.id, key, FindDefinition(key));
                Editors.CreateView(node,root);
                if (node is SpatialNode spatial)
                {
                    root.transform.SetPositionAndRotation(spatial.transform.position, Quaternion.Euler(0, spatial.transform.yaw, 0));
                    root.transform.localScale = (node is ItemNode child ? child.dimensions : Vector3.one) *
                        (spatial.transform.scale / Mathf.Max(.001f, holder.lossyScale.x));
                }
            }
            foreach (var node in doc.nodes)
            {
                // The placement ghost is built at the origin and moved to the pointer afterward.
                if (node is ItemNode item)
                    roots[node.id].GetComponent<NodeView>().Apply(item);
                else if (node is BoardwalkNode path && FindDefinition(path.definitionId) is BoardwalkDefinition road && road.flagstoneMaterial)
                    roots[node.id].GetComponentInChildren<BoardwalkViewCurrent>().Sync(path,road,doc,anchors,null);
                else HandlerFor(node)?.SyncView(node, roots[node.id], doc, anchors);
            }
            foreach (var house in previewSource.GetComponentsInChildren<HouseRoomConnectivity>()) house.RefreshNow();
        }

        void ClearPlacementPreview()
        {
            previewParts.Clear();
            previewDefinition = null;
            previewCopy = null;
            previewProfiles=null;
            previewWindows=null;
            if (previewSource) Destroy(previewSource);
            previewSource = null;
        }
    }
}
