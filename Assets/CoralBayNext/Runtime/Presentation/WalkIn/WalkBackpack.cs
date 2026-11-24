using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class WalkBackpack : MonoBehaviour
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
        [SerializeField, Range(0,4)] int selectedSlot = 1;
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
            emptyHand.onClick.AddListener(() => SelectFromBag(null));
            foreach (var slot in slots)
            {
                var item = slot.item;
                slot.button.onClick.AddListener(() => SelectFromBag(item));
            }
            cameraButton.onClick.AddListener(() => { Close(); SetRight(CameraSlot); });
            SelectSlot(selectedSlot);
        }
        public void Bind(IslandController owner) => island = owner;

        void SelectFromBag(WalkHeldItem item)
        {
            int index = System.Array.FindIndex(quickSlots, slot => slot.item == item);
            if (index < 0)
            {
                index = selectedSlot >= 0 && selectedSlot != CameraSlot ? selectedSlot : 0;
                quickSlots[index].item = item;
            }
            SelectSlot(index);
            Close();
        }

        void SelectSlot(int index)
        {
            if (equipped) equipped.gameObject.SetActive(false);
            selectedSlot = index;
            equipped = quickSlots[index].item;
            if (equipped && equipped == rightItem) SetRight(-1);
            PositionInHand(equipped, true);
            RefreshSlots();
        }

        void RefreshSlots()
        {
            handHint.text = !unlocked ? "5 拿起 / 收起任务相机" : taskCamera ? "1–5 右手    Shift+1–4 左手    5 拿起 / 收起相机" : "1–5 右手    Shift+1–5 左手";
            for (int i = 0; i < quickSlots.Length; i++)
            {
                var slot = quickSlots[i];
                var entry = System.Array.Find(slots, candidate => candidate.item == slot.item);
                bool cameraSlot = taskCamera && i == CameraSlot;
                slot.icon.sprite = cameraSlot ? rightCamera.GetComponent<Image>().sprite : entry.icon;
                slot.icon.enabled = slot.icon.sprite && (unlocked || cameraSlot);
                slot.selection.GetComponent<Image>().color = i == rightSlot ? new Color32(236, 188, 107, 255) : new Color32(99, 200, 184, 255);
                slot.selection.SetActive((equipped && !cameraSlot && i == selectedSlot) || (rightItem && i == rightSlot));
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
                panel.SetActive(true);
                hotbar.SetActive(false);
                if (rightItem) rightItem.gameObject.SetActive(false);
                shortcut.SetActive(false);
                if (equipped) equipped.gameObject.SetActive(false);
                player.SetMenuOpen(true);
            }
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
                return;
            }
            bool available = Available;
            hotbar.SetActive(HandsAvailable && (unlocked || taskCamera));
            bool control = keys != null && (keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed);
            bool left = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            for (int i = 0; i < numberKeys.Length; i++)
            {
                var key = keys?[numberKeys[i]];
                bool pressed = key != null && key.isPressed;
                if (HandsAvailable && !control && !numberHeld[i] && (pressed || (key?.wasPressedThisFrame ?? false)))
                {
                    if (left && unlocked && !(taskCamera && i == CameraSlot)) SelectSlot(i);
                    else if (!left && (unlocked || (taskCamera && i == CameraSlot)))
                        SetRight(CameraInHand && i == CameraSlot ? -1 : i);
                }
                numberHeld[i] = pressed;
            }
            var input = HandInput.Read(ref previousDown);
            shortcut.SetActive(available && !equipped && !rightItem);
            if (equipped)
            {
                equipped.gameObject.SetActive(available);
                if (available) input.actions &= ~equipped.UseFrame(island, input);
            }
            bool rightAvailable = HandsAvailable && (unlocked || CameraInHand);
            if (rightItem)
            {
                rightItem.gameObject.SetActive(rightAvailable);
                if (rightAvailable) rightItem.UseFrame(island, input);
            }
        }
    }
}
