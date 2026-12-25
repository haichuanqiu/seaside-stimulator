using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    [Flags]
    public enum HandAction { None = 0, Scroll = 1, Shutter = 2, Cancel = 4, Primary = 8, PutDown = 16 }

    public struct HandInput
    {
        public HandAction actions;
        public float scroll;
        public bool primaryPressed;
        public bool Has(HandAction action) => (actions & action) != 0;

        public static HandInput Read(ref HandAction previousDown)
        {
            var keys = Keyboard.current;
            var input = new HandInput { scroll = IslandPointer.current?.scroll.ReadValue().y ?? 0 };
            if (input.scroll != 0) input.actions |= HandAction.Scroll;
            HandAction down = HandAction.None;
            if (keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed))
                down |= HandAction.Shutter;
            if (keys?.escapeKey.isPressed == true) down |= HandAction.Cancel;
            if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                input.actions |= HandAction.Shutter;
            if (keys?.escapeKey.wasPressedThisFrame == true) input.actions |= HandAction.Cancel;
            input.actions = (input.actions | down) & ~previousDown;
            previousDown = down;
            if (keys?.qKey.wasPressedThisFrame == true) input.actions |= HandAction.PutDown;
            var touch=TouchOverlay.Current;
            var button = IslandPointer.current?.leftButton;
            input.primaryPressed = touch?.Pressed(TouchAction.Use) ?? (button?.wasPressedThisFrame == true);
            if (input.primaryPressed || (touch?.Held(TouchAction.Use) ?? (button?.isPressed == true))) input.actions |= HandAction.Primary;
            if (touch!=null && input.primaryPressed) input.actions |= HandAction.Shutter;
            return input;
        }
    }

    // A belt slot holding a unique scene object must be released before another item can replace it.
    public interface IWalkInventoryInstance
    {
        string InventoryName { get; }
        bool TryReleaseFromInventory();
    }

    public abstract class WalkHeldItem : MonoBehaviour
    {
        public abstract HandAction Actions { get; }
        public virtual bool AnimateInHand => false;
        public virtual Sprite ShortcutIcon(Sprite configured) => configured;
        public virtual float GripRadius => 0f;
        public virtual bool FaceAimWhileHeld => false;
        public virtual bool ShowsAim => false;
        public virtual void InterruptUse() { }
        public abstract HandAction UseFrame(IslandController island, HandInput input);
    }
}
