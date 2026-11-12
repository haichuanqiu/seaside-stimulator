using UnityEngine;

namespace CoralBay.Building {
 // A fixed part follows its house without making its structural contents editable.
 public sealed class BuildingHousePart : MonoBehaviour {
  public BuildingLevel level = BuildingLevel.Outdoor;
 }
}
