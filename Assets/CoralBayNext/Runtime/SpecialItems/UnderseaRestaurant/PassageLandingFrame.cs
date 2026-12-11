using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // The origin is the upper stair landing. Only the cross-passage axis stretches.
    public sealed class PassageLandingFrame : MonoBehaviour, IBuildingItemViewPart
    {
        public Transform leftRail, rightRail;
        public Vector3 authoredScale = Vector3.one;

        public void ApplyItem(ItemNode item) => Fit();
        void OnEnable() => Fit();
        void LateUpdate() => Fit();

        void Fit()
        {
            if (!leftRail || !rightRail) return;
            var scale = transform.parent.lossyScale;
            var deck = new Vector3(1, authoredScale.y / scale.y, authoredScale.z / scale.z);
            if (transform.localScale != deck) transform.localScale = deck;
            var rail = new Vector3(authoredScale.x / scale.x, 1, 1);
            if (leftRail.localScale != rail) leftRail.localScale = rail;
            if (rightRail.localScale != rail) rightRail.localScale = rail;
        }

        // Resolve the same fixed overhang in a document snapshot without a live view.
        internal Vector3 ScaledSocketPoint(Vector3 authoredPoint, Vector3 scale,Transform prefab)
        {
            var pivot = prefab.InverseTransformPoint(transform.position);
            var offset = authoredPoint - pivot;
            return Vector3.Scale(pivot, scale) + new Vector3(offset.x * scale.x, offset.y, offset.z);
        }
    }
}
