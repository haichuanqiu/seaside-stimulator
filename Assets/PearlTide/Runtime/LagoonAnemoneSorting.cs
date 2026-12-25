namespace PearlTide.Presentation {
using System;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways, RequireComponent(typeof(MeshFilter))]
public sealed class LagoonAnemoneSorting : MonoBehaviour
{
    MeshFilter filter;
    Mesh source, sorted;
    Vector3[] vertices;
    readonly System.Collections.Generic.List<Vector3> anchors = new System.Collections.Generic.List<Vector3>();
    // Each authored stalk has seven flexible spans followed by a rigid rounded cap.
    const int RingSize = 16;
    const int RingsPerStalk = 12;
    const int BodySpans = 7;
    const float RingRadiusScale = 1f / 1.12f;
    [SerializeField, Min(0.1f)] float stalkLength = 1f;
    [SerializeField, Min(0.1f)] float stalkThickness = 1f;
    Vector3[] restNormals, posedVertices, posedNormals, centers;
    float lastPoseTime = float.NaN;
    Vector4[] restAxes;
    int[] indices, output, order, scratch;
    ushort[] keys;
    float[] distance;
    readonly int[] counts = new int[256];

    void OnEnable()
    {
        filter = GetComponent<MeshFilter>();


        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
    }

    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if ((camera.cullingMask & (1 << gameObject.layer)) == 0 || !filter.sharedMesh) return;
        if (!sorted || (filter.sharedMesh != sorted && filter.sharedMesh != source))
        {
            Release();
            source = filter.sharedMesh;
            sorted = Instantiate(source);
            sorted.hideFlags = HideFlags.HideAndDontSave;
            sorted.MarkDynamic();
            vertices = source.vertices;
            restNormals = source.normals;
            posedVertices = new Vector3[vertices.Length];
            posedNormals = new Vector3[vertices.Length];
            centers = new Vector3[vertices.Length / RingSize];
            for (int i = 0; i < vertices.Length; i++)
                centers[i / RingSize] += vertices[i] / RingSize;
            lastPoseTime = float.NaN;
            restAxes = source.tangents;
            source.GetUVs(1,anchors);
            indices = source.triangles;
            output = new int[indices.Length];
            order = new int[indices.Length / 3];
            scratch = new int[order.Length];
            keys = new ushort[order.Length];
            distance = new float[vertices.Length];
        }

        Vector3 eye = camera.transform.position;
        Matrix4x4 matrix = transform.localToWorldMatrix;
        float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        if (time != lastPoseTime)
        {
            Pose(time, matrix);
            lastPoseTime = time;
        }
        float min = float.PositiveInfinity, max = 0;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = matrix.MultiplyPoint3x4(posedVertices[i]);
            float d = Vector3.Distance(p, eye);
            distance[i] = d;
            min = Mathf.Min(min,d);
            max = Mathf.Max(max,d);
        }

        float scale = 65535f / Mathf.Max(max-min,.0001f);
        for (int t = 0; t < order.Length; t++)
        {
            int j = 3*t;
            float mean = (distance[indices[j]]+distance[indices[j+1]]+distance[indices[j+2]])/3f;
            keys[t] = (ushort)Mathf.Clamp((max-mean)*scale,0,65535);
            order[t] = t;
        }
        SortByte(order,scratch,0);
        SortByte(scratch,order,8);
        for (int t = 0; t < order.Length; t++)
        {
            int j = order[t]*3;
            output[t*3] = indices[j];
            output[t*3+1] = indices[j+1];
            output[t*3+2] = indices[j+2];
        }
        sorted.SetTriangles(output,0,false);
        filter.sharedMesh = sorted;
    }

    void Pose(float time, Matrix4x4 matrix)
    {
        Vector3 flow = transform.InverseTransformDirection(new Vector3(.8f, 0, .6f));
        for (int first = 0; first < centers.Length; first += RingsPerStalk)
        {
            int baseVertex = first * RingSize;
            Vector3 root = matrix.MultiplyPoint3x4(anchors[baseVertex]);
            Vector3 hinge = Vector3.Cross((Vector3)restAxes[baseVertex], flow).normalized;
            float phase = (root.x * .8f + root.z * .6f) * .94f - time * .67f;
            Vector3 joint = centers[first];
            Quaternion rotation = Quaternion.identity;
            for (int k = 0; k < RingsPerStalk; k++)
            {
                int ring = first + k;
                if (k > 0)
                {
                    // Scale the span from its root, then transport it through the bend.
                    float mid = Mathf.Min(1f, (k - .5f) / BodySpans);
                    Quaternion span = k <= BodySpans ? Bend(mid, phase, hinge) : rotation;
                    float spanScale = k <= BodySpans ? stalkLength : stalkThickness;
                    joint += span * (centers[ring] - centers[ring - 1]) * spanScale;
                    if (k <= BodySpans) rotation = Bend(k / (float)BodySpans, phase, hinge);
                }
                for (int j = 0; j < RingSize; j++)
                {
                    int vertex = ring * RingSize + j;
                    posedVertices[vertex] = joint + rotation * ((vertices[vertex] - centers[ring]) * (RingRadiusScale * stalkThickness));
                    posedNormals[vertex] = rotation * restNormals[vertex];
                }
            }
        }
        sorted.SetVertices(posedVertices);
        sorted.RecalculateBounds();
        sorted.SetNormals(posedNormals);
    }

    static Quaternion Bend(float height, float phase, Vector3 hinge)
    {
        float amplitude = 76f * Mathf.Sin(height * Mathf.PI * .5f);
        return Quaternion.AngleAxis(amplitude * Mathf.Sin(phase + 2.85f * height), hinge);
    }

    void SortByte(int[] input, int[] dest, int shift)
    {
        Array.Clear(counts,0,counts.Length);
        foreach (int t in input) counts[(keys[t] >> shift) & 255]++;
        int sum = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            int count = counts[i];
            counts[i] = sum;
            sum += count;
        }
        foreach (int t in input) dest[counts[(keys[t] >> shift) & 255]++] = t;
    }

    void AfterCamera(ScriptableRenderContext context, Camera camera)
    {
        if (sorted && filter.sharedMesh == sorted) filter.sharedMesh = source;
    }

    void Release()
    {
        if (!sorted) return;
        if (filter.sharedMesh == sorted) filter.sharedMesh = source;
        if (Application.isPlaying) Destroy(sorted); else DestroyImmediate(sorted);
        sorted = null;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        Release();
    }
}

}