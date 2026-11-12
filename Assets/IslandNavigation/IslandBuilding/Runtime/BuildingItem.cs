using UnityEngine;

namespace CoralBay.Building {
 public sealed class BuildingItem : MonoBehaviour {
  public string id;
  public string kind;
  public bool initiallyInLayout;
  // Logical ownership remains independent from the scene Transform hierarchy.
  public string ownerId;
  public BuildingLevel level = BuildingLevel.Floor;
  [Tooltip("Whether this item may be placed on a water surface.")]
  public bool canPlaceOnWater;
  [HideInInspector] public string waterSurfaceId;
 }
 public enum BuildingLevel { Outdoor, Floor, Roof }
}
