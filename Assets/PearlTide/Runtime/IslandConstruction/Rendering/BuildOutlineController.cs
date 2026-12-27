using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    internal sealed class BuildOutlineController
    {
        readonly List<MeshFilter> outlinedMeshes = new List<MeshFilter>();
        readonly List<Material> outlinedMaterials = new();
        Material selectionOutline;
        public void Dispose()
        {
            if (selectionOutline) Object.Destroy(selectionOutline);
            selectionOutline = null;
        }

        internal bool EnsureSelectionOutline()
        {
            if (selectionOutline) return true;
            var shader = Resources.Load<Shader>("PearlTide/SelectionOutline");
            if (!shader || !shader.isSupported) return false;
            selectionOutline = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        internal void DrawHighlightedStructure(Transform selection, Camera sceneCamera)
        {
            if (selection.TryGetComponent<NodeView>(out var selectedNode) &&
                selection.GetComponentInChildren<HouseBlockView>() is HouseBlockView block)
            {
                var connectivity = block.GetComponentInParent<HouseRoomConnectivity>();
                if (connectivity) connectivity.QueueSelectedRoof(selectedNode.Id, selectionOutline, sceneCamera);
            }
            DrawSelection(selection, sceneCamera);
        }

        internal void DrawSelection(Transform selection, Camera sceneCamera)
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
                        DrawSelectionMesh(mesh, renderer, i, selectionOutline, sceneCamera);
                }
            }
        }

        void DrawSelectionMesh(Mesh mesh, MeshRenderer renderer, int submesh, Material material, Camera sceneCamera)
        {
            Graphics.DrawMesh(mesh, renderer.localToWorldMatrix, material, renderer.gameObject.layer,
                sceneCamera, submesh, null, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        }
    }
}
