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
  if (GUI.Button(new Rect(0,y,185,32),"AI 编辑控制点",button)) {
   stairAiTarget = stairAiTarget == stair.data.uid ? null : stair.data.uid;
   stairAiJson = "";
   stairAiStatus = "";
  }
  y += 40;
  if (stairAiTarget != stair.data.uid) return;

  if (GUI.Button(new Rect(0,y,185,32),"复制 AI 提示词",button)) {
   var snapshot = new StairCurvePatch { points = stair.data.bezierKeys };
   GUIUtility.systemCopyBuffer =
    "请按我的要求修改这段贝塞尔楼梯，只返回 JSON。坐标为楼梯局部坐标，单位米，Y 向上。" +
    "保留起点和终点的位置，可调整入柄和出柄，也可插入中间点。控制柄是相对各点的偏移。" +
    "普通踏步段以 30°–35° 为目标，尽量保持在 25°–40°。角度 = atan2(高度变化绝对值, XZ 平面移动距离)，换算成度。" +
    "每段贝塞尔曲线至少均匀采样 20 次，逐对检查坡度，尤其是控制柄附近。沿起点到终点的高度应单调变化，避免倒坡和接近垂直的段落。" +
    "只有明确需要休息平台时才允许短水平段。没有指定绕行路线时，优先缩短路径，避免用长而平缓的绕行消耗空间。" +
    "如果固定两端和指定路线无法满足范围，保留两端并尽量减小超出幅度。" +
    "仅使用 points、position、inTangent、outTangent 字段，每个向量包含 x、y、z。\n" +
    JsonUtility.ToJson(snapshot,true);
   stairAiStatus = "提示词已复制，发给 AI 后粘贴返回的 JSON。";
  }
  y += 38;
  stairAiJson = GUI.TextArea(new Rect(0,y,185,120),stairAiJson);
  y += 126;
  if (GUI.Button(new Rect(0,y,185,32),"应用控制点",button)) ApplyStairCurveAi(stair);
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
   stairAiStatus = "请输入包含 2–32 个有效控制点的 JSON。";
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
  stairAiStatus = "已应用，楼梯两端的位置已保留。";
 }

 static bool ValidStairVector(Vector3 value) => value.sqrMagnitude <= 1000000f;
}
}
