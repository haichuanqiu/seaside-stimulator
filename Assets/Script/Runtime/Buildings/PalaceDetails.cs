using UnityEngine;
namespace Seaside {
public class PalaceDetails:MonoBehaviour {
 public void SetInterior(bool cut,float floor){foreach(Transform child in transform){if(child.name=="Palace thatch roof")child.gameObject.SetActive(!cut);if(child.name=="Upper storey furnishings")child.gameObject.SetActive(!cut||floor>3);}}
}
}
