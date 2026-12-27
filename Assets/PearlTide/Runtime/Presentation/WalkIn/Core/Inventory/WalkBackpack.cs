using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class WalkBackpack : MonoBehaviour
    {
        WalkBackpackBeltController _beltFeature;
        internal WalkBackpackBeltController BeltFeature => _beltFeature ??= new WalkBackpackBeltController(this);
        WalkBackpackGridController _gridFeature;
        internal WalkBackpackGridController GridFeature => _gridFeature ??= new WalkBackpackGridController(this);
        [System.Serializable] internal struct Slot
        {
            public Sprite icon;
            public string displayNameKey;
            public string displayName => GameText.Get(displayNameKey);
            public WalkHeldItem item;
        }
        [SerializeField] GameObject panel;
        [SerializeField] GameObject shortcut;
        [SerializeField] internal Slot[] slots;
        [System.Serializable] internal struct QuickSlot
        {
            public WalkHeldItem item;
            public Image icon;
            public GameObject selection;
        }
        [SerializeField] GameObject hotbar;
        [SerializeField] internal QuickSlot[] quickSlots;
        internal int selectedSlot = -1;
        static readonly Key[] numberKeys = {Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5};
        public static bool HoldingSlotKey(Keyboard keys)
        {
            foreach (var key in numberKeys)
                if (keys[key].isPressed) return true;
            return false;
        }
        IslandWalkPlayer player;
        IslandController island;
        WalkHeldItem equipped, rightItem;
        HeldEmptyHand emptyRight;
        internal int rightSlot = -1;
        [SerializeField] internal Text handHint;
        public bool Open => panel.activeSelf;
        bool unlocked = true;
        public bool Unlocked
        {
            get => unlocked;
            set
            {
                if (unlocked == value) return;
                unlocked = value;
                RefreshSlots();
                if (unlocked) return;
                if (Open && player) Close();
                hotbar.SetActive(taskCamera && HandsAvailable);
                shortcut.SetActive(false);
                if (equipped) equipped.gameObject.SetActive(false);
            }
        }

        readonly bool[] numberHeld = new bool[numberKeys.Length];
        bool toggleHeld;
        bool hidingHands;
        internal bool activityAim;
        internal void SetActivityAim(bool visible)
        {
            activityAim = visible;
            RefreshAim();
        }

        void RefreshAim()
        {
            if (aim) aim.gameObject.SetActive(activityAim || (Available && !Open &&
                ((equipped && equipped.ShowsAim) || (rightItem && rightItem.ShowsAim))));
        }
        bool HandsAvailable => !hidingHands && player && !player.FacilityUsesHands && !player.MenuOpen && !player.Paused &&
            (!player.PauseShortcutBlocked || CameraInHand);
        bool Available => unlocked && HandsAvailable;
        internal bool TouchBagAvailable => Available && !Open;
        internal HandAction ActiveActions { get; private set; }

        HandAction previousDown;
        public void SetCaptureHidden(bool hidden)
        {
            hidingHands = hidden;
            RefreshAim();
            if (equipped) equipped.gameObject.SetActive(Available);
            if (rightItem) rightItem.gameObject.SetActive(HandsAvailable && (unlocked || CameraInHand));
            hotbar.SetActive(HandsAvailable && (unlocked || taskCamera));
            shortcut.SetActive(Available && !equipped && !rightItem);
        }

        WalkHeldItem ItemAt(int index) => index < 0 ? null :
            index == CameraSlot && taskCamera ? taskCamera : quickSlots[index].item;

        static void PositionInHand(WalkHeldItem item, bool left)
        {
            if (!item || !(item.transform is RectTransform rect)) return;
            var anchor = new Vector2(left ? 0 : 1, 0);
            rect.anchorMin = rect.anchorMax = anchor;
            var position = rect.anchoredPosition;
            position.x = Mathf.Abs(position.x) * (left ? 1 : -1);
            rect.anchoredPosition = position;
            if (item.AnimateInHand)
            {
                var hand = item.GetComponent<WalkHandPresentation>();
                if (!hand) hand = item.gameObject.AddComponent<WalkHandPresentation>();
                hand.Bind(rect,left);
            }
        }

        internal void SetRight(int index)
        {
            var wasCamera = CameraInHand;
            if (rightItem) rightItem.gameObject.SetActive(false);
            rightSlot = index;
            rightItem = ItemAt(index);
            if (rightItem && rightItem == equipped)
            {
                equipped = null;
                selectedSlot = -1;
            }
            PositionInHand(rightItem, false);
            if (wasCamera != CameraInHand) assignment.SetCameraDrawn(CameraInHand);
            RefreshSlots();
            SetCaptureHidden(false);
        }
        internal float RightGripRadius => rightItem ? rightItem.GripRadius : 0;
        internal float LeftGripRadius => equipped ? equipped.GripRadius : 0;
        internal bool FaceAim => (rightItem && rightItem.FaceAimWhileHeld) || (equipped && equipped.FaceAimWhileHeld);

        void Awake()
        {
            handHint.font = IslandUIFont.Display;
            player = GetComponentInParent<IslandWalkPlayer>();
            GridFeature.BindGrid();
            SelectSlot(selectedSlot);
        }
        internal void Bind(IslandController owner, IWalkConstruction construction)
        {
            island = owner;
            builder = construction;
            BeltFeature.RestoreBelt();
            emptyRight = BeltFeature.NewSlotItem<HeldEmptyHand>("Empty right hand");
            emptyRight.Bind(this);
            RefreshSlots();
        }

        internal void SelectSlot(int index)
        {
            if (equipped) equipped.gameObject.SetActive(false);
            selectedSlot = index;
            equipped = ItemAt(index);
            if (equipped && equipped == rightItem) SetRight(-1);
            PositionInHand(equipped, true);
            RefreshSlots();
        }

        string slotHint;
        internal void RefreshSlots()
        {
            slotHint = ((!taskCamera) ? string.Empty : (CameraInHand ? GameText.Get("WalkBackpack.RefreshSlots") : GameText.Get("WalkBackpack.RefreshSlots.2")));
            handHint.text = slotHint;
            for (int i = 0; i < quickSlots.Length; i++)
            {
                QuickSlot slot = quickSlots[i];
                Slot slot2 = Array.Find(slots, (Slot candidate) => candidate.item == slot.item);
                bool flag = (bool)taskCamera && i == CameraSlot;
                slot.icon.sprite = (flag ? rightCamera.GetComponent<Image>().sprite : (slot.item ? slot.item.ShortcutIcon(slot2.icon) : slot2.icon));
                slot.icon.enabled = (bool)slot.icon.sprite && (unlocked || flag);
                bool flag2 = unlocked && !flag && i == selectedSlot;
                bool flag3 = (unlocked || flag) && i == rightSlot;
                slot.selection.GetComponent<Image>().color = (flag3 ? new Color32(236, 188, 107, 255) : new Color32(99, 200, 184, 255));
                slot.selection.SetActive(flag2 || flag3);
                if (hotbarHands != null && i < hotbarHands.Length && hotbarHands[i])
                {
                    hotbarHands[i].text = HandLabel(flag2, flag3);
                }
            }
        }
        internal void Close()
        {
            panel.SetActive(false);
            player.SetMenuOpen(false);
        }
        void OnEnable() => toggleHeld = Keyboard.current?.eKey.isPressed ?? false;
        void Toggle()
        {
            if (!island) return;
            if (Open) Close();
            else if (Available)
            {
                GridFeature.OpenBagGrid();
                panel.SetActive(true);
                hotbar.SetActive(false);
                if (rightItem) rightItem.gameObject.SetActive(false);
                shortcut.SetActive(false);
                if (equipped) equipped.gameObject.SetActive(false);
                player.SetMenuOpen(true);
            }
        }
        internal IWalkConstruction Builder => builder;
        internal Ray Aim => player.Aim;
        internal IslandWalkPlayer Walker => player;
        internal void ShowHandHint(string text) => handHint.text = text;

        internal void ShowPickupHint(string text)
        {
            ShowHandHint(text);
            if (aim) aim.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (player && Open) Close();
        }
        void Update()
        {
            ActiveActions=HandAction.None;
            if (!island || !player) return;
            var keys = Keyboard.current;
            bool down = keys?.eKey.isPressed ?? false;
            bool toggle = TouchOverlay.Current?.Pressed(TouchAction.Bag)==true || !toggleHeld && (down || (keys?.eKey.wasPressedThisFrame ?? false));
            toggleHeld = down;
            if (toggle && unlocked && (Open || HandsAvailable)) { if (CameraInHand) SetRight(-1); Toggle(); return; }
            if (Open)
            {
                if (player.Paused || (keys != null && keys.escapeKey.wasPressedThisFrame)) Close();
                else if (keys != null)
                    for (int i = 0; i < numberKeys.Length; i++)
                        if (keys[numberKeys[i]].wasPressedThisFrame) { GridFeature.AssignBagSlot(i, keys.shiftKey.isPressed); numberHeld[i] = true; break; }
                return;
            }
            bool available = Available;
            handHint.text = player.FacilityControls ?? slotHint;
            hotbar.SetActive(HandsAvailable && (unlocked || taskCamera));
            bool control = keys != null && (keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed);
            bool left = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            for (int i = 0; i < numberKeys.Length; i++)
            {
                var key = keys?[numberKeys[i]];
                bool pressed = key != null && key.isPressed;
                if (HandsAvailable && !control && ((key?.wasPressedThisFrame ?? false) || (pressed && !numberHeld[i])))
                {
                    if (left && unlocked && !(taskCamera && i == CameraSlot)) BeltFeature.ToggleSlot(i, true);
                    else if (!left && (unlocked || (taskCamera && i == CameraSlot)))
                        BeltFeature.ToggleSlot(i, false);
                }
                numberHeld[i] = pressed;
            }
            bool rightAvailable = HandsAvailable && (unlocked || CameraInHand);
            RefreshAim();
            shortcut.SetActive(available && !equipped && !rightItem);
            var input = HandInput.Read(ref previousDown);
            var rightHand = rightItem ? rightItem : emptyRight;
            var claimed = Dispatch(rightHand, rightAvailable, input, HandAction.None);
            ActiveActions=claimed | Dispatch(equipped, available, input, claimed);
        }

        HandAction Dispatch(WalkHeldItem item, bool available, HandInput input, HandAction claimed)
        {
            if (!item) return HandAction.None;
            item.gameObject.SetActive(available);
            if (!available) return HandAction.None;
            var allowed = item.Actions & ~claimed;
            if (allowed == HandAction.None)
            {
                item.InterruptUse();
                return HandAction.None;
            }
            input.actions &= allowed;
            if ((allowed & HandAction.Primary) == 0) input.primaryPressed = false;
            if ((allowed & HandAction.Scroll) == 0) input.scroll = 0;
            return item.UseFrame(island, input) & allowed;
        }
        internal WalkBeachBall RightBall => (rightItem as HeldBeachBall)?.Entity;
        internal WalkBeachBall LeftBall => (equipped as HeldBeachBall)?.Entity;

        internal void PackBall(WalkBeachBall ball, int index)
        {
            if (!ball.TryPack(player.transform)) return;
            if (!ball.CaughtFrom) player.PlayAction(WalkMotion.Pickup);
            var held = BeltFeature.NewSlotItem<HeldBeachBall>("Held beach ball");
            held.Bind(this, ball);
            quickSlots[index].item = held;
            if (selectedSlot == index) SelectSlot(-1);
            SetRight(index);
        }

        internal void RemovePackedBall(HeldBeachBall held)
        {
            int index = System.Array.FindIndex(quickSlots, slot => slot.item == held);
            if (index < 0) return;
            quickSlots[index].item = null;
            if (equipped == held) equipped = null;
            if (rightItem == held) rightItem = null;
            held.gameObject.SetActive(false);
            Destroy(held.gameObject);
            RefreshSlots();
        }
        internal int CameraSlot => quickSlots.Length - 1;

        internal HeldInspirationCamera taskCamera;
        InspirationPanel assignment;
        bool CameraInHand => taskCamera && rightItem == taskCamera;

        [SerializeField] internal HeldInspirationCamera rightCamera;

        public HeldInspirationCamera EquipCamera(InspirationPanel owner, InspirationDefinition task, PhotoTaskChecker checker, bool draw)
        {
            if (!taskCamera)
            {
                taskCamera = Instantiate(rightCamera, rightCamera.transform.parent);
                taskCamera.Bind(owner, task, checker);
                assignment = owner;
                if (selectedSlot == CameraSlot) SelectSlot(-1);
                if (rightSlot == CameraSlot) SetRight(-1);
            }
            if (draw) SetRight(CameraSlot);
            RefreshSlots();
            SetCaptureHidden(false);
            return taskCamera;
        }

        public void ReleaseCamera()
        {
            if (CameraInHand)
            {
                rightItem = null;
                rightSlot = -1;
            }
            assignment = null;
            if (taskCamera)
            {
                taskCamera.gameObject.SetActive(false);
                Destroy(taskCamera.gameObject);
                taskCamera = null;
            }
            RefreshSlots();
            SetCaptureHidden(false);
        }

        public enum Hand { Left, Right }
        public int QuickSlotCount => quickSlots.Length;
        public bool CanClearQuickSlot(int index) => Available && index >= 0 && index < QuickSlotCount &&
            !(taskCamera && index == CameraSlot);

        public int FindEmptyQuickSlot()
        {
            if (rightSlot >= 0 && !ItemAt(rightSlot)) return rightSlot;
            for (int i = 0; i < QuickSlotCount; i++)
                if (!ItemAt(i)) return i;
            return -1;
        }

        // Slot indices are zero-based. A failed release leaves both the item and its binding intact.
        public bool TryClearQuickSlot(int index)
        {
            if (!CanClearQuickSlot(index)) return false;
            return BeltFeature.ReplaceBinding(index, "");
        }

        public bool TrySelectQuickSlot(int index, Hand hand)
        {
            if (!Available || index < 0 || index >= QuickSlotCount ||
                (hand == Hand.Left && taskCamera && index == CameraSlot)) return false;
            BeltFeature.EquipSlot(index, hand == Hand.Left);
            return true;
        }

        public void UnequipHand(Hand hand) => BeltFeature.EquipSlot(-1, hand == Hand.Left);
        public bool HandUses(Hand hand, HandAction action)
        {
            var item = hand == Hand.Left ? equipped : rightItem;
            return item && (item.Actions & action) != 0;
        }
        internal const string ToolPrefix = "@tool/", CameraKey = "@camera";
        internal IWalkConstruction builder;
        [SerializeField] internal Text[] hotbarHands;
        [SerializeField] internal Button buildingTab, toolTab;
        internal readonly List<string> choices = new();
        internal readonly Dictionary<string,BuildingDefinition> catalogEntries = new();
        [SerializeField] internal List<Cell> storage = new(), beltCells = new();
        [SerializeField] internal RectTransform sheet;
        [SerializeField] internal Text dragLabel;
        [SerializeField] internal Text instructions, pageLabel, aim;
        [SerializeField] internal Button prevPage, nextPage;
        internal static readonly Color Ink = new Color32(39,68,66,255);
        [Serializable]
        internal sealed class Cell
        {
            public Button button;
            public Image image;
            public Text name, hand;
            [NonSerialized] public string key;
        }

        internal static string HandLabel(bool left, bool right) => left ? (right ? GameText.Get("WalkBackpack.Grid.HandLabel") : GameText.Get("WalkBackpack.Grid.HandLabel.2")) : (right ? GameText.Get("WalkBackpack.Grid.HandLabel.3") : "");

        internal const string InstanceSlot = "@held-instance/";
    }
}
