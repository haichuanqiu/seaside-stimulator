using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        readonly List<MeshFilter> outlinedMeshes = new List<MeshFilter>();
        Material selectionOutline;

        void LateUpdate()
        {
            if (!editing || !sceneCamera) return;
            if (GetComponent<BoardwalkBuildingHandler>() is BoardwalkBuildingHandler boardwalk && boardwalk.IsEditing && !boardwalk.boardwalkEditor.HasSelectedPath) return;
            var selection = SelectedObject;
            var house = GetComponent<HouseBuildingHandler>();
            if (house && house.UI is HouseEditorUI houseUI && houseUI.BuildingMode)
                selection = houseUI.StructureSelection;
            if (!selection) return;

            if (!selectionOutline)
            {
                var shader = Resources.Load<Shader>("SelectionOutline");
                if (!shader || !shader.isSupported) return;
                selectionOutline = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            selection.GetComponentsInChildren(false, outlinedMeshes);
            foreach (var filter in outlinedMeshes)
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!mesh || !renderer || !renderer.enabled || renderer.forceRenderingOff) continue;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    Graphics.DrawMesh(mesh, renderer.localToWorldMatrix, selectionOutline,
                        filter.gameObject.layer, sceneCamera, i, null, ShadowCastingMode.Off, false,
                        null, LightProbeUsage.Off);
            }
        }
    }
}
