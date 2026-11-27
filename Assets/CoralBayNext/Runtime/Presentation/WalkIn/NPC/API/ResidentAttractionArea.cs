using UnityEngine;

namespace CoralBayNext.Presentation
{
    public class ResidentAttractionArea : MonoBehaviour
    {
        [Tooltip("Horizontal radius in world metres; height is ignored."), Min(0)] public float radius = 12f;
        [Tooltip("In overlapping areas higher priority wins. Equal priorities use the nearest centre.")]
        public int priority;
        [Tooltip("Add this curve to the local schedule. A zero bonus preserves the usual attraction at that hour.")]
        public bool additive;
        [Tooltip("X: island hour, Y: multiplier or bonus. Empty skips this area.")]
        public AnimationCurve multiplierByHour = new(
            new Keyframe(0, .15f), new Keyframe(5.5f, .15f), new Keyframe(8, 2),
            new Keyframe(17, 2), new Keyframe(21, .15f), new Keyframe(24, .15f));

        public virtual bool Contains(Vector3 worldPosition) =>
            radius > 0f && HorizontalDistanceSquared(worldPosition) <= radius * radius;

        internal float HorizontalDistanceSquared(Vector3 point)
        {
            Vector3 delta = point - transform.position;
            return delta.x * delta.x + delta.z * delta.z;
        }

        protected virtual void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, .72f, .2f);
            Vector3 center = transform.position;
            Vector3 previous = center + Vector3.right * radius;
            for (int i = 1; i <= 64; i++)
            {
                float angle = i * Mathf.PI / 32f;
                var next = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
