using UnityEngine;
namespace Seaside {
public class PalaceDetails:MonoBehaviour {
 public Transform[] roofs;
 public Transform upperStoreyFurnishings;
 public void SetInterior(bool cut,float floor){if(roofs!=null)foreach(var roof in roofs)if(roof)roof.gameObject.SetActive(!cut);if(upperStoreyFurnishings)upperStoreyFurnishings.gameObject.SetActive(!cut||floor>3);}
}
}
