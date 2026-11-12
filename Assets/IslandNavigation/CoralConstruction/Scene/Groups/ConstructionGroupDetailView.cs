using UnityEngine;

namespace CoralConstruction.Scene {
 // A scene-authored UI implements this for the view IDs returned by group behaviors.
 public abstract class ConstructionGroupDetailView : MonoBehaviour {
  public abstract string ViewId { get; }
  public abstract void Show(ConstructionGroupDisplay display);
  public virtual void Hide()=>gameObject.SetActive(false);
 }
}
