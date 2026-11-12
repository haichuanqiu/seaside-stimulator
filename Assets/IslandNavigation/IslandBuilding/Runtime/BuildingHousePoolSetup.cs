using UnityEngine;
namespace CoralBay.Building {
 // Default for migrating copies of houses made before pools became editable items.
 public sealed class BuildingHousePoolSetup : MonoBehaviour {
  public GameObject poolPrefab;
  public Vector3 localPosition;
  public Vector3 localEulerAngles;
 }
}
