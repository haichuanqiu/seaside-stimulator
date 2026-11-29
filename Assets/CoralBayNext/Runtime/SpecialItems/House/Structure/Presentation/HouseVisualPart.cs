using UnityEngine;

namespace CoralBayNext.Presentation
{
    public enum HouseVisualPartKind { Storey, Roof, Wall, Support, Floor, Ceiling }

    // Authored on model geometry; editor visibility never changes saved building data.
    public sealed class HouseVisualPart : MonoBehaviour
    {
        public HouseVisualPartKind kind;
        public int floorIndex;
        // Ceiling slabs use the next visibility level so a floor cutaway opens the room.
        public int OwningFloorIndex => kind == HouseVisualPartKind.Ceiling ? floorIndex - 1 : floorIndex;
        [Tooltip("Outward wall normal in this object's local coordinates.")]
        public Vector3 outwardNormal=Vector3.forward;
    }
}
