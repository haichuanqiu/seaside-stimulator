using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class OverwaterNet : MonoBehaviour
    {
        const float Width = 4f, Depth = 3f, Pitch = .25f, Radius = .009f;
        const int Sides = 8;
        MeshFilter filter;
        MeshCollider ropes;
        Mesh original, resized;
        Vector2 lastAspect = Vector2.one;

        void Awake()
        {
            filter = GetComponent<MeshFilter>();
            ropes = GetComponent<MeshCollider>();
            original = filter.sharedMesh;
        }

        void LateUpdate()
        {
            var scale = transform.lossyScale;
            if (scale.y <= 0f || scale.x <= 0f || scale.z <= 0f) return;
            var aspect = new Vector2(scale.x / scale.y, scale.z / scale.y);
            if (Mathf.Approximately(aspect.x,lastAspect.x) && Mathf.Approximately(aspect.y,lastAspect.y)) return;
            lastAspect = aspect;
            var mesh = original;
            if (aspect != Vector2.one)
            {
                if (!resized) resized = new Mesh { name = "Resized net ropes" };
                Build(resized, aspect);
                mesh = resized;
            }
            filter.sharedMesh = mesh;
            ropes.sharedMesh = mesh;
        }

        // Build circular strands in metres, then undo the frame's nonuniform scale.
        // Both directions use one pitch. Partial cells are shared equally by opposite borders.
        internal static void Build(Mesh mesh, Vector2 aspect)
        {
            float width = Width * aspect.x, depth = Depth * aspect.y;
            float pitch = Mathf.Max(Pitch, Mathf.Max(width, depth) / 256f);
            var vertices = new List<Vector3>();
            var indices = new List<int>();

            void Strands(bool alongZ, float breadth, float length)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(breadth / pitch - .0001f) - 1);
                var axis = alongZ ? Vector3.forward : Vector3.right;
                var across = alongZ ? Vector3.right : Vector3.forward;
                var radial = Vector3.Cross(axis, Vector3.up);
                for (int i = 0; i < count; i++)
                {
                    var center = across * ((i - (count - 1) * .5f) * pitch);
                    int first = vertices.Count;
                    for (int j = 0; j < Sides; j++)
                    {
                        float angle = 2f * Mathf.PI * j / Sides;
                        var offset = center + Radius * (Mathf.Cos(angle) * Vector3.up + Mathf.Sin(angle) * radial);
                        for (int end = -1; end <= 1; end += 2)
                        {
                            var p = offset + axis * (end * .5f * length);
                            vertices.Add(new Vector3(p.x / aspect.x, p.y, p.z / aspect.y));
                        }
                        int a = first + 2*j, b = first + 2*((j+1)%Sides);
                        indices.Add(a); indices.Add(b); indices.Add(a+1);
                        indices.Add(a+1); indices.Add(b); indices.Add(b+1);
                    }
                }
            }
            Strands(true,width,depth);
            Strands(false,depth,width);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (resized) Destroy(resized);
        }
    }
}
