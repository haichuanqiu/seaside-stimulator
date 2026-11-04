
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;

public class FlattenedSpheresToMesh : EditorWindow
{
     private GameObject source;
     private Material outputMaterial;

     private int resolution = 55;
     private float padding = 0.1f;
     private float vertexJitter = 0.8f;
     private int randomSeed = 42;

     // Variable density
     private float densityVariation = 0.75f;
     private float densityNoiseScale = 0.055f;
     private float detailNoiseScale = 0.17f;
     private float detailNoiseStrength = 0.3f;
     private float minimumSpacing = 0.55f;
     private float maximumSpacing = 2.5f;

     private bool flatShading = true;
     private bool generateVertexColors = true;
     private bool createCollider = true;
     private bool checkTriangleCoverage = true;

     private float waterLevel = 0f;
     private float shallowDepth = 0.5f;
     private float middleDepth = 3f;
     private float deepDepth = 9f;
     private float colorVariation = 0.045f;

     private Color sandColor =
         new Color(0.92f, 0.82f, 0.64f);

     private Color shallowColor =
         new Color(0.46f, 0.85f, 0.75f);

     private Color middleColor =
         new Color(0.09f, 0.55f, 0.59f);

     private Color deepColor =
         new Color(0.025f, 0.32f, 0.44f);

     private struct Triangle
     {
          public int a, b, c;

          public Triangle(int a, int b, int c)
          {
               this.a = a;
               this.b = b;
               this.c = c;
          }
     }

     private struct Edge : IEquatable<Edge>
     {
          public int a, b;

          public Edge(int x, int y)
          {
               a = Mathf.Min(x, y);
               b = Mathf.Max(x, y);
          }

          public bool Equals(Edge other)
          {
               return a == other.a && b == other.b;
          }

          public override bool Equals(object obj)
          {
               return obj is Edge && Equals((Edge)obj);
          }

          public override int GetHashCode()
          {
               unchecked
               {
                    return a * 73856093 ^ b * 19349663;
               }
          }
     }

     private struct Sample
     {
          public Vector3 position;
          public float spacing;

          public Sample(Vector3 p, float s)
          {
               position = p;
               spacing = s;
          }
     }

     [MenuItem("Tools/Low Poly/Convert Spheres To Mesh")]
     public static void Open()
     {
          GetWindow<FlattenedSpheresToMesh>(
              "Variable Density Seabed");
     }

     private void OnGUI()
     {
          EditorGUILayout.LabelField(
              "Variable Density Low Poly Seabed",
              EditorStyles.boldLabel);

          source = (GameObject)EditorGUILayout.ObjectField(
              "Sphere Group",
              source,
              typeof(GameObject),
              true);

          outputMaterial = (Material)EditorGUILayout.ObjectField(
              "Output Material",
              outputMaterial,
              typeof(Material),
              false);

          EditorGUILayout.Space();

          EditorGUILayout.LabelField(
              "Mesh Settings",
              EditorStyles.boldLabel);

          resolution = EditorGUILayout.IntSlider(
              "Resolution", resolution, 15, 300);

          padding = EditorGUILayout.Slider(
              "Padding", padding, 0f, 2f);

          vertexJitter = EditorGUILayout.Slider(
              "Point Randomness",
              vertexJitter, 0f, 1f);

          randomSeed = EditorGUILayout.IntField(
              "Random Seed", randomSeed);

          EditorGUILayout.Space();

          EditorGUILayout.LabelField(
              "Variable Triangle Density",
              EditorStyles.boldLabel);

          densityVariation = EditorGUILayout.Slider(
              "Density Variation",
              densityVariation, 0f, 1f);

          densityNoiseScale = EditorGUILayout.Slider(
              "Density Noise Scale",
              densityNoiseScale, 0.005f, 0.3f);

          detailNoiseScale = EditorGUILayout.Slider(
              "Detail Noise Scale",
              detailNoiseScale, 0.01f, 0.5f);

          detailNoiseStrength = EditorGUILayout.Slider(
              "Detail Noise Strength",
              detailNoiseStrength, 0f, 1f);

          minimumSpacing = EditorGUILayout.Slider(
              "Minimum Spacing Multiplier",
              minimumSpacing, 0.25f, 1f);

          maximumSpacing = EditorGUILayout.Slider(
              "Maximum Spacing Multiplier",
              maximumSpacing, 1f, 4f);

          EditorGUILayout.Space();

          flatShading = EditorGUILayout.Toggle(
              "Flat Shading", flatShading);

          checkTriangleCoverage = EditorGUILayout.Toggle(
              "Check Triangle Coverage",
              checkTriangleCoverage);

          createCollider = EditorGUILayout.Toggle(
              "Create Mesh Collider", createCollider);

          generateVertexColors = EditorGUILayout.Toggle(
              "Generate Vertex Colors",
              generateVertexColors);

          if (generateVertexColors)
          {
               waterLevel = EditorGUILayout.FloatField(
                   "Water Surface Y", waterLevel);

               shallowDepth = EditorGUILayout.FloatField(
                   "Shallow Depth", shallowDepth);

               middleDepth = EditorGUILayout.FloatField(
                   "Middle Depth", middleDepth);

               deepDepth = EditorGUILayout.FloatField(
                   "Deep Depth", deepDepth);

               colorVariation = EditorGUILayout.Slider(
                   "Face Color Variation",
                   colorVariation, 0f, 0.15f);

               sandColor = EditorGUILayout.ColorField(
                   "Sand Color", sandColor);

               shallowColor = EditorGUILayout.ColorField(
                   "Shallow Color", shallowColor);

               middleColor = EditorGUILayout.ColorField(
                   "Middle Color", middleColor);

               deepColor = EditorGUILayout.ColorField(
                   "Deep Color", deepColor);
          }

          EditorGUILayout.Space();

          if (GUILayout.Button(
              "Generate Variable Density Seabed",
              GUILayout.Height(40)))
          {
               Generate();
          }
     }

     private float DensityAt(float x, float z)
     {
          float largeNoise = Mathf.PerlinNoise(
              x * densityNoiseScale + randomSeed * 0.137f,
              z * densityNoiseScale + randomSeed * 0.173f);

          float smallNoise = Mathf.PerlinNoise(
              x * detailNoiseScale + randomSeed * 0.311f,
              z * detailNoiseScale + randomSeed * 0.419f);

          float noise = Mathf.Lerp(
              largeNoise,
              smallNoise,
              detailNoiseStrength);

          // Smooth regions of fine and coarse triangles.
          noise = Mathf.SmoothStep(0f, 1f, noise);

          float multiplier = Mathf.Lerp(
              minimumSpacing,
              maximumSpacing,
              noise);

          return Mathf.Lerp(
              1f,
              multiplier,
              densityVariation);
     }

     private static bool SampleHeight(
         float x,
         float z,
         float topY,
         float rayDistance,
         List<Collider> colliders,
         out float height)
     {
          Ray ray = new Ray(
              new Vector3(x, topY, z),
              Vector3.down);

          height = float.NegativeInfinity;
          bool found = false;

          foreach (Collider col in colliders)
          {
               RaycastHit hit;

               if (col.Raycast(ray, out hit, rayDistance))
               {
                    if (!found || hit.point.y > height)
                    {
                         height = hit.point.y;
                         found = true;
                    }
               }
          }

          return found;
     }

     private static void AddEdge(
         Dictionary<Edge, int> edges,
         int a,
         int b)
     {
          Edge e = new Edge(a, b);

          int count;

          if (edges.TryGetValue(e, out count))
               edges[e] = count + 1;
          else
               edges.Add(e, 1);
     }

     private static bool InCircumcircle(
         Vector3 p,
         Vector3 a,
         Vector3 b,
         Vector3 c)
     {
          double ax = a.x - p.x;
          double ay = a.z - p.z;

          double bx = b.x - p.x;
          double by = b.z - p.z;

          double cx = c.x - p.x;
          double cy = c.z - p.z;

          double det =
              (ax * ax + ay * ay) *
              (bx * cy - cx * by)
              -
              (bx * bx + by * by) *
              (ax * cy - cx * ay)
              +
              (cx * cx + cy * cy) *
              (ax * by - bx * ay);

          double orientation =
              (b.x - a.x) * (c.z - a.z)
              -
              (b.z - a.z) * (c.x - a.x);

          if (Math.Abs(orientation) < 1e-10)
               return false;

          return orientation > 0
              ? det > 1e-9
              : det < -1e-9;
     }

     private static List<Triangle> Delaunay(
         List<Vector3> points)
     {
          List<Triangle> triangles =
              new List<Triangle>();

          int count = points.Count;

          Bounds bounds = new Bounds(
              points[0], Vector3.zero);

          for (int i = 1; i < count; i++)
               bounds.Encapsulate(points[i]);

          float size = Mathf.Max(
              bounds.size.x,
              bounds.size.z) * 20f + 100f;

          Vector3 center = bounds.center;

          int s0 = points.Count;

          points.Add(new Vector3(
              center.x - 2f * size,
              0,
              center.z - size));

          int s1 = points.Count;

          points.Add(new Vector3(
              center.x,
              0,
              center.z + 2f * size));

          int s2 = points.Count;

          points.Add(new Vector3(
              center.x + 2f * size,
              0,
              center.z - size));

          triangles.Add(new Triangle(s0, s1, s2));

          for (int i = 0; i < count; i++)
          {
               Dictionary<Edge, int> edges =
                   new Dictionary<Edge, int>();

               for (int t = triangles.Count - 1; t >= 0; t--)
               {
                    Triangle tri = triangles[t];

                    if (InCircumcircle(
                        points[i],
                        points[tri.a],
                        points[tri.b],
                        points[tri.c]))
                    {
                         AddEdge(edges, tri.a, tri.b);
                         AddEdge(edges, tri.b, tri.c);
                         AddEdge(edges, tri.c, tri.a);

                         triangles.RemoveAt(t);
                    }
               }

               foreach (KeyValuePair<Edge, int> pair in edges)
               {
                    if (pair.Value == 1)
                    {
                         triangles.Add(new Triangle(
                             pair.Key.a,
                             pair.Key.b,
                             i));
                    }
               }
          }

          triangles.RemoveAll(t =>
              t.a >= count ||
              t.b >= count ||
              t.c >= count);

          points.RemoveRange(
              count,
              points.Count - count);

          return triangles;
     }

     private Color EvaluateColor(float y)
     {
          float depth = waterLevel - y;

          if (depth <= 0f)
               return sandColor;

          if (depth < shallowDepth)
          {
               return Color.Lerp(
                   sandColor,
                   shallowColor,
                   Mathf.Clamp01(
                       depth / Mathf.Max(
                           0.001f, shallowDepth)));
          }

          if (depth < middleDepth)
          {
               return Color.Lerp(
                   shallowColor,
                   middleColor,
                   Mathf.Clamp01(
                       (depth - shallowDepth) /
                       Mathf.Max(
                           0.001f,
                           middleDepth - shallowDepth)));
          }

          return Color.Lerp(
              middleColor,
              deepColor,
              Mathf.Clamp01(
                  (depth - middleDepth) /
                  Mathf.Max(
                      0.001f,
                      deepDepth - middleDepth)));
     }

     private static void AddTriangle(
         List<Vector3> vertices,
         List<int> indices,
         List<Color> colors,
         Vector3 a,
         Vector3 b,
         Vector3 c,
         Color faceColor)
     {
          Vector3 normal = Vector3.Cross(
              b - a, c - a);

          if (normal.y < 0f)
          {
               Vector3 temp = b;
               b = c;
               c = temp;
          }

          int start = vertices.Count;

          vertices.Add(a);
          vertices.Add(b);
          vertices.Add(c);

          indices.Add(start);
          indices.Add(start + 1);
          indices.Add(start + 2);

          colors.Add(faceColor);
          colors.Add(faceColor);
          colors.Add(faceColor);
     }

     private void Generate()
     {
          if (source == null)
          {
               EditorUtility.DisplayDialog(
                   "Missing Source",
                   "Assign the sphere group.",
                   "OK");
               return;
          }

          Collider[] all =
              source.GetComponentsInChildren<Collider>();

          List<Collider> colliders =
              new List<Collider>();

          foreach (Collider col in all)
          {
               if (col.enabled &&
                   col.gameObject.activeInHierarchy)
               {
                    colliders.Add(col);
               }
          }

          if (colliders.Count == 0)
          {
               Debug.LogError(
                   "No active source colliders found.");
               return;
          }

          Physics.SyncTransforms();

          Bounds bounds = colliders[0].bounds;

          foreach (Collider col in colliders)
               bounds.Encapsulate(col.bounds);

          float minX = bounds.min.x - padding;
          float maxX = bounds.max.x + padding;

          float minZ = bounds.min.z - padding;
          float maxZ = bounds.max.z + padding;

          float topY = bounds.max.y + 10f;
          float rayDistance = bounds.size.y + 20f;

          float baseSpacing = Mathf.Max(
              (maxX - minX) / resolution,
              (maxZ - minZ) / resolution);

          float candidateStep =
              baseSpacing *
              Mathf.Max(0.25f, minimumSpacing) *
              0.65f;

          System.Random random =
              new System.Random(randomSeed);

          List<Sample> samples =
              new List<Sample>();

          // Spatial hash for efficient variable-radius
          // Poisson-like sampling.
          float hashCell = Mathf.Max(
              0.001f,
              baseSpacing * minimumSpacing * 0.5f);

          Dictionary<Vector2Int, List<int>> spatial =
              new Dictionary<Vector2Int, List<int>>();

          int countX = Mathf.CeilToInt(
              (maxX - minX) / candidateStep);

          int countZ = Mathf.CeilToInt(
              (maxZ - minZ) / candidateStep);

          for (int z = 0; z <= countZ; z++)
          {
               for (int x = 0; x <= countX; x++)
               {
                    float px = minX + x * candidateStep;
                    float pz = minZ + z * candidateStep;

                    px +=
                        ((float)random.NextDouble() * 2f - 1f)
                        * candidateStep * 0.5f
                        * vertexJitter;

                    pz +=
                        ((float)random.NextDouble() * 2f - 1f)
                        * candidateStep * 0.5f
                        * vertexJitter;

                    if (px < minX || px > maxX ||
                        pz < minZ || pz > maxZ)
                         continue;

                    float desiredSpacing =
                        baseSpacing * DensityAt(px, pz);

                    desiredSpacing = Mathf.Max(
                        0.001f, desiredSpacing);

                    Vector2Int cell = new Vector2Int(
                        Mathf.FloorToInt(px / hashCell),
                        Mathf.FloorToInt(pz / hashCell));

                    int searchRadius = Mathf.CeilToInt(
                        baseSpacing *
                        Mathf.Max(1f, maximumSpacing) /
                        hashCell) + 1;

                    bool tooClose = false;

                    for (int dz = -searchRadius;
                        dz <= searchRadius && !tooClose;
                        dz++)
                    {
                         for (int dx = -searchRadius;
                             dx <= searchRadius && !tooClose;
                             dx++)
                         {
                              Vector2Int key = new Vector2Int(
                                  cell.x + dx,
                                  cell.y + dz);

                              List<int> nearby;

                              if (!spatial.TryGetValue(
                                  key, out nearby))
                                   continue;

                              foreach (int index in nearby)
                              {
                                   Sample other = samples[index];

                                   float required = Mathf.Max(
                                       desiredSpacing,
                                       other.spacing);

                                   float distanceSquared =
                                       (other.position.x - px) *
                                       (other.position.x - px)
                                       +
                                       (other.position.z - pz) *
                                       (other.position.z - pz);

                                   if (distanceSquared <
                                       required * required)
                                   {
                                        tooClose = true;
                                        break;
                                   }
                              }
                         }
                    }

                    if (tooClose)
                         continue;

                    float height;

                    if (!SampleHeight(
                        px, pz,
                        topY, rayDistance,
                        colliders,
                        out height))
                         continue;

                    int newIndex = samples.Count;

                    samples.Add(new Sample(
                        new Vector3(px, height, pz),
                        desiredSpacing));

                    List<int> bucket;

                    if (!spatial.TryGetValue(
                        cell, out bucket))
                    {
                         bucket = new List<int>();
                         spatial.Add(cell, bucket);
                    }

                    bucket.Add(newIndex);
               }
          }

          if (samples.Count < 3)
          {
               Debug.LogError(
                   "Not enough sample points.");
               return;
          }

          List<Vector3> points =
              new List<Vector3>();

          foreach (Sample sample in samples)
               points.Add(sample.position);

          List<Triangle> delaunay =
              Delaunay(points);

          List<Vector3> vertices =
              new List<Vector3>();

          List<int> indices =
              new List<int>();

          List<Color> colors =
              new List<Color>();

          Vector3 origin = new Vector3(
              bounds.center.x,
              0f,
              bounds.center.z);

          foreach (Triangle tri in delaunay)
          {
               Vector3 a = points[tri.a];
               Vector3 b = points[tri.b];
               Vector3 c = points[tri.c];

               float localSpacing = Mathf.Max(
                   samples[tri.a].spacing,
                   samples[tri.b].spacing,
                   samples[tri.c].spacing);

               float maxEdge = localSpacing * 3.2f;

               if (Vector2.Distance(
                   new Vector2(a.x, a.z),
                   new Vector2(b.x, b.z)) > maxEdge)
                    continue;

               if (Vector2.Distance(
                   new Vector2(b.x, b.z),
                   new Vector2(c.x, c.z)) > maxEdge)
                    continue;

               if (Vector2.Distance(
                   new Vector2(c.x, c.z),
                   new Vector2(a.x, a.z)) > maxEdge)
                    continue;

               if (checkTriangleCoverage)
               {
                    Vector3[] tests =
                    {
                    (a + b + c) / 3f,
                    (a + b) * 0.5f,
                    (b + c) * 0.5f,
                    (c + a) * 0.5f
                };

                    bool covered = true;

                    foreach (Vector3 test in tests)
                    {
                         float hitY;

                         if (!SampleHeight(
                             test.x, test.z,
                             topY, rayDistance,
                             colliders,
                             out hitY))
                         {
                              covered = false;
                              break;
                         }
                    }

                    if (!covered)
                         continue;
               }

               float averageY =
                   (a.y + b.y + c.y) / 3f;

               Color faceColor =
                   generateVertexColors
                   ? EvaluateColor(averageY)
                   : Color.white;

               float variation =
                   1f +
                   ((float)random.NextDouble() * 2f - 1f)
                   * colorVariation;

               faceColor.r = Mathf.Clamp01(
                   faceColor.r * variation);

               faceColor.g = Mathf.Clamp01(
                   faceColor.g * variation);

               faceColor.b = Mathf.Clamp01(
                   faceColor.b * variation);

               AddTriangle(
                   vertices,
                   indices,
                   colors,
                   a - origin,
                   b - origin,
                   c - origin,
                   faceColor);
          }

          if (vertices.Count == 0)
          {
               Debug.LogError(
                   "No triangles generated.");
               return;
          }

          Mesh mesh = new Mesh();
          mesh.name = "LowPolySeabed_VariableDensity";

          mesh.indexFormat = IndexFormat.UInt32;

          mesh.SetVertices(vertices);
          mesh.SetTriangles(indices, 0);
          mesh.SetColors(colors);

          if (flatShading)
               mesh.RecalculateNormals();
          else
               SmoothNormals(mesh);

          mesh.RecalculateBounds();

          string path =
              EditorUtility.SaveFilePanelInProject(
                  "Save Variable Density Seabed",
                  "LowPolySeabed_VariableDensity",
                  "asset",
                  "Choose where to save the mesh.");

          if (string.IsNullOrEmpty(path))
          {
               DestroyImmediate(mesh);
               return;
          }

          path = AssetDatabase.GenerateUniqueAssetPath(path);

          AssetDatabase.CreateAsset(mesh, path);
          AssetDatabase.SaveAssets();

          GameObject result =
              new GameObject(
                  "LowPolySeabed_VariableDensity");

          Undo.RegisterCreatedObjectUndo(
              result,
              "Create Variable Density Seabed");

          result.transform.position = origin;
          result.transform.rotation = Quaternion.identity;
          result.transform.localScale = Vector3.one;

          MeshFilter filter =
              result.AddComponent<MeshFilter>();

          filter.sharedMesh = mesh;

          MeshRenderer renderer =
              result.AddComponent<MeshRenderer>();

          if (outputMaterial != null)
          {
               renderer.sharedMaterial = outputMaterial;
          }
          else
          {
               MeshRenderer sourceRenderer =
                   source.GetComponentInChildren<MeshRenderer>();

               if (sourceRenderer != null)
                    renderer.sharedMaterial =
                        sourceRenderer.sharedMaterial;
          }

          if (createCollider)
          {
               MeshCollider meshCollider =
                   result.AddComponent<MeshCollider>();

               meshCollider.sharedMesh = mesh;
          }

          Selection.activeGameObject = result;
          EditorGUIUtility.PingObject(result);

          Debug.Log(
              "Variable density seabed generated. " +
              "Points: " + points.Count +
              ", Triangles: " + indices.Count / 3 +
              ", Asset: " + path);
     }

     private static void SmoothNormals(Mesh mesh)
     {
          Vector3[] vertices = mesh.vertices;
          int[] triangles = mesh.triangles;

          Dictionary<Vector3, Vector3> sums =
              new Dictionary<Vector3, Vector3>();

          for (int i = 0; i < triangles.Length; i += 3)
          {
               Vector3 a = vertices[triangles[i]];
               Vector3 b = vertices[triangles[i + 1]];
               Vector3 c = vertices[triangles[i + 2]];

               Vector3 normal =
                   Vector3.Cross(b - a, c - a);

               AddNormal(sums, a, normal);
               AddNormal(sums, b, normal);
               AddNormal(sums, c, normal);
          }

          Vector3[] normals =
              new Vector3[vertices.Length];

          for (int i = 0; i < vertices.Length; i++)
               normals[i] = sums[vertices[i]].normalized;

          mesh.normals = normals;
     }

     private static void AddNormal(
         Dictionary<Vector3, Vector3> sums,
         Vector3 point,
         Vector3 normal)
     {
          Vector3 current;

          if (sums.TryGetValue(point, out current))
               sums[point] = current + normal;
          else
               sums.Add(point, normal);
     }
}
