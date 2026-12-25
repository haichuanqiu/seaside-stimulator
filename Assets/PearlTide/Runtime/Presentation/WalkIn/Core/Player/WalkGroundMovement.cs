using UnityEngine;

namespace PearlTide.Presentation
{
    public static class WalkGroundMovement
    {
        internal static void Move(CharacterController body, Vector3 input, bool jump, bool sprint,
            float walkSpeed, float runSpeed, float jumpSpeed, float gravity, float dt, ref float vertical)
        {
            MoveStep(body, input * ((sprint ? runSpeed : walkSpeed) * dt), jump,
                jumpSpeed, gravity, dt, ref vertical);
        }

        // Resort navigation already clips horizontal displacement against cabin walls.
        public static bool MoveStep(CharacterController body, Vector3 step, bool jump,
            float jumpSpeed, float gravity, float dt, ref float vertical, float floor = float.NegativeInfinity)
        {
            float feet = body.transform.position.y;
            bool wasGrounded = body.isGrounded || feet <= floor + .01f;
            if (wasGrounded) vertical = jump ? jumpSpeed : -2f;
            vertical = Mathf.Max(-28f, vertical - gravity * dt);
            var flags = body.Move(step + Vector3.up * Mathf.Max(vertical * dt, floor - feet));
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(0f, vertical);
            if (wasGrounded && !jump && vertical <= 0f && !body.isGrounded &&
                step.sqrMagnitude > .0001f * dt * dt && body.transform.position.y > floor + .01f)
                SnapDownStair(body);
            return vertical <= 0f && (body.isGrounded || body.transform.position.y <= floor + .01f);
        }

        // A controller's step offset only helps it climb. When running down, gravity alone
        // cannot cover a full riser in one frame, so follow the next tread while in contact.
        static void SnapDownStair(CharacterController body)
        {
            var bounds = body.bounds;
            float lift = Mathf.Max(.05f, body.skinWidth * 2f);
            var origin = new Vector3(bounds.center.x, bounds.min.y + lift, bounds.center.z);
            float reach = body.stepOffset + lift + body.skinWidth;
            var hits = Physics.RaycastAll(origin, Vector3.down, reach, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider == body || hit.collider.transform.IsChildOf(body.transform)) continue;
                // Do not pull the player onto a lower floor after walking off a ledge.
                if (Vector3.Angle(hit.normal, Vector3.up) > body.slopeLimit) return;
                if (!hit.collider.GetComponentInParent<BezierStairView>() && hit.normal.y >= .9999f) return;
                float distance = hit.distance - lift + body.skinWidth;
                if (distance > 0f) body.Move(Vector3.down * distance);
                return;
            }
        }
    }
}
