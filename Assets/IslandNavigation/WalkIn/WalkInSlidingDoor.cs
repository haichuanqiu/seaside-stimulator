using System;
using UnityEngine;

namespace CoralBay.WalkIn {
 [RequireComponent(typeof(BoxCollider))]
 public sealed class WalkInSlidingDoor : MonoBehaviour {
  public Transform[] panels = new Transform[4];
  public float panelWidth;
  public float height = 2.4f;
  public event Action<WalkInSlidingDoor, bool> OpenChanged;
  public bool IsOpen { get; private set; }

  readonly Vector3[] closedPositions = new Vector3[4];
  WalkInPlayer visitor;
  float progress;

  void Awake() {
   for (int i = 0; i < panels.Length && i < closedPositions.Length; i++) {
    if (panels[i]) closedPositions[i] = panels[i].localPosition;
   }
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
   bool nearby = false;
   if (visitor && visitor.IsActive) {
    var local = transform.InverseTransformPoint(visitor.transform.position + Vector3.up * .9f);
    nearby = Mathf.Abs(local.x) < 2 * panelWidth + (IsOpen ? 1.1f : .65f)
     && Mathf.Abs(local.y) < height / 2 + .6f
     && Mathf.Abs(local.z) < (IsOpen ? 2.5f : 1.9f);
   }
   if (nearby != IsOpen) { IsOpen = nearby; OpenChanged?.Invoke(this, IsOpen); }
   progress = Mathf.MoveTowards(progress, IsOpen ? 1 : 0, 1.4f * Time.deltaTime);
   for (int i = 0; i < panels.Length && i < closedPositions.Length; i++) {
    if (!panels[i]) continue;
    var position = closedPositions[i];
    position.x = Mathf.Lerp(position.x, (i < 2 ? -2.5f : 2.5f) * panelWidth, progress);
    panels[i].localPosition = position;
   }
  }
 }
}
