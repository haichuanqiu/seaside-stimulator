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
            public Matrix4x4 localMatrix;
            public bool fitPost;
            public Material[] materials;
        }

        MaterialPropertyBlock invalidTint;
        GameObject previewSource;
        BuildingDefinition previewDefinition;
        readonly List<PreviewPart> previewParts = new List<PreviewPart>();

        LineRenderer railingEdge;
        Material railingEdgeMaterial;

        bool TryPlacementEdge(BuildingDefinition item, Vector2 pointer, out BuildingNode host, out SnapCurveEdge edge, out Vector2 range)
        {
            host = null;
            edge = null;
            range = default;
            if (item is not BoardwalkDefinition { curveKind: BezierPathKind.Offset }) return false;
            float nearestSquared = 16f * 16f;
            foreach (var node in Session.Document.nodes)
            {
                if (!objects.TryGetValue(node.id, out var root) || !root.activeInHierarchy) continue;
                var definition = root.GetComponent<NodeView>().Definition;
                if (!definition || !definition.edgeProvider) continue;
                foreach (var candidate in definition.edgeProvider.Edges(Session.Document, node, Anchors))
                {
                    if (!candidate.TryPick(sceneCamera, pointer, ref nearestSquared, out var section)) continue;
                    host = node;
                    edge = candidate;
                    range = section;
                }
            }
            return edge != null;
        }

        void HighlightRailingEdge(SnapCurveEdge edge, Vector2 range)
        {
            if (!railingEdge)
            {
                var go = new GameObject("Railing placement edge");
                go.transform.SetParent(transform, false);
                railingEdge = go.AddComponent<LineRenderer>();
                railingEdgeMaterial = new Material(Shader.Find("Sprites/Default"));
                railingEdge.sharedMaterial = railingEdgeMaterial;
                railingEdge.startColor = railingEdge.endColor = new Color(1f, .83f, .2f);
                railingEdge.startWidth = railingEdge.endWidth = .09f;
                railingEdge.useWorldSpace = true;
            }
            int count = edge.SampleCount(range);
            railingEdge.positionCount = count + 1;
            for (int i = 0; i <= count; i++)
                railingEdge.SetPosition(i, edge.WorldPoint(Mathf.Lerp(range.x, range.y, i/(float)count)) + Vector3.up*.025f);
            railingEdge.enabled = true;
        }

        bool PointerInWorld(Vector2 pointer) => sceneCamera.pixelRect.Contains(pointer) &&
            !(EventSystem.current && EventSystem.current.IsPointerOverGameObject());

        void UpdatePlacementPreview()
        {
            if (railingEdge) railingEdge.enabled = false;
            if (placing && editing && BuildingLayoutCommands.SuspendedItem(placingId) && sceneCamera && Mouse.current != null)
            {
                if (placingId == "hanging-chair") PreviewChair(Mouse.current.position.ReadValue());
                else DrawHammockPlacement(Mouse.current.position.ReadValue());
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
            bool valid = TryPlacementPose(definition, pointer, ref parent, out var point, out var angle, out _, out var hit);
            if (!valid && !hit) return;
            if (!valid && invalidTint == null)
            {
                invalidTint = new MaterialPropertyBlock();
                Color tint = new Color32(225, 112, 90, 255);
                invalidTint.SetColor("_BaseColor", tint);
                invalidTint.SetColor("_Color", tint);
            }
            if (previewDefinition != definition)
            {
                ClearPlacementPreview();
                previewDefinition = definition;
                previewSource = new GameObject("Placement preview source");
                previewSource.hideFlags = HideFlags.DontSave;
                try
                {
                    if (definition is BuildingItemDefinition item)
                        Instantiate(item.prefab, previewSource.transform, false);
                    else
                        BuildSpecialPreview(definition);

                    foreach (var filter in previewSource.GetComponentsInChildren<MeshFilter>())
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                        previewParts.Add(new PreviewPart { mesh = filter.sharedMesh, materials = renderer.sharedMaterials,
                            fitPost = GroundedPosts.IsPost(definition.id, filter.transform), localMatrix = filter.transform.localToWorldMatrix });
                    }
                }
                finally
                {
                    // Retain the generated meshes for this tool, without live gameplay components or raycast targets.
                    previewSource.SetActive(false);
                }
            }
            var pose = Matrix4x4.TRS(point, Quaternion.Euler(0, angle, 0), Vector3.one);
            foreach (var part in previewParts)
            {
                var matrix = pose * part.localMatrix;
                if (part.fitPost)
                {
                    float ratio = GroundedPosts.Fit(matrix, part.mesh.bounds, definition.id == "wood-pole", null);
                    matrix *= Matrix4x4.TRS(Vector3.up * (part.mesh.bounds.max.y * (1f-ratio)),
                        Quaternion.identity, new Vector3(1, ratio, 1));
                }
                for (int i = 0; part.mesh && i < Mathf.Min(part.materials.Length, part.mesh.subMeshCount); i++)
                    if (part.materials[i])
                        Graphics.RenderMesh(new RenderParams(part.materials[i]) { camera = sceneCamera, receiveShadows = true, matProps = valid ? null : invalidTint }, part.mesh, i, matrix);
            }
        }

        void BuildSpecialPreview(BuildingDefinition definition)
        {
            // Build the definition once in an isolated document, including child geometry of assembled houses.
            var sample = new BuildingSession(new BuildingDocument(), DefinitionExists);
            HandlerFor(definition.id).Create(sample, definition.id, "", Vector3.zero);
            var doc = sample.Document;
            var roots = new Dictionary<string, GameObject>();
            var anchors = new PathAnchorResolver(doc, (id, socket) => null, FindDefinition);
            foreach (var node in doc.nodes.OrderBy(n => Depth(doc, n)))
            {
                var parent = doc.Find(node.parentId);
                var holder = parent == null ? previewSource.transform :
                    HandlerFor(parent)?.ChildParent(parent, roots[parent.id]) ?? roots[parent.id].transform;
                var root = new GameObject(node.name);
                roots.Add(node.id, root);
                root.transform.SetParent(holder, false);
                var key = NodeDefinitionId(node);
                root.AddComponent<NodeView>().Bind(node.id, key, FindDefinition(key));
                if (node is ItemNode item) Instantiate(catalog.Find(item.itemId).prefab, root.transform, false);
                else HandlerFor(node)?.CreateView(node, root);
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
                if (node is BoardwalkNode path && FindDefinition(path.definitionId) is BoardwalkDefinition road && road.flagstoneMaterial)
                    roots[node.id].GetComponentInChildren<BoardwalkViewCurrent>().Sync(path,road,doc,anchors,null);
                else HandlerFor(node)?.SyncView(node, roots[node.id], doc, anchors);
            }
            foreach (var house in previewSource.GetComponentsInChildren<HouseRoomConnectivity>()) house.RefreshNow();
        }

        void ClearPlacementPreview()
        {
            previewParts.Clear();
            previewDefinition = null;
            if (previewSource) Destroy(previewSource);
            previewSource = null;
        }
    }
}
