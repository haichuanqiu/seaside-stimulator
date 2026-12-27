using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace PearlTide.Presentation
{
    // A single sample shared by placement, world handles, preview and camera.
    // UI still receives the real pointers, never a second synthetic mouse.
    public sealed class IslandPointer
    {
        public readonly struct Button
        {
            public readonly bool wasPressedThisFrame, isPressed, wasReleasedThisFrame;
            internal Button(bool down, bool held, bool up)
            {
                wasPressedThisFrame=down;
                isPressed=held;
                wasReleasedThisFrame=up;
            }
            internal Button(ButtonControl key) : this(key.wasPressedThisFrame,key.isPressed,key.wasReleasedThisFrame) {}
        }

        public readonly struct Axis
        {
            readonly Vector2 value;
            internal Axis(Vector2 value) => this.value=value;
            public Vector2 ReadValue() => value;
        }

        static readonly IslandPointer desktop = new();
        internal static readonly IslandPointer touch = new();
        internal static bool mobile;
        public static bool Mobile => mobile;
        public static IslandPointer current => mobile ? touch : Mouse.current != null ? desktop : null;
        internal static bool OverUI => mobile ? touch.blocked :
            EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        internal Button primary;
        internal Vector2 pixel, movement;
        internal bool blocked, canceled;
        internal Vector2 orbit, pan;
        internal float pinch;
        internal float began;
        internal bool moved;
        internal Vector2 origin;

        public Button leftButton => mobile ? primary : new Button(Mouse.current.leftButton);
        public Button rightButton => mobile ? default : new Button(Mouse.current.rightButton);
        public Button middleButton => mobile ? default : new Button(Mouse.current.middleButton);
        public Axis position => new(mobile ? pixel : Mouse.current.position.ReadValue());
        public Axis delta => new(mobile ? movement : Mouse.current.delta.ReadValue());
        public Axis scroll => new(mobile ? Vector2.zero : Mouse.current.scroll.ReadValue());

        internal static float HitRadius(float desktopPixels) =>
            mobile ? Mathf.Max(desktopPixels,Mathf.Clamp(Screen.height*.024f,18,52)) : desktopPixels;

        // Only the tool that captured a knot or a splittable span requests this timer.
        internal bool HoldingCorner(out bool complete)
        {
            complete=false;
            if (!mobile || moved || canceled || !primary.isPressed || blocked) return false;
            float elapsed=Time.unscaledTime-began;
            complete=elapsed>=.58f;
            if (elapsed>.1f) IslandTouchInput.Progress(origin,Mathf.InverseLerp(.1f,.58f,elapsed));
            return true;
        }
    }
}
