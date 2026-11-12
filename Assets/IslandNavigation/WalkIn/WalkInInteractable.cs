using UnityEngine;

namespace CoralBay.WalkIn {
 public abstract class WalkInInteractable : MonoBehaviour {
  public abstract bool TryInteract(WalkInPlayer player);
 }
}
