using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
public partial class ResortEditor {
 [Serializable] sealed class StairCurvePatch {
  public List<BezierKey> points;
 }

 string stairAiTarget, stairAiJson, stairAiStatus;

 void DrawStairCurveAi(Placed stair, ref float y) {
  if (GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("1d9a9f0fc72afe58"),button)) {
   stairAiTarget = stairAiTarget == stair.data.uid ? null : stair.data.uid;
   stairAiJson = "";
   stairAiStatus = "";
  }
  y += 40;
  if (stairAiTarget != stair.data.uid) return;

  if (GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("6ddfcd17c6ad3b22"),button)) {
   var snapshot = new StairCurvePatch { points = stair.data.bezierKeys };
   GUIUtility.systemCopyBuffer =
    global::Seaside.LocalizedText.Get("91cfb19596cde965") +
    global::Seaside.LocalizedText.Get("402c564ddea4d865") +
    global::Seaside.LocalizedText.Get("bc2017257ff92b8f") +
    global::Seaside.LocalizedText.Get("10d04cde8c364c2d") +
    global::Seaside.LocalizedText.Get("4cea57cea26c4ea6") +
    global::Seaside.LocalizedText.Get("5c86dca5999672d5") +
    global::Seaside.LocalizedText.Get("87c8123efc99e6c2") +
    JsonUtility.ToJson(snapshot,true);
   stairAiStatus = global::Seaside.LocalizedText.Get("7a699f1d4502e5bc");
  }
  y += 38;
  stairAiJson = GUI.TextArea(new Rect(0,y,185,120),stairAiJson);
  y += 126;
  if (GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("0e4928faaa292ed0"),button)) ApplyStairCurveAi(stair);
  y += 38;
  GUI.Label(new Rect(0,y,185,56),stairAiStatus,small);
  y += 58;
 }

 void ApplyStairCurveAi(Placed stair) {
  var json = stairAiJson.Trim();
  if (json.StartsWith("```") && json.EndsWith("```")) {
   int newline = json.IndexOf('\n');
   if (newline >= 0 && newline < json.Length - 3)
    json = json.Substring(newline + 1,json.Length - newline - 4);
  }

  List<BezierKey> points;
  try {
   points = JsonUtility.FromJson<StairCurvePatch>(json)?.points;
  } catch (ArgumentException) {
   points = null;
  }
  if (points == null || points.Count < 2 || points.Count > 32 ||
      points.Exists(p => p == null || !ValidStairVector(p.position) ||
       !ValidStairVector(p.inTangent) || !ValidStairVector(p.outTangent))) {
   stairAiStatus = global::Seaside.LocalizedText.Get("12d84b7dac231381");
   return;
  }

  var original = stair.data.bezierKeys;
  points[0].position = original[0].position;
  points[points.Count - 1].position = original[original.Count - 1].position;
  Remember();
  foreach (var point in points) {
   point.uid = null;
   point.binding = new BezierAnchorBinding();
  }
  points[0].uid = original[0].uid;
  points[0].binding = original[0].binding ?? new BezierAnchorBinding();
  points[points.Count - 1].uid = original[original.Count - 1].uid;
  points[points.Count - 1].binding = original[original.Count - 1].binding ?? new BezierAnchorBinding();
  stair.data.bezierKeys = points;
  bezierKey = 0;
  bezierHandle = 0;
  RebuildBezier(stair);
  stairAiStatus = global::Seaside.LocalizedText.Get("721b590ac0631dcf");
 }

 static bool ValidStairVector(Vector3 value) => value.sqrMagnitude <= 1000000f;
}
}
