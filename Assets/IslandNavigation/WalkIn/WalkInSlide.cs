using System;
using UnityEngine;

namespace CoralBay.WalkIn {
 public sealed class WalkInSlide : WalkInInteractable {
  public Transform[] points;
  public event Action<WalkInPlayer> RideStarted;
  public event Action<WalkInPlayer> RideCompleted;

  public override bool TryInteract(WalkInPlayer player) {
   if (!player || points == null || points.Length < 2 || !player.BeginSlide(this)) return false;
   RideStarted?.Invoke(player);
   return true;
  }
  public Vector3 Point(int index) => points[Mathf.Clamp(index, 0, points.Length - 1)].position;
  public Vector3 PointAt(float t) {
   float scaled = Mathf.Clamp01(t) * (PointCount - 1);
   int index = Mathf.Min(PointCount - 2, Mathf.FloorToInt(scaled));
   return Vector3.Lerp(Point(index), Point(index + 1), scaled - index);
  }
  public Vector3 Tangent(float t) {
   float a = Mathf.Max(0, t - .001f), b = Mathf.Min(1, t + .001f);
   return (PointAt(b) - PointAt(a)) / Mathf.Max(.00001f, b - a);
  }
  public int PointCount => points == null ? 0 : points.Length;
  internal void Complete(WalkInPlayer player) { RideCompleted?.Invoke(player); }
 }
}
