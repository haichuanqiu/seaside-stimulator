using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
public sealed class BezierStairs : MonoBehaviour {
 public const string Generator = "bezierStairs";

 public static GameObject Create(List<BezierKey> keys, float width) {
  var root = new GameObject(global::Seaside.LocalizedText.Get("94cf4b8e5258eaeb"));
  root.AddComponent<BezierStairs>().Rebuild(keys, width);
  return root;
 }

 public void Rebuild(List<BezierKey> keys, float width) {
  for (int i = transform.childCount - 1; i >= 0; i--) {
   var child = transform.GetChild(i);
   child.gameObject.SetActive(false);
   if (Application.isPlaying) Destroy(child.gameObject);
   else DestroyImmediate(child.gameObject);
  }
  if (keys == null || keys.Count < 2) return;
  var material = ResortContentLibrary.Current.Visual(19).GetComponentInChildren<Renderer>(true).sharedMaterial;
  for (int segment = 0; segment < keys.Count - 1; segment++) {
   var start = keys[segment];
   var end = keys[segment + 1];
   float length = start.outTangent.magnitude
    + Vector3.Distance(start.position + start.outTangent, end.position + end.inTangent)
    + end.inTangent.magnitude;
   int count = Mathf.Clamp(Mathf.CeilToInt(length / .3f), 1, 128);
   var previous = start.position;
   for (int step = 1; step <= count; step++) {
    var next = BezierBoardwalk.Point(start, end, step / (float)count);
    var direction = Vector3.ProjectOnPlane(next - previous, Vector3.up);
    if (direction.sqrMagnitude > .000001f) {
     var tread = GameObject.CreatePrimitive(PrimitiveType.Cube);
     tread.name = global::Seaside.LocalizedText.Get("e7979cd75664699d");
     tread.transform.SetParent(transform, false);
     tread.transform.localPosition = new Vector3((previous.x + next.x) / 2, next.y - .1f, (previous.z + next.z) / 2);
     tread.transform.localRotation = Quaternion.LookRotation(direction);
     tread.transform.localScale = new Vector3(Mathf.Max(.1f, width), .2f, direction.magnitude + .06f);
     tread.GetComponent<Renderer>().sharedMaterial = material;
    }
    previous = next;
   }
  }
 }
}
}
