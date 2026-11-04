
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;

public class LowPolyIslandEdgeOptimizer : EditorWindow
{
     private Mesh sourceMesh;
     private MeshFilter targetFilter;

     private float edgeWidth = 8f;
     private float edgeDrop = 5f;
     private int ringCount = 8;
     private float curvePower = 1.5f;
     private float weldTolerance = 0.001f;

     [MenuItem("Tools/Low Poly/Optimize Island Edge")]
     public static void Open()
     {
          GetWindow<LowPolyIslandEdgeOptimizer>(
              "Island Edge Optimizer");
     }

     private void OnGUI()
     {
          EditorGUILayout.LabelField(
              "Low Poly Island Edge Optimizer",
              EditorStyles.boldLabel);

          EditorGUILayout.Space();

          sourceMesh = (Mesh)EditorGUILayout.ObjectField(
              "Source Mesh Asset",
              sourceMesh,
              typeof(Mesh),
              false);

          targetFilter = (MeshFilter)EditorGUILayout.ObjectField(
              "Scene Mesh Filter (Optional)",
              targetFilter,
              typeof(MeshFilter),
              true);

          EditorGUILayout.Space();

          edgeWidth = EditorGUILayout.Slider(
              "Edge Width", edgeWidth, 0.5f, 50f);

          edgeDrop = EditorGUILayout.Slider(
              "Edge Drop", edgeDrop, 0.1f, 30f);

          ringCount = EditorGUILayout.IntSlider(
              "Transition Rings", ringCount, 2, 32);

          curvePower = EditorGUILayout.Slider(
              "Drop Curve", curvePower, 0.5f, 4f);

          weldTolerance = EditorGUILayout.FloatField(
              "Weld Tolerance", weldTolerance);

          EditorGUILayout.HelpBox(
              "Keeps the original mesh unchanged. " +
              "Adds outward low-poly transition rings " +
              "and lowers the outer edge. " +
              "Works best with a single connected island.",
              MessageType.Info);

          if (GUILayout.Button(
              "Generate Optimized Mesh",
              GUILayout.Height(36)))
          {
               Generate();
          }
     }

     private struct EdgeKey : IEquatable<EdgeKey>
     {
          public int a;
          public int b;

          public EdgeKey(int x, int y)
          {
               a = Mathf.Min(x, y);
               b = Mathf.Max(x, y);
          }

          public bool Equals(EdgeKey other)
          {
               return a == other.a && b == other.b;
          }

          public override bool Equals(object obj)
          {
               return obj is EdgeKey &&
                      Equals((EdgeKey)obj);
          }

          public override int GetHashCode()
          {
               unchecked
               {
                    return a * 397 ^ b;
               }
          }
     }

     private struct DirectedEdge
     {
          public int a;
          public int b;

          public DirectedEdge(int a, int b)
          {
               this.a = a;
               this.b = b;
          }
     }

     private struct EdgeData
     {
          public DirectedEdge edge;
          public int count;
     }

     private struct QuantizedPoint : IEquatable<QuantizedPoint>
     {
          public long x, y, z;

          public QuantizedPoint(Vector3 p, float tolerance)
          {
               x = (long)Math.Round(p.x / tolerance);
               y = (long)Math.Round(p.y / tolerance);
               z = (long)Math.Round(p.z / tolerance);
          }

          public bool Equals(QuantizedPoint other)
          {
               return x == other.x &&
                      y == other.y &&
                      z == other.z;
          }

          public override bool Equals(object obj)
          {
               return obj is QuantizedPoint &&
                      Equals((QuantizedPoint)obj);
          }

          public override int GetHashCode()
          {
               unchecked
               {
                    int h = x.GetHashCode();
                    h = h * 397 ^ y.GetHashCode();
                    h = h * 397 ^ z.GetHashCode();
                    return h;
               }
          }
     }

     private void Generate()
     {
          if (sourceMesh == null)
          {
               EditorUtility.DisplayDialog(
                   "Missing Mesh",
                   "Select your original Mesh Asset.",
                   "OK");
               return;
          }

          if (!sourceMesh.isReadable)
          {
               Debug.LogError(
                   "Source mesh is not readable.");
               return;
          }

          float tolerance = Mathf.Max(
              0.000001f, weldTolerance);

          Vector3[] originalVertices =
              sourceMesh.vertices;

          int[] originalTriangles =
              sourceMesh.triangles;

          if (originalTriangles.Length == 0)
          {
               Debug.LogError("Mesh has no triangles.");
               return;
          }

          // STEP 1: Weld positions for topology detection.
          // The original triangle vertices are preserved.

          Dictionary<QuantizedPoint, int> lookup =
              new Dictionary<QuantizedPoint, int>();

          List<Vector3> uniqueVertices =
              new List<Vector3>();

          int[] mapped =
              new int[originalVertices.Length];

          for (int i = 0; i < originalVertices.Length; i++)
          {
               QuantizedPoint key = new QuantizedPoint(
                   originalVertices[i], tolerance);

               int id;

               if (!lookup.TryGetValue(key, out id))
               {
                    id = uniqueVertices.Count;
                    lookup.Add(key, id);
                    uniqueVertices.Add(originalVertices[i]);
               }

               mapped[i] = id;
          }

          // STEP 2: Count edges.
          Dictionary<EdgeKey, EdgeData> edges =
              new Dictionary<EdgeKey, EdgeData>();

          for (int i = 0; i < originalTriangles.Length; i += 3)
          {
               int a = mapped[originalTriangles[i]];
               int b = mapped[originalTriangles[i + 1]];
               int c = mapped[originalTriangles[i + 2]];

               AddEdge(edges, a, b);
               AddEdge(edges, b, c);
               AddEdge(edges, c, a);
          }

          // STEP 3: Extract boundary edges.
          List<DirectedEdge> boundary =
              new List<DirectedEdge>();

          foreach (var pair in edges)
          {
               if (pair.Value.count == 1)
                    boundary.Add(pair.Value.edge);
          }

          if (boundary.Count < 3)
          {
               Debug.LogError(
                   "No valid mesh boundary found.");
               return;
          }

          // STEP 4: Order boundary edges into loops.
          List<List<int>> loops =
              BuildLoops(boundary);

          if (loops.Count == 0)
          {
               Debug.LogError(
                   "Could not construct closed boundary loops.");
               return;
          }

          // Preserve all original vertices and triangles.
          List<Vector3> resultVertices =
              new List<Vector3>(originalVertices);

          List<int> resultTriangles =
              new List<int>(originalTriangles);

          // STEP 5: Extend boundary loops.
          foreach (List<int> loop in loops)
          {
               if (loop.Count < 3)
                    continue;

               Vector3 center = Vector3.zero;

               foreach (int id in loop)
                    center += uniqueVertices[id];

               center /= loop.Count;

               float signedArea = 0f;

               for (int i = 0; i < loop.Count; i++)
               {
                    Vector3 a = uniqueVertices[loop[i]];
                    Vector3 b = uniqueVertices[
                        loop[(i + 1) % loop.Count]];

                    signedArea +=
                        a.x * b.z - b.x * a.z;
               }

               float orientation =
                   signedArea >= 0f ? 1f : -1f;

               List<Vector3> previous =
                   new List<Vector3>();

               foreach (int id in loop)
                    previous.Add(uniqueVertices[id]);

               for (int ring = 1; ring <= ringCount; ring++)
               {
                    float t = ring / (float)ringCount;

                    float dropFactor =
                        Mathf.Pow(t, curvePower);

                    List<Vector3> current =
                        new List<Vector3>();

                    for (int i = 0; i < loop.Count; i++)
                    {
                         Vector3 prev = uniqueVertices[
                             loop[(i - 1 + loop.Count) % loop.Count]];

                         Vector3 next = uniqueVertices[
                             loop[(i + 1) % loop.Count]];

                         Vector3 basePos =
                             uniqueVertices[loop[i]];

                         Vector2 tangent = new Vector2(
                             next.x - prev.x,
                             next.z - prev.z);

                         if (tangent.sqrMagnitude < 0.000001f)
                         {
                              tangent = new Vector2(
                                  basePos.x - center.x,
                                  basePos.z - center.z);
                         }

                         tangent.Normalize();

                         // Outward normal in the XZ plane.
                         Vector2 outward = orientation > 0f
                             ? new Vector2(tangent.y, -tangent.x)
                             : new Vector2(-tangent.y, tangent.x);

                         Vector3 point = basePos;

                         point.x += outward.x * edgeWidth * t;
                         point.z += outward.y * edgeWidth * t;
                         point.y -= edgeDrop * dropFactor;

                         current.Add(point);
                    }

                    // Connect adjacent rings with triangles.
                    for (int i = 0; i < loop.Count; i++)
                    {
                         int next = (i + 1) % loop.Count;

                         AddTriangle(
                             resultVertices,
                             resultTriangles,
                             previous[i],
                             current[i],
                             current[next]);

                         AddTriangle(
                             resultVertices,
                             resultTriangles,
                             previous[i],
                             current[next],
                             previous[next]);
                    }

                    previous = current;
               }
          }

          // STEP 6: Create optimized mesh.
          Mesh result = new Mesh();
          result.name = sourceMesh.name + "_Optimized";
          result.indexFormat = IndexFormat.UInt32;

          result.SetVertices(resultVertices);
          result.SetTriangles(resultTriangles, 0);

          result.RecalculateNormals();
          result.RecalculateBounds();

          // STEP 7: Save as new asset.
          string path = EditorUtility.SaveFilePanelInProject(
              "Save Optimized Island",
              sourceMesh.name + "_Optimized",
              "asset",
              "Save the optimized mesh.");

          if (string.IsNullOrEmpty(path))
          {
               DestroyImmediate(result);
               return;
          }

          path = AssetDatabase.GenerateUniqueAssetPath(path);

          AssetDatabase.CreateAsset(result, path);
          AssetDatabase.SaveAssets();

          // STEP 8: Optionally assign to scene object.
          if (targetFilter != null)
          {
               Undo.RecordObject(
                   targetFilter,
                   "Assign Optimized Island Mesh");

               targetFilter.sharedMesh = result;

               EditorUtility.SetDirty(targetFilter);
          }

          Selection.activeObject = result;
          EditorGUIUtility.PingObject(result);

          Debug.Log(
              "Optimized mesh saved: " + path +
              "\nBoundary loops: " + loops.Count +
              "\nTriangles: " +
              resultTriangles.Count / 3);
     }

     private static void AddEdge(
         Dictionary<EdgeKey, EdgeData> edges,
         int a,
         int b)
     {
          if (a == b)
               return;

          EdgeKey key = new EdgeKey(a, b);

          EdgeData data;

          if (edges.TryGetValue(key, out data))
          {
               data.count++;
               edges[key] = data;
          }
          else
          {
               data = new EdgeData();
               data.edge = new DirectedEdge(a, b);
               data.count = 1;
               edges.Add(key, data);
          }
     }

     private static List<List<int>> BuildLoops(
         List<DirectedEdge> boundary)
     {
          Dictionary<int, List<int>> adjacency =
              new Dictionary<int, List<int>>();

          foreach (DirectedEdge e in boundary)
          {
               if (!adjacency.ContainsKey(e.a))
                    adjacency[e.a] = new List<int>();

               if (!adjacency.ContainsKey(e.b))
                    adjacency[e.b] = new List<int>();

               adjacency[e.a].Add(e.b);
               adjacency[e.b].Add(e.a);
          }

          HashSet<EdgeKey> visited =
              new HashSet<EdgeKey>();

          List<List<int>> loops =
              new List<List<int>>();

          foreach (DirectedEdge start in boundary)
          {
               EdgeKey startKey =
                   new EdgeKey(start.a, start.b);

               if (visited.Contains(startKey))
                    continue;

               List<int> loop = new List<int>();

               int first = start.a;
               int previous = -1;
               int current = first;

               bool closed = false;

               for (int guard = 0;
                    guard <= boundary.Count + 1;
                    guard++)
               {
                    loop.Add(current);

                    List<int> neighbors;

                    if (!adjacency.TryGetValue(
                        current, out neighbors))
                         break;

                    int next = -1;

                    foreach (int candidate in neighbors)
                    {
                         EdgeKey key =
                             new EdgeKey(current, candidate);

                         if (visited.Contains(key))
                              continue;

                         if (candidate == previous)
                              continue;

                         next = candidate;
                         break;
                    }

                    if (next == -1)
                         break;

                    visited.Add(new EdgeKey(current, next));

                    previous = current;
                    current = next;

                    if (current == first)
                    {
                         closed = true;
                         break;
                    }
               }

               if (closed && loop.Count >= 3)
                    loops.Add(loop);
          }

          return loops;
     }

     private static void AddTriangle(
         List<Vector3> vertices,
         List<int> triangles,
         Vector3 a,
         Vector3 b,
         Vector3 c)
     {
          int start = vertices.Count;

          vertices.Add(a);
          vertices.Add(b);
          vertices.Add(c);

          triangles.Add(start);
          triangles.Add(start + 1);
          triangles.Add(start + 2);
     }
}
