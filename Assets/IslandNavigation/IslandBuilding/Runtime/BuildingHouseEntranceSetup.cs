using UnityEngine;

namespace CoralBay.Building {
 // Declarative default placement for new houses; the entrance remains a separate editable item.
 public sealed class BuildingHouseEntranceSetup : MonoBehaviour {
  public GameObject entrancePrefab;
  public Vector3 localPosition;
  public Vector3 localEulerAngles;
 }
}
