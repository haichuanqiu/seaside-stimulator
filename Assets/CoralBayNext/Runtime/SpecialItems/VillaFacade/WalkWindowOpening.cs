using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class WalkWindowOpening : MonoBehaviour, IIslandInteraction
    {
        static readonly HashSet<WalkWindowOpening> openings = new();
        [SerializeField, Min(.1f)] float travelSeconds = 1.2f;
        float travel;
        internal bool OpenNext { get; private set; } = true;
        internal virtual string Action => OpenNext ? GameText.Get("WalkWindowOpening.Action") : GameText.Get("WalkWindowOpening.Action.2");
        protected abstract Bounds OpeningBounds { get; }
        protected virtual Transform AimFrame => transform;
        protected virtual bool DefaultOpen => false;
        protected abstract void ApplyTravel(float fraction);

        protected void OnEnable() => openings.Add(this);
        protected void OnDisable() => openings.Remove(this);

        // Keep an open window selectable even when its leaves have cleared the aim ray.
        internal static WalkWindowOpening AimAtOpening(Ray ray, float reach)
        {
            WalkWindowOpening nearest = null;
            foreach (var opening in openings)
            {
                var frame = opening.AimFrame;
                var origin = frame.InverseTransformPoint(ray.origin);
                var direction = frame.worldToLocalMatrix.MultiplyVector(ray.direction);
                if (Mathf.Abs(direction.z) < .00001f) continue;
                var bounds = opening.OpeningBounds;
                float distance = (bounds.center.z - origin.z) / direction.z;
                if (distance < 0 || distance > reach) continue;
                var point = origin + direction * distance;
                if (point.y < bounds.min.y || point.y > bounds.max.y ||
                    point.x < bounds.min.x || point.x > bounds.max.x) continue;
                nearest = opening;
                reach = distance;
            }
            return nearest;
        }

        public void ResetInteraction(InteractionReset reason)
        {
            travel = DefaultOpen ? 1f : 0f;
            OpenNext = !DefaultOpen;
            ApplyTravel(travel);
        }

        internal void MoveWhileHeld(bool open, float seconds)
        {
            float target = open ? 1f : 0f;
            if (travel == target || seconds <= 0f) return;
            OpenNext = !open;
            travel = Mathf.MoveTowards(travel, target, seconds / Mathf.Max(.1f, travelSeconds));
            ApplyTravel(Mathf.SmoothStep(0f, 1f, travel));
        }
    }
}
