using UnityEngine;
namespace CoralBayNext.Presentation
{
    // The box's local Z is the cutting direction; X/Y define the opening.
    public sealed class RuntimeNegativeSpace : MonoBehaviour
    {
        public BoxCollider volume;
        public bool floorOpening;
        [Tooltip("Continue this floor opening through intersecting decks of the same house.")]
        public bool cutSupportingDeck;
        internal RuntimeCutSurface target;
        public RuntimeCutSurface Target => target;
        internal Matrix4x4 previousMatrix;
        internal Vector3 previousSize, previousCenter;
        internal bool initialized;
        public void RefreshTarget() { initialized=false; }
        internal bool Changed => !initialized || previousMatrix!=volume.transform.localToWorldMatrix || previousSize!=volume.size || previousCenter!=volume.center;
        internal void Remember() { previousMatrix=volume.transform.localToWorldMatrix;previousSize=volume.size;previousCenter=volume.center;initialized=true; }
    }
}
