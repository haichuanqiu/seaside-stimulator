using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
public partial class ResortEditor {
 Vector3? stairStart, stairHover;
 bool CrossFloorStairTool => preview && tool >= 0 && !pendingStairCopy
  && ItemSystem.Preset(tool).item?.generator == BezierStairs.Generator
  && TryStairFloors(out _, out _, out _);
 bool pendingStairCopy => housePlacementData != null || pendingHouseCopy != null;

 bool TryStairFloors(out Placed house, out int source, out int destination) {
  house = CurrentHouse();
  source = activeLevel;
  destination = source + 1;
  if (!room || house == null || !IsBuilding(house.data)) return false;
  var floors = ActualLayers(house.data);
  if (source < 0 || source >= floors.Count || floors.Count < 2) return false;
  if (destination >= floors.Count) destination = source - 1;
  return true;
 }

 void ProcessCrossFloorStair(Vector2 pointer, bool clicked) {
  preview.SetActive(false);
  stairHover = null;
  TryStairFloors(out var house, out int source, out int destination);
  var floors = ActualLayers(house.data);
  var floor = floors[stairStart.HasValue ? destination : source];
  message = (source + 1) + "F → " + (destination + 1) + global::Seaside.LocalizedText.Get("69cee606204efeae")
   + (stairStart.HasValue ? global::Seaside.LocalizedText.Get("7079ac58ae56f019") : global::Seaside.LocalizedText.Get("5491701e1c3a8cfd")) + global::Seaside.LocalizedText.Get("de75dc60db98531d");
  var frame = house.go.transform;
  var plane = new Plane(frame.up, frame.TransformPoint(Vector3.up * floor.height));
  var ray = cam.ScreenPointToRay(pointer);
  if (OverUI(pointer) || !plane.Raycast(ray, out float distance)) return;
  var local = frame.InverseTransformPoint(ray.GetPoint(distance));
  if (snap) {
   local.x = Mathf.Round(local.x * 2) / 2;
   local.z = Mathf.Round(local.z * 2) / 2;
  }
  stairHover = frame.TransformPoint(local);
  if (!clicked) return;
  if (!stairStart.HasValue) {
   stairStart = stairHover;
   stairHover = null;
   return;
  }

  var first = stairStart.Value;
  var last = stairHover.Value;
  var span = last - first;
  if (Vector3.ProjectOnPlane(span, Vector3.up).sqrMagnitude < .25f) {
   message = global::Seaside.LocalizedText.Get("13fc7a8efebaa25a");
   return;
  }
  var item = ResortContentLibrary.Current.DefaultItem(tool);
  item.owner = house.data.uid;
  item.storey = floors[source].id;
  item.bezierKeys = new List<BezierKey> {
   new BezierKey(Vector3.zero, span / 3),
   new BezierKey(span, span / 3)
  };
  Remember();
  Add(tool, first, 0, 1, saved: item);
  FinishPlacement(objects[objects.Count - 1]);
 }

 void DrawCrossFloorStair() {
  if (!CrossFloorStairTool) return;
  TryStairFloors(out var house, out int source, out int destination);
  var floor = ActualLayers(house.data)[destination];
  var tint = new Color(.3f, .85f, 1, .55f);
  var frame = house.go.transform;
  foreach (var block in house.data.blocks) {
   if (block.storey != floor.id) continue;
   var turn = Quaternion.Euler(0, block.rotation, 0);
   var center = new Vector3(block.origin.x, floor.height, block.origin.z);
   var x = turn * Vector3.right * block.size.x / 2;
   var z = turn * Vector3.forward * block.size.z / 2;
   var a = frame.TransformPoint(center - x - z);
   var b = frame.TransformPoint(center + x - z);
   var c = frame.TransformPoint(center + x + z);
   var d = frame.TransformPoint(center - x + z);
   DrawBezierScreenLine(a, b, tint);
   DrawBezierScreenLine(b, c, tint);
   DrawBezierScreenLine(c, d, tint);
   DrawBezierScreenLine(d, a, tint);
  }
  if (stairStart.HasValue)
   DrawBezierDot(stairStart.Value, Color.yellow, 7, (source + 1) + global::Seaside.LocalizedText.Get("76497238a93621f1"));
  if (!stairHover.HasValue) return;
  var end = stairHover.Value;
  DrawBezierDot(end, Color.cyan, 7, stairStart.HasValue ? (destination + 1) + global::Seaside.LocalizedText.Get("6a77395c64cc395a") : (source + 1) + global::Seaside.LocalizedText.Get("76497238a93621f1"));
  if (!stairStart.HasValue) return;
  var start = stairStart.Value;
  var span = end - start;
  var side = Vector3.Cross(Vector3.up, span).normalized * ItemSystem.Preset(tool).item.pathWidth / 2;
  var steps = Mathf.Clamp(Mathf.CeilToInt(span.magnitude / .3f), 1, 128);
  var previous = start;
  for (int i = 1; i <= steps; i++) {
   var next = Vector3.Lerp(start, end, i / (float)steps);
   var riser = new Vector3(previous.x, next.y, previous.z);
   DrawBezierScreenLine(previous - side, riser - side, tint);
   DrawBezierScreenLine(previous + side, riser + side, tint);
   DrawBezierScreenLine(riser - side, next - side, tint);
   DrawBezierScreenLine(riser + side, next + side, tint);
   DrawBezierScreenLine(next - side, next + side, tint);
   previous = next;
  }
 }
}
}
