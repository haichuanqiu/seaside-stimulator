using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class LinenWindowCurtains : WalkWindowOpening, IBuildingItemViewPart
    {
        [SerializeField] MeshFilter panels;
        [SerializeField] Mesh openPanels, closedPanels;
        bool? defaultOpen;
        Mesh movingPanels;
        Vector3[] closedVertices, openVertices, vertices;
        Vector3[] closedNormals, openNormals, normals;
        Color32[] closedFoldLight, openFoldLight, foldLight;

        protected override Transform AimFrame => panels.transform;
        protected override Bounds OpeningBounds => closedPanels.bounds;
        protected override bool DefaultOpen => defaultOpen == true;
        internal override string Action => OpenNext ? "拉开" : "合上";

        public void ApplyItem(ItemNode item)
        {
            if (defaultOpen == item.curtainsOpen) return;
            defaultOpen = item.curtainsOpen;
            ResetInteraction(InteractionReset.LayoutRestored);
        }

        protected override void ApplyTravel(float t)
        {
            if (t == 0f || t == 1f)
            {
                panels.sharedMesh = t == 1f ? openPanels : closedPanels;
                ReleaseMovingMesh();
                return;
            }
            if (!movingPanels)
            {
                movingPanels = Instantiate(closedPanels);
                movingPanels.MarkDynamic();
                closedVertices = closedPanels.vertices;
                openVertices = openPanels.vertices;
                vertices = new Vector3[closedVertices.Length];
                closedNormals = closedPanels.normals;
                openNormals = openPanels.normals;
                normals = new Vector3[closedNormals.Length];
                closedFoldLight = closedPanels.colors32;
                openFoldLight = openPanels.colors32;
                foldLight = new Color32[closedFoldLight.Length];
                var bounds = closedPanels.bounds;
                bounds.Encapsulate(openPanels.bounds);
                movingPanels.bounds = bounds;
                panels.sharedMesh = movingPanels;
            }
            // The pleats and sliding rings have matching vertices in both authored poses.
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = Vector3.LerpUnclamped(closedVertices[i], openVertices[i], t);
                normals[i] = Vector3.LerpUnclamped(closedNormals[i], openNormals[i], t).normalized;
                foldLight[i] = Color32.LerpUnclamped(closedFoldLight[i], openFoldLight[i], t);
            }
            movingPanels.SetVertices(vertices);
            movingPanels.SetNormals(normals);
            movingPanels.SetColors(foldLight);
        }

        void ReleaseMovingMesh()
        {
            if (!movingPanels) return;
            if (Application.isPlaying) Destroy(movingPanels);
            else DestroyImmediate(movingPanels);
            movingPanels = null;
            closedVertices = openVertices = vertices = null;
            closedNormals = openNormals = normals = null;
            closedFoldLight = openFoldLight = foldLight = null;
        }

        void OnDestroy() => ReleaseMovingMesh();
    }
}
