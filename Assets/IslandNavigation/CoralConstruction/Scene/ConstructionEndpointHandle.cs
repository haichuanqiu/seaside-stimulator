using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CoralConstruction.Scene {
 // Put a collider and this component on a path endpoint handle.
 public sealed class ConstructionEndpointHandle : MonoBehaviour {
  [SerializeField] bool isStart;
  Action<bool> clicked;
  public void Bind(Action<bool> action){clicked=action;}
  void OnMouseUpAsButton(){if(EventSystem.current && EventSystem.current.IsPointerOverGameObject())return;clicked?.Invoke(isStart);}
 }
}
