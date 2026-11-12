using UnityEngine;

namespace CoralBay.Building {
 // Project a world-space footprint into the game view, independently of the Canvas.
 public sealed class BuildingPositionHandles : MonoBehaviour {
  Camera view;
  BuildingItem target;
  readonly Vector2[] screen = new Vector2[5];
  bool visible;
  Texture2D circle;
  Quaternion axes;
  Bounds bounds;
  int active = -1;
  public bool IsMoving => active == 0;
  Plane dragPlane;
  Vector3 startHit, startPosition, startScale, fixedCorner;
  Bounds startBounds;
  Quaternion startAxes;

  public void Refresh(Camera camera, BuildingItem item) {
   view = camera; target = item;
   visible = camera && item && item.gameObject.activeInHierarchy && CalculateBounds(item, out bounds, out axes);
   if (!visible) return;
   for (int i = 0; i < 5; i++) {
    var projected = camera.WorldToScreenPoint(WorldPoint(i, bounds, axes));
    if (projected.z <= 0) { visible = false; return; }
    screen[i] = projected;
   }
  }
  void OnGUI() {
   if (!visible || Event.current.type != EventType.Repaint || !target || !view) return;
   if (!circle) {
    const int size = 32;
    circle = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Building handle circle", hideFlags = HideFlags.HideAndDontSave };
    var pixels = new Color[size * size];
    for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) {
     float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size * .5f);
     pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(size * .5f - distance));
    }
    circle.SetPixels(pixels); circle.Apply();
   }
   int[] order = { 1, 2, 4, 3 }; var previous = GUI.color; var matrix = GUI.matrix;
   GUI.color = new Color(.3f, 1, .8f);
   for (int i = 0; i < 4; i++) {
    Vector2 a = GuiPoint(screen[order[i]]), b = GuiPoint(screen[order[(i + 1) % 4]]), delta = b - a;
    GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(a.x, a.y, 0), Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
    GUI.DrawTexture(new Rect(0, -1, delta.magnitude, 2), Texture2D.whiteTexture);
   }
   GUI.matrix = matrix;
   for (int i = 0; i < 5; i++) {
    var p = GuiPoint(screen[i]); float radius = i == 0 ? 11 : 9;
    GUI.color = new Color(.04f, .09f, .1f, .95f); GUI.DrawTexture(new Rect(p.x-radius-2, p.y-radius-2, (radius+2)*2, (radius+2)*2), circle);
    GUI.color = i == active ? Color.white : i == 0 ? new Color(1,.75f,.2f) : new Color(.3f,1,.8f);
    GUI.DrawTexture(new Rect(p.x-radius, p.y-radius, radius*2, radius*2), circle);
   }
   GUI.color = previous;
  }
  static Vector2 GuiPoint(Vector2 point) => new Vector2(point.x, Screen.height - point.y);
  void OnDestroy() { if (circle) Destroy(circle); }
  static bool CalculateBounds(BuildingItem item, out Bounds result, out Quaternion rotation) {
   rotation = Quaternion.Euler(0, item.transform.eulerAngles.y, 0); var inverse = Quaternion.Inverse(rotation);
   result = new Bounds(); bool found = false;
   foreach (var renderer in item.GetComponentsInChildren<Renderer>()) {
    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
    var filter = renderer.GetComponent<MeshFilter>(); bool mesh = filter && filter.sharedMesh;
    var box = mesh ? filter.sharedMesh.bounds : renderer.bounds;
    for (int i = 0; i < 8; i++) {
     var p = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
     if (mesh) p = renderer.transform.TransformPoint(p);
     p = inverse * p;
     if (!found) { result = new Bounds(p, Vector3.zero); found = true; } else result.Encapsulate(p);
    }
   }
   if (!found) return false;
   var center = result.center; center.y = item.transform.position.y + .08f; result.center = center;
   var size = result.size; size.x = Mathf.Max(.1f, size.x); size.z = Mathf.Max(.1f, size.z); size.y = 0; result.size = size;
   return true;
  }
  static Vector3 WorldPoint(int index, Bounds box, Quaternion rotation) {
   if (index == 0) return rotation * box.center;
   int corner = index - 1;
   return rotation * new Vector3((corner & 1) == 0 ? box.min.x : box.max.x, box.center.y, (corner & 2) == 0 ? box.min.z : box.max.z);
  }
  public bool Begin(Vector2 pointer) {
   if (!view || !target || !visible) return false;
   int chosen = -1; float closest = 24f;
   for (int i = 0; i < 5; i++) { float distance = Vector2.Distance(pointer, screen[i]); if (distance < closest) { closest = distance; chosen = i; } }
   if (chosen < 0) return false;
   dragPlane = new Plane(Vector3.up, WorldPoint(0, bounds, axes));
   var ray = view.ScreenPointToRay(pointer); if (!dragPlane.Raycast(ray, out float distanceToPlane)) return false;
   active = chosen; startHit = ray.GetPoint(distanceToPlane); startPosition = target.transform.position; startScale = target.transform.localScale;
   startBounds = bounds; startAxes = axes;
   if (active > 0) fixedCorner = WorldPoint(((active - 1) ^ 3) + 1, bounds, axes);
   return true;
  }
  public bool Drag(Vector2 pointer) {
   if (active < 0 || !target || !view) return false;
   var ray = view.ScreenPointToRay(pointer); if (!dragPlane.Raycast(ray, out float distance)) return false;
   var delta = ray.GetPoint(distance) - startHit;
   if (active == 0) target.transform.position = startPosition + delta;
   else {
    var localDelta = Quaternion.Inverse(startAxes) * delta; int corner = active - 1;
    float sx = (corner & 1) == 0 ? -1 : 1, sz = (corner & 2) == 0 ? -1 : 1;
    float rx = Mathf.Clamp(1 + sx * localDelta.x / startBounds.size.x, .2f, 4f);
    float rz = Mathf.Clamp(1 + sz * localDelta.z / startBounds.size.z, .2f, 4f);
    var offset = Quaternion.Inverse(startAxes) * (startPosition - fixedCorner);
    target.transform.position = fixedCorner + startAxes * new Vector3(offset.x * rx, offset.y, offset.z * rz);
    target.transform.localScale = Vector3.Scale(startScale, new Vector3(rx, 1, rz));
   }
   return (target.transform.position - startPosition).sqrMagnitude > .000001f || (target.transform.localScale - startScale).sqrMagnitude > .000001f;
  }
  public void End() { active = -1; }
  public void Cancel() { if (active >= 0 && target) { target.transform.position = startPosition; target.transform.localScale = startScale; } active = -1; }
 }
}
