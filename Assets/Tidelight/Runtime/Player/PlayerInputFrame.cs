using UnityEngine;
using UnityEngine.InputSystem;

namespace Tidelight
{
    // One sample per player frame. Gameplay never polls devices.
    internal readonly struct PlayerInputFrame
    {
        public readonly Vector3 Movement;
        public readonly Vector2 Pointer, Look;
        public readonly float Scroll,Height;
        public readonly int Slot;
        public readonly bool HasPointer, Primary, HeldPrimary, Pan, TogglePointer, Cancel, Inventory,
            Jump, Perspective, RightDown, RightUp, Middle, Delete, Interact, Guide, Rotate, RotateHeld, Dive, ControlPressed, ControlHeld, Ascend, Sprint;

        public static PlayerInputFrame Read() => new PlayerInputFrame(Keyboard.current, Mouse.current);

        PlayerInputFrame(Keyboard keys, Mouse mouse) : this()
        {
            Slot = -1;
            if (mouse != null)
            {
                HasPointer = true;
                Pointer = mouse.position.ReadValue();
                Look = mouse.delta.ReadValue();
                Scroll = mouse.scroll.y.ReadValue();
                Primary = mouse.leftButton.wasPressedThisFrame;
                HeldPrimary = mouse.leftButton.isPressed;
                Pan = mouse.rightButton.isPressed;
                RightDown=TogglePointer=mouse.rightButton.wasPressedThisFrame;
                RightUp=mouse.rightButton.wasReleasedThisFrame;
                Middle=mouse.middleButton.isPressed;
            }
            if (keys == null) return;
            TogglePointer |= keys.leftAltKey.wasPressedThisFrame;
            Movement = new Vector3(keys.dKey.ReadValue()-keys.aKey.ReadValue(), 0,
                keys.wKey.ReadValue()-keys.sKey.ReadValue()).normalized;
            Cancel = keys.escapeKey.wasPressedThisFrame;
            Inventory = keys.eKey.wasPressedThisFrame || keys.bKey.wasPressedThisFrame;
            Interact = keys.fKey.wasPressedThisFrame;
            Rotate = keys.rKey.wasPressedThisFrame;
            RotateHeld = keys.rKey.isPressed;
            Guide = keys.gKey.wasPressedThisFrame;
            Dive = keys.vKey.wasPressedThisFrame;
            ControlPressed = keys.leftCtrlKey.wasPressedThisFrame || keys.rightCtrlKey.wasPressedThisFrame;
            ControlHeld = keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed;
            Ascend = keys.spaceKey.isPressed;
            Jump=keys.spaceKey.wasPressedThisFrame;
            Perspective=keys.cKey.wasPressedThisFrame;
            Height=keys.pageUpKey.ReadValue()-keys.pageDownKey.ReadValue();
            Delete=keys.deleteKey.wasPressedThisFrame;
            Sprint = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
            for (int i = 0; i < Hotbar.Size; i++)
            {
                if (!keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) continue;
                Slot = i;
                break;
            }
        }
    }
}
