using UnityEngine;

namespace PearlTide.Presentation
{
    [System.Serializable]
    public struct WalkMountPoint
    {
        public Transform support, fallbackSpace;
        public Vector3 localPoint, fallback;
        [SerializeField] bool hasFixedPoint;
        [SerializeField] Vector3 fixedPosition;
        public Vector3? fixedPoint
        {
            get => hasFixedPoint ? fixedPosition : (Vector3?)null;
            set { hasFixedPoint = value.HasValue; fixedPosition = value.GetValueOrDefault(); }
        }
        public Vector3 Original => fallbackSpace ? fallbackSpace.TransformPoint(fallback) : fallback;
        public Vector3 Position => support ? support.TransformPoint(localPoint) : fixedPoint ?? Original;
    }

    public abstract class SuspendedSeat : WalkSeat, IMovingSurface
    {
        public override Vector3 ResidentInput(float elapsed) => transform.right * Mathf.Sin(elapsed * 2);
        protected Vector2 tilt;
        protected float angle => tilt.x;
        Vector2 speed;
        protected Vector3 pivot;
        public override Vector3 UsePosition => pivot;
        public override string Controls => GameText.Get("SuspendedSeat.Controls");

        protected virtual Vector2 ProjectPush(Vector3 movement) => new Vector2(Vector3.Dot(movement, transform.right), 0);
        protected override bool Advance(Vector3 movement, float dt) { Swing(ProjectPush(movement), dt); return false; }
        protected abstract void RefreshShape();
        protected override void OnBegin() => speed = new Vector2(.48f, 0);

        public override void ResetInteraction(InteractionReset reason)
        {
            ClearUse();
            if (tilt == Vector2.zero && speed == Vector2.zero) return;
            tilt = speed = Vector2.zero;
            RefreshShape();
        }

        void Swing(Vector2 push, float dt)
        {
            float radius = tilt.magnitude;
            float outward = Mathf.Max(0f, Vector2.Dot(tilt, push));
            Vector2 drive = 1.8f * push / (1f + 6f * outward * outward);
            Vector2 restoring = tilt.normalized * (4.4f * Mathf.Sin(radius) + 10f * radius * radius * radius);
            Vector2 drag = (.35f + .28f * speed.magnitude) * speed;
            speed += (drive - restoring - drag) * dt;
            tilt += speed * dt;
            RefreshShape();
        }

        protected void UpdateSuspension()
        {
            if (!InUse &&
                tilt.magnitude + speed.magnitude > .002f)
                Swing(Vector2.zero, Mathf.Min(Time.deltaTime,.05f));
            else RefreshShape();
        }
    }
}
