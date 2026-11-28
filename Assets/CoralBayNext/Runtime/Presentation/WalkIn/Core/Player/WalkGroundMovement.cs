using UnityEngine;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    internal static class WalkGroundMovement
    {
        internal static void Move(CharacterController body, Vector3 input, bool jump, bool sprint,
            float walkSpeed, float runSpeed, float jumpSpeed, float gravity, float dt, ref float vertical)
        {
            if (body.isGrounded) vertical = jump ? jumpSpeed : -2f;
            vertical -= gravity * dt;
            body.Move((input * (sprint ? runSpeed : walkSpeed) + Vector3.up * vertical) * dt);
        }
    }
}
