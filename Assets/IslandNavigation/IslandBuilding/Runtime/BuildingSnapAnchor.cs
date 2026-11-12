using UnityEngine;

namespace CoralBay.Building {
 // A scene-authored target. Its item ID is the persistent connection key.
 public sealed class BuildingSnapAnchor : MonoBehaviour {
  public Transform point;
  public Vector3 Position => point ? point.position : transform.position;
  public BuildingItem Item => GetComponent<BuildingItem>();
 }
}
