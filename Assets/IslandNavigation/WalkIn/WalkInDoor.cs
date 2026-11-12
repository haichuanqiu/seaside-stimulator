using System;
using UnityEngine;

namespace CoralBay.WalkIn {
 [RequireComponent(typeof(BoxCollider))]
 public sealed class WalkInDoor : MonoBehaviour {
  public Transform hinge;
  public float width = 1.3f;
  public float height = 2.4f;
  public event Action<WalkInDoor, bool> OpenChanged;
  public bool IsOpen { get; private set; }

  WalkInPlayer visitor;
  float angle;
  int openSide = 1;
  Quaternion closedRotation;

  void Awake() {
   if (hinge) closedRotation = hinge.localRotation;
  }

  public void SetVisitor(WalkInPlayer player) { visitor = player; }
  public void ClearVisitor(WalkInPlayer player) { if (visitor == player) visitor = null; }

  void OnTriggerEnter(Collider other) { Track(other); }
  void OnTriggerStay(Collider other) { Track(other); }
  void OnTriggerExit(Collider other) {
   var player = other.GetComponentInParent<WalkInPlayer>();
   if (player) ClearVisitor(player);
  }
  void Track(Collider other) {
   var player = other.GetComponentInParent<WalkInPlayer>();
   if (player && player.IsActive) SetVisitor(player);
  }

  void LateUpdate() {
   if (!hinge) return;
   bool nearby = false;
   Vector3 local = Vector3.zero;
   if (visitor && visitor.IsActive) {
    local = transform.InverseTransformPoint(visitor.transform.position + Vector3.up * .9f);
    nearby = Mathf.Abs(local.x) < width / 2 + (IsOpen ? 1.1f : .65f)
     && Mathf.Abs(local.y) < height / 2 + .6f
     && Mathf.Abs(local.z) < (IsOpen ? 2.5f : 1.9f);
   }
   if (nearby && !IsOpen) openSide = local.z >= 0 ? 1 : -1;
   if (nearby != IsOpen) { IsOpen = nearby; OpenChanged?.Invoke(this, IsOpen); }
   angle = Mathf.MoveTowards(angle, IsOpen ? openSide * 100 : 0, 150 * Time.deltaTime);
   hinge.localRotation = closedRotation * Quaternion.Euler(0, angle, 0);
  }
 }
}
