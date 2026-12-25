using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        readonly List<MeshFilter> outlinedMeshes = new List<MeshFilter>();
        readonly List<Material> outlinedMaterials = new();
        Material selectionOutline;


        string lastMessage;
        float messageUntil;

        void LateUpdate()
        {
            var boardwalk = editing ? GetComponent<BoardwalkBuildingHandler>() : null;
            RefreshSelectedOffsetGuide(boardwalk);
            if (editing && status)
            {
                if (lastMessage != status.text) { lastMessage = status.text; messageUntil = Time.unscaledTime + 5; }
                else if (!string.IsNullOrEmpty(lastMessage) && Time.unscaledTime >= messageUntil)
                { status.text = ""; lastMessage = ""; }
            }
            TickLandings();
            UpdatePlacementPreview();
            if (!editing || !sceneCamera || (dragging && dragPreviewStarted)) return;
            if (ActiveCurve is CurvePathBuildingHandler path && !path.Tool.HighlightWholePath) return;
            if (UsesAnchors(Session?.Document.Find(SelectedId))) return;
            var selection = SelectedObject;
            var house = GetComponent<HouseBuildingHandler>();
            var houseEditor = house ? house.UI as HouseEditorUI : null;
            if (houseEditor && houseEditor.ScopeOpen) return;
            bool highlightStructure = houseEditor && houseEditor.BuildingMode;
            if (!highlightStructure && !selection) return;

            if (!EnsureSelectionOutline()) return;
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
            var shader = Resources.Load<Shader>("PearlTide/SelectionOutline");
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
                if (connectivity) connectivity.QueueSelectedRoof(selectedNode.Id, selectionOutline, sceneCamera);
            }
            DrawSelection(selection, selectionOutline);
        }

        void DrawSelection(Transform selection, Material material)
        {
            selection.GetComponentsInChildren(false, outlinedMeshes);
            foreach (var filter in outlinedMeshes)
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!mesh || !renderer || !renderer.enabled || renderer.forceRenderingOff) continue;
                renderer.GetSharedMaterials(outlinedMaterials);
                for (int i = 0; i < mesh.subMeshCount && i < outlinedMaterials.Count; i++)
                {
                    var surface = outlinedMaterials[i];
                    // Transparent surfaces do not occlude the back faces of the outline mesh.
                    // Expanding a cutout sprig would reveal its entire rectangular backing.
                    if (surface && surface.renderQueue <= (int)RenderQueue.GeometryLast &&
                        surface.GetTag("SelectionOutline", false) != "Off")
                        DrawSelectionMesh(mesh, renderer, i, material);
                }
            }
        }

        void DrawSelectionMesh(Mesh mesh, MeshRenderer renderer, int submesh, Material material)
        {
            Graphics.DrawMesh(mesh, renderer.localToWorldMatrix, material, renderer.gameObject.layer,
                sceneCamera, submesh, null, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
    }
}
