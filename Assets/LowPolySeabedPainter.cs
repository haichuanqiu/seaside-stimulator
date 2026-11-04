
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System.Collections.Generic;

public class LowPolySeabedPainter : EditorWindow
{
     private MeshFilter target;

     [Header("Water Level")]
     private float waterLevel = 0f;

     [Header("Depth")]
     private float shallowDepth = 0.5f;
     private float middleDepth = 3f;
     private float deepDepth = 9f;

     [Header("Colors")]
     private Color sandColor =
         new Color(0.92f, 0.82f, 0.64f);

     private Color shallowColor =
         new Color(0.46f, 0.85f, 0.75f);

     private Color middleColor =
         new Color(0.09f, 0.55f, 0.59f);

     private Color deepColor =
         new Color(0.025f, 0.32f, 0.44f);

     [Header("Low Poly Variation")]
     private float colorVariation = 0.07f;
     private int randomSeed = 42;

     [MenuItem("Tools/Low Poly/Paint Seabed")]
     public static void Open()
     {
          GetWindow<LowPolySeabedPainter>(
              "Seabed Painter");
     }

     private void OnGUI()
     {
          EditorGUILayout.LabelField(
              "Low Poly Seabed Painter",
              EditorStyles.boldLabel);

          EditorGUILayout.Space();

          target = (MeshFilter)EditorGUILayout.ObjectField(
              "Seabed Mesh Filter",
              target,
              typeof(MeshFilter),
              true);

          waterLevel = EditorGUILayout.FloatField(
              "Water Surface Y",
              waterLevel);

          EditorGUILayout.Space();

          EditorGUILayout.LabelField(
              "Depth Color Settings",
              EditorStyles.boldLabel);

          shallowDepth = EditorGUILayout.FloatField(
              "Shallow Depth",
              shallowDepth);

          middleDepth = EditorGUILayout.FloatField(
              "Middle Depth",
              middleDepth);

          deepDepth = EditorGUILayout.FloatField(
              "Deep Depth",
              deepDepth);

          EditorGUILayout.Space();

          sandColor = EditorGUILayout.ColorField(
              "Sand Color", sandColor);

          shallowColor = EditorGUILayout.ColorField(
              "Shallow Color", shallowColor);

          middleColor = EditorGUILayout.ColorField(
              "Middle Color", middleColor);

          deepColor = EditorGUILayout.ColorField(
              "Deep Color", deepColor);

          EditorGUILayout.Space();

          colorVariation = EditorGUILayout.Slider(
              "Triangle Color Variation",
              colorVariation, 0f, 0.25f);

          randomSeed = EditorGUILayout.IntField(
              "Random Seed", randomSeed);

          EditorGUILayout.HelpBox(
              "Creates a new mesh asset with vertex colors. " +
              "Does not change mesh geometry. " +
              "Uses each triangle's average world height " +
              "for flat Low Poly coloring.",
              MessageType.Info);

          if (GUILayout.Button(
              "Generate Colored Seabed",
              GUILayout.Height(36)))
          {
               Generate();
          }
     }

     private void Generate()
     {
          if (target == null || target.sharedMesh == null)
          {
               EditorUtility.DisplayDialog(
                   "Error",
                   "Select a valid Seabed Mesh Filter.",
                   "OK");
               return;
          }

          if (!(shallowDepth >= 0f &&
                middleDepth > shallowDepth &&
                deepDepth > middleDepth))
          {
               EditorUtility.DisplayDialog(
                   "Invalid Depths",
                   "Depths must satisfy: " +
                   "0 <= Shallow < Middle < Deep.",
                   "OK");
               return;
          }

          Mesh source = target.sharedMesh;

          if (!source.isReadable)
          {
               Debug.LogError("Mesh is not readable.");
               return;
          }

          Mesh mesh = Instantiate(source);
          mesh.name = source.name + "_Colored";

          Vector3[] vertices = mesh.vertices;
          int[] triangles = mesh.triangles;

          Color[] colors = new Color[vertices.Length];

          // Start with existing vertex colors,
          // so unused vertices retain their data.
          Color[] oldColors = mesh.colors;

          for (int i = 0; i < colors.Length; i++)
          {
               colors[i] = oldColors.Length == colors.Length
                   ? oldColors[i]
                   : Color.white;
          }

          System.Random random =
              new System.Random(randomSeed);

          // The original generator uses independent
          // vertices per triangle. This preserves
          // flat-colored Low Poly faces.

          for (int i = 0; i < triangles.Length; i += 3)
          {
               int ia = triangles[i];
               int ib = triangles[i + 1];
               int ic = triangles[i + 2];

               Vector3 a = target.transform.TransformPoint(
                   vertices[ia]);

               Vector3 b = target.transform.TransformPoint(
                   vertices[ib]);

               Vector3 c = target.transform.TransformPoint(
                   vertices[ic]);

               float averageY =
                   (a.y + b.y + c.y) / 3f;

               float depth = waterLevel - averageY;

               Color baseColor = EvaluateColor(depth);

               float variation =
                   ((float)random.NextDouble() * 2f - 1f)
                   * colorVariation;

               Color finalColor = new Color(
                   Mathf.Clamp01(baseColor.r * (1f + variation)),
                   Mathf.Clamp01(baseColor.g * (1f + variation)),
                   Mathf.Clamp01(baseColor.b * (1f + variation)),
                   1f
               );

               colors[ia] = finalColor;
               colors[ib] = finalColor;
               colors[ic] = finalColor;
          }

          mesh.colors = colors;

          string path = EditorUtility.SaveFilePanelInProject(
              "Save Colored Seabed",
              mesh.name,
              "asset",
              "Choose where to save the colored mesh.");

          if (string.IsNullOrEmpty(path))
          {
               DestroyImmediate(mesh);
               return;
          }

          path = AssetDatabase.GenerateUniqueAssetPath(path);

          AssetDatabase.CreateAsset(mesh, path);
          AssetDatabase.SaveAssets();

          Undo.RecordObject(
              target,
              "Assign Colored Seabed");

          target.sharedMesh = mesh;

          EditorUtility.SetDirty(target);

          Selection.activeGameObject = target.gameObject;

          Debug.Log(
              "Colored seabed saved successfully: " + path);
     }

     private Color EvaluateColor(float depth)
     {
          if (depth <= 0f)
               return sandColor;

          if (depth < shallowDepth)
          {
               float t = Mathf.SmoothStep(
                   0f, 1f,
                   depth / Mathf.Max(0.001f, shallowDepth));

               return Color.Lerp(
                   sandColor, shallowColor, t);
          }

          if (depth < middleDepth)
          {
               float t = Mathf.SmoothStep(
                   0f, 1f,
                   (depth - shallowDepth) /
                   (middleDepth - shallowDepth));

               return Color.Lerp(
                   shallowColor, middleColor, t);
          }

          float deepT = Mathf.SmoothStep(
              0f, 1f,
              Mathf.Clamp01(
                  (depth - middleDepth) /
                  (deepDepth - middleDepth)));

          return Color.Lerp(
              middleColor, deepColor, deepT);
     }
}
