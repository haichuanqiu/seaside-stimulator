namespace PearlTide.Presentation {
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public sealed class LagoonDriftingAlgae : MonoBehaviour
{
    Mesh bladeMesh;
    Material bladeMaterial;
    GameObject blades;
    float retryAt;

    void Update()
    {
        if (blades || Time.realtimeSinceStartup < retryAt) return;
        retryAt = Time.realtimeSinceStartup + 2f;
        Build();
    }

    void OnEnable()
    {
        // Start runs after scene colliders have been enabled.
        if (Application.isPlaying) return;
        Build();
    }

    void Start()
    {
        if (!blades) Build();
    }

    void Build()
    {
        var shader = Resources.Load<Shader>("PearlTide/LagoonRootedBlade");
        if (!shader) return;
        var meadow = GetComponent<MeshFilter>();
        var source = meadow ? meadow.sharedMesh : null;
        var samples = source && source.isReadable ? source.vertices : null;
        Physics.SyncTransforms();
        Vector3 patchCenter = transform.position;
        float deepest = float.PositiveInfinity;
        for (int direction = 0; direction < 8; direction++)
        {
            float bearing = direction * Mathf.PI / 4f;
            Vector3 probe = transform.position + 5f * new Vector3(Mathf.Cos(bearing), 0, Mathf.Sin(bearing));
            if (FindFloor(probe, samples, out var floor) && floor.y < deepest)
            {
                patchCenter = floor;
                deepest = floor.y;
            }
        }
        bladeMesh = BuildPatch(transform, patchCenter, 42817,
            (Vector3 candidate, out Vector3 root) => FindFloor(candidate, samples, out root));
        if (!bladeMesh) return;
        bladeMaterial = new Material(shader) {hideFlags = HideFlags.DontSave};
        blades = new GameObject("海床摇曳海藻") {hideFlags = HideFlags.DontSave, layer = gameObject.layer};
        blades.transform.SetParent(transform, false);
        blades.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
        blades.AddComponent<MeshRenderer>().sharedMaterial = bladeMaterial;
    }

    internal delegate bool FindRoot(Vector3 candidate, out Vector3 root);

    internal static Mesh BuildPatch(Transform transform, Vector3 patchCenter, int seed, FindRoot findRoot,
        float waterLevel = float.PositiveInfinity, int stalkCount = 17)
    {
        var rng = new System.Random(seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        var positions = new List<Vector3>();
        var indices = new List<int>();
        var uv = new List<Vector2>();
        var plantRoots = new List<Vector3>();
        var bladeFrames = new List<Vector4>();
        var bladeCurves = new List<Vector4>();
        var crossOffsets = new List<Vector3>();
        var stalkShapes = new List<Vector2>();
        var colors = new List<Color>();
        for (int i = 0; i < stalkCount; i++)
        {
            float spread = Mathf.Sqrt(stalkCount / 17f);
            Vector3 candidate = patchCenter + spread * new Vector3(Range(-2.2f, 2.2f), 0, Range(-1.4f, 1.4f));
            if (!findRoot(candidate, out Vector3 root)) continue;
            float heading = Range(0, 2 * Mathf.PI);
            float maturity = Mathf.Pow(Range(0f, 1f), 1.45f);
            float stalkHeight = Mathf.Min(Mathf.Lerp(.85f, 3.15f, maturity), waterLevel - root.y - .50f);
            if (stalkHeight < .65f) continue;
            float stalkLean = Range(.08f, .42f);
            float bladeSlenderness = Range(.033f, .068f);
            float bladeSpacing = Range(1.85f, 3.05f);
            float firstBladeHeight = Range(.12f, .4f);
            Vector3 current = new Vector3(.9f, 0, .35f);
            Vector3 Stipe(float h) => root + Vector3.up * (h * stalkHeight - .035f)
                + current * (stalkHeight * h * (stalkLean + .11f * Mathf.Sin(h * 4f + heading)));
            Vector3 plantRoot = transform.InverseTransformPoint(root);
            Vector4 frame = new Vector4(0, 0, 0, stalkHeight), curve = Vector4.zero;
            void Vertex(Vector3 point, float free, float h, Color tint, Vector3 offset = default)
            {
                positions.Add(transform.InverseTransformPoint(point));
                uv.Add(new Vector2(free, h));
                plantRoots.Add(plantRoot);
                bladeFrames.Add(frame);
                bladeCurves.Add(curve);
                crossOffsets.Add(offset);
                stalkShapes.Add(new Vector2(stalkLean, heading));
                colors.Add(tint);
            }
            void Quad(int a, int b, int c, int d)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(c); indices.Add(b); indices.Add(d);
            }
            int stem = positions.Count;
            const int stalkSegments = 24;
            for (int k = 0; k <= stalkSegments; k++)
            {
                float h = k / (float)stalkSegments;
                for (int s = 0; s < 5; s++)
                {
                    float a = s * 2f * Mathf.PI / 5f;
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vertex(Stipe(h) + radial * Mathf.Lerp(.027f,.011f,h), 0, h, new Color(.19f,.22f,.055f));
                    if (k == 0) continue;
                    int lower = stem + (k-1)*5;
                    int next = (s+1)%5;
                    Quad(lower+s, lower+s+5, lower+next, lower+next+5);
                }
            }
            int bladeCount = Mathf.RoundToInt(Mathf.Lerp(4f, 10f, maturity)) + rng.Next(0, 3);
            for (int blade = 0; blade < bladeCount; blade++)
            {
                float angle = heading + blade * bladeSpacing + Range(-.48f,.48f);
                var lean = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float attach = Mathf.Lerp(firstBladeHeight, .99f,
                    Mathf.Clamp01((blade + Range(-.28f,.28f)) / (bladeCount-1f)));
                Vector3 axis = (lean + current * .78f).normalized;
                var side = Vector3.Cross(Vector3.up, axis);
                float length = (.24f + .73f * Mathf.Lerp(.34f, 2.15f, maturity)) * Range(.62f,1.23f);
                float halfWidth = length * bladeSlenderness * Range(.85f,1.15f);
                float taperStart = Range(.78f,.88f);
                float arch = Range(.04f,.19f);
                float endRise = Range(-.22f,.34f);
                float roll = Range(-1.45f,1.45f);
                float phase = Range(0,6.28f);
                frame = new Vector4(axis.x, axis.z, length, stalkHeight);
                curve = new Vector4(arch, endRise, phase, Range(.88f, 1.12f));
                float hue = Range(0, 1);
                Color tint = Color.Lerp(new Color(.135f,.21f,.028f), new Color(.38f,.39f,.055f), hue);
                int start = positions.Count;
                for (int ring = 0; ring <= 16; ring++)
                {
                    float t = ring / 16f;
                    float width = halfWidth * (1f - Mathf.InverseLerp(taperStart, 1f, t));
                    float collar = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .18f));
                    width *= Mathf.Lerp(.12f, 1f, collar);
                    Vector3 mid = Stipe(attach) + length * (axis*t + Vector3.up *
                        (arch*Mathf.Sin(Mathf.PI*t) + endRise*t) + side * (.11f*t*Mathf.Sin(t*5f+phase)));
                    float twist = .42f + roll*t + .28f*Mathf.Sin(phase + 5f*t);
                    Vector3 cross = side*Mathf.Cos(twist) + Vector3.up*Mathf.Sin(twist);
                    Vector3 face = Vector3.Cross(axis,cross).normalized;
                    for (int column = 0; column < 3; column++)
                    {
                        int edge = column-1;
                        float fold = edge == 0 ? -.06f : .10f*Mathf.Sin(phase+t*17f+edge);
                        Vector3 offset = width * (edge*cross + fold*face);
                        Vertex(mid + offset, t, attach, tint, offset);
                    }
                    if (ring == 0) continue;
                    int n = start + ring*3;
                    Quad(n-3,n,n-2,n+1);
                    Quad(n-2,n+1,n-1,n+2);
                }
            }
        }
        if (positions.Count == 0) return null;
        var mesh = new Mesh {name = "Rooted lagoon blades", hideFlags = HideFlags.DontSave};
        mesh.SetVertices(positions);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, plantRoots);
        mesh.SetUVs(2, bladeFrames);
        mesh.SetUVs(3, bladeCurves);
        mesh.SetUVs(4, crossOffsets);
        mesh.SetUVs(5, stalkShapes);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        var bounds = mesh.bounds;
        bounds.Expand(transform.InverseTransformVector(Vector3.one).magnitude * 6f);
        mesh.bounds = bounds;
        return mesh;
    }

    bool FindFloor(Vector3 candidate, Vector3[] samples, out Vector3 root)
    {
        // Cast only through the seabed elevation band, below the water surface.
        if (Physics.Raycast(candidate + Vector3.up * 3f, Vector3.down, out var hit, 7f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .55f)
        {
            root = hit.point;
            return true;
        }
        // Preview scenes can have a render-only floor. Plant at an actual meadow
        // sample in that case, keeping the lowest nearby vertex as the root.
        root = default;
        if (samples == null || samples.Length == 0) return false;
        float best = float.PositiveInfinity;
        int stride = Mathf.Max(1, samples.Length / 6000);
        for (int i = 0; i < samples.Length; i += stride)
        {
            Vector3 point = transform.TransformPoint(samples[i]);
            float dx = candidate.x - point.x, dz = candidate.z - point.z;
            float distance = dx * dx + dz * dz;
            if (distance >= best) continue;
            best = distance;
            root = point;
        }
        float lowest = root.y;
        for (int i = 0; i < samples.Length; i += stride)
        {
            Vector3 point = transform.TransformPoint(samples[i]);
            float dx = point.x - root.x, dz = point.z - root.z;
            if (dx*dx + dz*dz < .1f) lowest = Mathf.Min(lowest, point.y);
        }
        root.y = lowest;
        return true;
    }

    void OnDisable()
    {
        Release(blades);
        Release(bladeMaterial);
        Release(bladeMesh);
    }

    static void Release(Object obj)
    {
        if (!obj) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }
}

}