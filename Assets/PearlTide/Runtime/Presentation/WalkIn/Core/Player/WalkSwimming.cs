using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class WalkSwimming
    {
        internal bool IsDiving { get; private set; }
        internal float DiveEyeHeight => standingCenter.y-standingHeight*.5f+standingRadius+.25f;
        float standingRadius;
        internal Vector3 Travel => diveTravel;
        internal float Motion => swimMotion;
        float swimMotion;
        float standingHeight, standingStep;
        Vector3 standingCenter, diveTravel;
        bool diveCollider;
        void SetDiveCollider(CharacterController body, bool diving)
        {
            if (diveCollider == diving) return;
            diveCollider = diving;
            diveTravel = Vector3.zero;

            body.stepOffset = 0;
            body.height = diving ? body.radius * 2f : standingHeight;
            body.center = diving ? new Vector3(standingCenter.x,
                standingCenter.y - standingHeight * .5f + body.radius, standingCenter.z) : standingCenter;
            if (!diving) body.stepOffset = standingStep;
        }


        internal void Initialize(CharacterController body)
        {
            standingRadius = body.radius;
            standingHeight = body.height;
            standingCenter = body.center;
            standingStep = body.stepOffset;
        }
        internal void Exit(CharacterController body)
        {
            IsDiving = false;
            SetDiveCollider(body, false);
            swimMotion = 0f;
        }
        internal void Move(CharacterController body, Keyboard k, Vector3 input, float depth, float yaw, float pitch,
            float swimSpeed, float swimVerticalSpeed, float dt)
        {
            var touch=TouchOverlay.Current;
            bool riseHeld=touch?.Held(TouchAction.Jump) ?? k.spaceKey.isPressed;
            if (touch?.Pressed(TouchAction.Dive) ?? (k.leftCtrlKey.wasPressedThisFrame || k.rightCtrlKey.wasPressedThisFrame))
                IsDiving = !IsDiving;
            SetDiveCollider(body, IsDiving);
            Vector3 swimVelocity;
            if (IsDiving)
            {
                var localInput = Quaternion.Inverse(body.transform.rotation) * input;
                var direction = Quaternion.Euler(pitch, yaw, 0) * localInput;
                if (riseHeld)
                {
                    direction += Vector3.up;
                    // Preserve the original rise rate when the inputs partly cancel.
                    // Restore speed horizontally and ease into level travel near straight down.
                    if (direction.sqrMagnitude < 1f)
                    {
                        // W + Space leaves 1 - sin(pitch) of upward input at 80° and 70°.
                        float rise = direction.y * Mathf.SmoothStep(0f, 1f,
                            Mathf.InverseLerp(.0152f, .06f, direction.y));
                        direction.y = 0f;
                        direction = direction.normalized * Mathf.Sqrt(1f - rise * rise);
                        direction.y = rise;
                    }
                }
                swimVelocity = Vector3.ClampMagnitude(direction, 1f) * swimSpeed;
            }
            else
            {
                float rise = riseHeld ? swimVerticalSpeed
                    : Mathf.Clamp((depth - WalkWater.SurfaceFloatDepth) * 2.2f, -1.1f, 1.1f);
                swimVelocity = input * swimSpeed + Vector3.up * rise;
            }
            swimMotion = Mathf.MoveTowards(swimMotion,
                Mathf.Clamp01(swimVelocity.magnitude / swimSpeed), dt * 2.6f);
            var movement = swimVelocity * dt;
            movement.y = Mathf.Min(movement.y, Mathf.Max(0, depth - WalkWater.SurfaceFloatDepth + .08f));
            // A tangent move need not produce a collision callback. Sample the clearance each step.
            var center = body.transform.TransformPoint(body.center);
            float inset = Mathf.Min(body.radius * .4f, body.skinWidth + .02f);
            float probeDistance = (inset + body.skinWidth + .015f) * 2f;
            if (IsDiving && movement.sqrMagnitude > 0f &&
                Physics.SphereCast(center, body.radius - inset, Vector3.down, out var floor, probeDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                floor.collider != body && floor.normal.y > .5f &&
                floor.distance * floor.normal.y <= inset + body.skinWidth + .015f &&
                Vector3.Dot(movement, floor.normal) < 0f)
            {
                var alongFloor = Vector3.ProjectOnPlane(movement, floor.normal);
                movement = alongFloor.sqrMagnitude > movement.sqrMagnitude * .01f
                    ? alongFloor.normalized * movement.magnitude : Vector3.zero;
            }
            diveTravel = IsDiving ? movement / Mathf.Max(dt, .0001f) : Vector3.zero;
            float previousY=body.transform.position.y;
            body.Move(movement);
            if(IsDiving && swimVelocity.y>.05f && depth-(body.transform.position.y-previousY)<=WalkWater.SurfaceFloatDepth+.02f)
            {
                IsDiving=false;
                SetDiveCollider(body,false);
            }
        }
    }
}
