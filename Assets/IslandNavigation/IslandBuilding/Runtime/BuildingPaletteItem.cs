using UnityEngine;
using UnityEngine.EventSystems;

namespace CoralBay.Building {
 public sealed class BuildingPaletteItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler {
  public BuildingEditor editor;
  public string kind;
  public void OnBeginDrag(PointerEventData eventData) { if (editor) editor.BeginPlacement(kind, true); }
  public void OnDrag(PointerEventData eventData) { if (editor) editor.UpdatePlacement(eventData.position); }
  public void OnEndDrag(PointerEventData eventData) { if (editor) editor.FinishDrag(eventData.position); }
  public void Click() { if (editor) editor.BeginPlacement(kind, false); }
 }
}
