using UnityEngine;

namespace CoralBay.Building {
 public sealed class BuildingWaterCatalog : MonoBehaviour {
  public GameObject panel;
  public void Open(){if(panel)panel.SetActive(true);}
  public void Close(){if(panel)panel.SetActive(false);}
 }
}
