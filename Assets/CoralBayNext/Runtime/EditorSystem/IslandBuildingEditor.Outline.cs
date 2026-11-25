using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        readonly List<MeshFilter> outlinedMeshes = new List<MeshFilter>();
        Material selectionOutline;
        Material structureHighlight;
        Material roofGeometryHighlight;

        void LateUpdate()
        {
            UpdatePlacementPreview();
            if (!editing || !sceneCamera || (dragging && dragPreviewStarted)) return;
            if (GetComponent<BoardwalkBuildingHandler>() is BoardwalkBuildingHandler boardwalk && boardwalk.IsEditing && !boardwalk.boardwalkEditor.HasSelectedPath) return;
            if (IsChair(Session?.Document.Find(SelectedId)) || IsHammock(Session?.Document.Find(SelectedId))) return;
            var selection = SelectedObject;
            var house = GetComponent<HouseBuildingHandler>();
            var houseEditor = house ? house.UI as HouseEditorUI : null;
            bool highlightStructure = houseEditor && houseEditor.BuildingMode;
            if (!highlightStructure && !selection) return;

            if (!EnsureSelectionOutline()) return;
            if (highlightStructure && !structureHighlight)
            {
                structureHighlight = new Material(selectionOutline) { hideFlags = HideFlags.HideAndDontSave };
                structureHighlight.SetFloat("_Cull", (float)CullMode.Back);
                structureHighlight.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                structureHighlight.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                structureHighlight.SetFloat("_OutlinePixels", 0f);
                structureHighlight.SetColor("_OutlineColor", new Color(.25f, 1f, .83f, .3f));
                roofGeometryHighlight = new Material(structureHighlight) { hideFlags = HideFlags.HideAndDontSave };
                // This proxy replaces the original roof renderer. Its nearest surface must
                // occlude both transparent water and highlights submitted later in the frame.
                roofGeometryHighlight.SetFloat("_ZWrite", 1);
                roofGeometryHighlight.SetFloat("_FaceShading", 1);
                roofGeometryHighlight.SetFloat("_SrcBlend", (float)BlendMode.One);
                roofGeometryHighlight.SetFloat("_DstBlend", (float)BlendMode.Zero);
                roofGeometryHighlight.renderQueue = (int)RenderQueue.Geometry;
                roofGeometryHighlight.SetColor("_OutlineColor", new Color(.25f, 1f, .83f, 1f));
            }
            if (highlightStructure)
            {
                foreach (var structure in houseEditor.HighlightedStructures())
                    DrawHighlightedStructure(structure);
            }
            else DrawSelection(selection, selectionOutline);
        }

        bool EnsureSelectionOutline()
        {
            if (selectionOutline) return true;
            var shader = Resources.Load<Shader>("SelectionOutline");
            if (!shader || !shader.isSupported) return false;
            selectionOutline = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        void IWalkConstruction.HighlightDemolition(string id)
        {
            if (TryGetNodeObject(id,out var target) && EnsureSelectionOutline())
                DrawSelection(target.transform, selectionOutline);
        }

        void DrawHighlightedStructure(Transform selection)
        {
            if (selection.TryGetComponent<NodeView>(out var selectedNode) &&
                selection.GetComponentInChildren<HouseBlockView>() is HouseBlockView block)
            {
                var connectivity = block.GetComponentInParent<HouseRoomConnectivity>();
                if (connectivity) connectivity.QueueSelectedRoof(selectedNode.Id, roofGeometryHighlight, sceneCamera);
            }
            DrawSelection(selection, structureHighlight);
        }

        void DrawSelection(Transform selection, Material material)
        {
            selection.GetComponentsInChildren(false, outlinedMeshes);
            foreach (var filter in outlinedMeshes)
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!mesh || !renderer || !renderer.enabled || renderer.forceRenderingOff) continue;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    DrawSelectionMesh(mesh, renderer, i, material);
            }
        }

        void DrawSelectionMesh(Mesh mesh, MeshRenderer renderer, int submesh, Material material)
        {
            Graphics.DrawMesh(mesh, renderer.localToWorldMatrix, material, renderer.gameObject.layer,
                sceneCamera, submesh, null, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
    }
}
