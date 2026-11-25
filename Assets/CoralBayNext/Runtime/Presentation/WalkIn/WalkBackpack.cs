using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack : MonoBehaviour
    {
        [System.Serializable] struct Slot
        {
            public Sprite icon;
            public Button button;
            public WalkHeldItem item;
        }
        [SerializeField] GameObject panel;
        [SerializeField] GameObject shortcut;
        [SerializeField] Button emptyHand;
        [SerializeField] Slot[] slots;
        [System.Serializable] struct QuickSlot
        {
            public WalkHeldItem item;
            public Image icon;
            public GameObject selection;
        }
        [SerializeField] GameObject hotbar;
        [SerializeField] QuickSlot[] quickSlots;
        int selectedSlot = -1;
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
        int rightSlot = -1;
        int CameraSlot => quickSlots.Length - 1;
        [SerializeField] Button cameraButton;
        [SerializeField] Text handHint;
        HeldInspirationCamera taskCamera;
        InspirationPanel assignment;
        bool CameraInHand => taskCamera && rightItem == taskCamera;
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
        [SerializeField] HeldInspirationCamera rightCamera;
        bool hidingHands;
        bool HandsAvailable => !hidingHands && player && !player.MenuOpen && !player.Paused &&
            (!player.PauseShortcutBlocked || CameraInHand);
        bool Available => unlocked && HandsAvailable;

        HandAction previousDown;
        public HeldInspirationCamera EquipCamera(InspirationPanel owner, InspirationDefinition task, PhotoTaskChecker checker, bool draw)
        {
            if (!taskCamera)
            {
                taskCamera = Instantiate(rightCamera, rightCamera.transform.parent);
                taskCamera.Bind(owner, task, checker);
                assignment = owner;
                cameraButton.gameObject.SetActive(true);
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
            cameraButton.gameObject.SetActive(false);
            RefreshSlots();
            SetCaptureHidden(false);
        }

        public void SetCaptureHidden(bool hidden)
        {
            hidingHands = hidden;
            if (aim && hidden) aim.gameObject.SetActive(false);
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
        }

        void SetRight(int index)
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
        void Awake()
        {
            player = GetComponentInParent<IslandWalkPlayer>();
            cameraButton.onClick.AddListener(() => { Close(); SetRight(CameraSlot); });
            SelectSlot(selectedSlot);
        }
        public void Bind(IslandController owner)
        {
            island = owner;
            builder = owner.world.buildingEditor;
            walkCamera = player.ViewCamera;
            RestoreBelt();
            BuildBag();
            emptyRight = NewSlotItem<HeldEmptyHand>("Empty right hand");
            emptyRight.Bind(this);
            RefreshSlots();
        }

        void SelectSlot(int index)
        {
            if (equipped) equipped.gameObject.SetActive(false);
            selectedSlot = index;
            equipped = ItemAt(index);
            if (equipped && equipped == rightItem) SetRight(-1);
            PositionInHand(equipped, true);
            RefreshSlots();
        }

        string slotHint;
        void RefreshSlots()
        {
            slotHint = !unlocked ? "5 拿起 / 收起任务相机" : taskCamera ? "1–5 右手    Shift+1–4 左手    5 拿起 / 收起相机" : "1–5 右手    Shift+1–5 左手";
            handHint.text = slotHint;
            for (int i = 0; i < quickSlots.Length; i++)
            {
                var slot = quickSlots[i];
                var entry = System.Array.Find(slots, candidate => candidate.item == slot.item);
                var build = slot.item as HeldBuildingPreset;
                var ball = slot.item as HeldBeachBall;
                bool cameraSlot = taskCamera && i == CameraSlot;
                slot.icon.sprite = cameraSlot ? rightCamera.GetComponent<Image>().sprite : ball && ball.Entity ? ball.Entity.icon : build ? build.Definition.icon : entry.icon;
                slot.icon.enabled = slot.icon.sprite && (unlocked || cameraSlot);
                bool left = unlocked && !cameraSlot && i == selectedSlot;
                bool right = (unlocked || cameraSlot) && i == rightSlot;
                slot.selection.GetComponent<Image>().color = right ? new Color32(236,188,107,255) : new Color32(99,200,184,255);
                slot.selection.SetActive(left || right);
                if (hotbarHands != null) hotbarHands[i].text = HandLabel(left, right);
            }
        }
        void Close()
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
                OpenBagGrid();
                panel.SetActive(true);
                hotbar.SetActive(false);
                if (rightItem) rightItem.gameObject.SetActive(false);
                shortcut.SetActive(false);
                if (equipped) equipped.gameObject.SetActive(false);
                player.SetMenuOpen(true);
            }
        }
        Camera walkCamera;
        internal IWalkConstruction Builder => builder;
        internal Ray Aim => walkCamera.ViewportPointToRay(new Vector3(.5f,.5f,0));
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
            if (!island || !player) return;
            var keys = Keyboard.current;
            bool down = keys?.eKey.isPressed ?? false;
            bool toggle = !toggleHeld && (down || (keys?.eKey.wasPressedThisFrame ?? false));
            toggleHeld = down;
            if (toggle && unlocked && (Open || HandsAvailable)) { if (CameraInHand) SetRight(-1); Toggle(); return; }
            if (Open)
            {
                if (player.Paused || (keys != null && keys.escapeKey.wasPressedThisFrame)) Close();
                else if (keys != null)
                    for (int i = 0; i < numberKeys.Length; i++)
                        if (keys[numberKeys[i]].wasPressedThisFrame) { AssignBagSlot(i, keys.shiftKey.isPressed); numberHeld[i] = true; break; }
                return;
            }
            bool available = Available;
            handHint.text = player.HammockHint ?? slotHint;
            hotbar.SetActive(HandsAvailable && (unlocked || taskCamera));
            bool control = keys != null && (keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed);
            bool left = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            for (int i = 0; i < numberKeys.Length; i++)
            {
                var key = keys?[numberKeys[i]];
                bool pressed = key != null && key.isPressed;
                if (HandsAvailable && !control && ((key?.wasPressedThisFrame ?? false) || (pressed && !numberHeld[i])))
                {
                    if (left && unlocked && !(taskCamera && i == CameraSlot)) ToggleSlot(i, true);
                    else if (!left && (unlocked || (taskCamera && i == CameraSlot)))
                        ToggleSlot(i, false);
                }
                numberHeld[i] = pressed;
            }
            bool rightAvailable = HandsAvailable && (unlocked || CameraInHand);
            if (aim) aim.gameObject.SetActive(available && ((equipped && equipped.ShowsAim) || (rightItem && rightItem.ShowsAim)));
            shortcut.SetActive(available && !equipped && !rightItem);
            var input = HandInput.Read(ref previousDown);
            var rightHand = rightItem ? rightItem : emptyRight;
            var claimed = Dispatch(rightHand, rightAvailable, input, HandAction.None);
            Dispatch(equipped, available, input, claimed);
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
    }
}
