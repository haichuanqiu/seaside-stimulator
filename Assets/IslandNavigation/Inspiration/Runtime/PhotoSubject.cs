using UnityEngine;
namespace CoralBay.Inspiration {
 public enum PhotoSubjectType { House }
 // One component identifies one distinct subject; children may provide its colliders.
 public sealed class PhotoSubject : MonoBehaviour { public PhotoSubjectType type=PhotoSubjectType.House; }
}
