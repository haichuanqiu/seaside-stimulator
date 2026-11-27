using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Animate the equipped graphic, leaving its authored layout as the resting pose.
    internal sealed class WalkHandPresentation : MonoBehaviour
    {
        RectTransform rect;
        IslandWalkPlayer walker;
        CharacterController body;
        Vector2 rest, offset, spring;
        Quaternion rotation;
        float phase, lastYaw, stride, draw, pulse;
        bool left;

        internal void Bind(RectTransform item, bool leftHand)
        {
            rect = item;
            left = leftHand;
            rest = rect.anchoredPosition;
            rotation = rect.localRotation;
            walker = GetComponentInParent<IslandWalkPlayer>();
            body = walker ? walker.GetComponent<CharacterController>() : null;
            ResetMotion();
        }

        void OnEnable() => ResetMotion();
        void ResetMotion()
        {
            draw = 1;
            pulse = phase = stride = 0;
            offset = spring = Vector2.zero;
            if (walker) lastYaw = walker.transform.eulerAngles.y;
        }
        internal void Act() => pulse = 1;
        void OnDisable()
        {
            if (!rect) return;
            rect.anchoredPosition = rest;
            rect.localRotation = rotation;
        }
        void LateUpdate()
        {
            if (!walker || !body || !rect) return;
            if (walker.Paused || walker.MenuOpen) return;
            float dt = Mathf.Min(.05f,Time.deltaTime);
            if (dt <= 0) return;
            float yaw = walker.transform.eulerAngles.y;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/dt,-180,180);
            lastYaw = yaw;
            float speed = body.enabled ? Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude : 0;
            stride = Mathf.MoveTowards(stride,Mathf.Clamp01(speed/walker.walkSpeed),5*dt);
            phase += speed * dt * 4.2f;
            draw = Mathf.MoveTowards(draw,0,4.5f*dt);
            pulse = Mathf.MoveTowards(pulse,0,3.8f*dt);
            float recoil = Mathf.Sin(pulse*Mathf.PI);
            float side = left ? -1 : 1;
            var target = new Vector2(-turn*.03f + Mathf.Sin(phase)*3*stride,
                Mathf.Cos(2*phase)*2*stride - draw*draw*28 - recoil*8);
            offset = Vector2.SmoothDamp(offset,target,ref spring,.065f,Mathf.Infinity,dt);
            rect.anchoredPosition = rest + offset;
            rect.localRotation = rotation * Quaternion.Euler(0,0,-offset.x*.32f + side*(draw*5 + recoil*6));
        }
    }
}
