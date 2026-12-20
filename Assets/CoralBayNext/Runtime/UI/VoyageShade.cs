using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // A single quad leaves the view of the sea unobscured above the voyage captions.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VoyageShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            var clear = color;
            clear.a = 0;
            mesh.AddVert(new Vector3(r.xMin, r.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin, r.yMax), clear, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax, r.yMax), clear, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax, r.yMin), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
    }
}
