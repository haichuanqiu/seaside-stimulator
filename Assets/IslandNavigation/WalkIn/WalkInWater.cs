using UnityEngine;

namespace CoralBay.WalkIn {
 public sealed class WalkInWater : MonoBehaviour {
  public float depth = 2.4f;
  public bool Contains(Vector3 point, out float level) {
   var local = transform.InverseTransformPoint(point);
   level = transform.position.y;
   float below = level - point.y;
   return Mathf.Abs(local.x) < .5f && Mathf.Abs(local.z) < .5f && below > 0 && below < depth;
  }
  public static float SeaHeight(Vector3 world, float time) {
   var p = new Vector2(world.x, world.z);
   return -.05f + Wave(p, new Vector2(1, .32f), 12, .045f, 1.05f, time)
    + Wave(p, new Vector2(-.28f, 1), 7, .025f, 1.55f, time)
    + Wave(p, new Vector2(.72f, -.69f), 3.4f, .012f, 2.15f, time);
  }
  static float Wave(Vector2 p, Vector2 direction, float length, float amplitude, float speed, float time) {
   return Mathf.Sin(Vector2.Dot(p, direction.normalized) * (Mathf.PI * 2 / length) + time * speed) * amplitude;
  }
  public static Vector3 SeaNormal(Vector3 p, float time) {
   const float e = .16f;
   return new Vector3(SeaHeight(p + Vector3.left * e, time) - SeaHeight(p + Vector3.right * e, time), 2 * e,
    SeaHeight(p + Vector3.back * e, time) - SeaHeight(p + Vector3.forward * e, time)).normalized;
  }
 }
}
