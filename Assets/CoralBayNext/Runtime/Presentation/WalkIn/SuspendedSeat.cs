using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class SuspendedSeat : MonoBehaviour, IIslandInteraction
    {
        protected Vector2 tilt;
        protected float angle => tilt.x;
        Vector2 speed;
        public Vector3 Seat { get; protected set; }
        public abstract string SeatName { get; }
        protected virtual Vector2 ProjectPush(Vector3 movement) => new Vector2(Vector3.Dot(movement, transform.right), 0);
        public void Push(Vector3 movement, float dt) => Swing(ProjectPush(movement), dt);
        protected abstract void RefreshShape();
        public void StartSwing() => speed = new Vector2(.48f, 0);

        public void ResetInteraction(InteractionReset reason)
        {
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
            if ((!IslandWalkPlayer.Active || IslandWalkPlayer.Active.SeatHammock != this) &&
                tilt.magnitude + speed.magnitude > .002f)
                Swing(Vector2.zero, Mathf.Min(Time.deltaTime,.05f));
            else RefreshShape();
        }
    }
}
