using UnityEngine;

namespace CoralBayNext.Presentation
{
    public enum HouseVisualPartKind { Storey, Roof, Wall, Support, Floor }

    // Authored on model geometry; editor visibility never changes saved building data.
    public sealed class HouseVisualPart : MonoBehaviour
    {
        public HouseVisualPartKind kind;
        public int floorIndex;
        [Tooltip("Outward wall normal in this object's local coordinates.")]
        public Vector3 outwardNormal=Vector3.forward;
    }
}
