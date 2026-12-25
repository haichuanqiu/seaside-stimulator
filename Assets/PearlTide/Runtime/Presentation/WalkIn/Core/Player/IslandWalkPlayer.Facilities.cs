using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        WalkFacility seat, aimedSeat;
        WalkWindowOpening aimedOpening, heldOpening;
        bool holdToOpen;
        internal bool HasFacilityAction => aimedSeat || aimedOpening;
        internal bool FacilityUsesHands => seat && seat.UsesHands;
        internal WalkAvatar VisibleAvatar => ThirdPerson && cameraDistance > .48f ? avatar : null;
        internal RectTransform VisibleFacilityPrompt => facilityPrompt && facilityPrompt.gameObject.activeInHierarchy ? facilityPrompt : null;

        RectTransform facilityPrompt;
        WalkPromptLayout facilityLayout;
        Vector3 seatEntry;
        public string FacilityControls => seat ? seat.Controls : null;

        internal void PresentTouchControls(TouchOverlay touch, bool visit)
        {
            if (slide || climbPhase!=0) return;
            if (seat)
            {
                touch.ShowStick();
                touch.Show(TouchAction.Interact,"起身");
                return;
            }
            touch.Walk(IsSwimming,IsDiving);
            if (visit) touch.Show(TouchAction.Return);
            if (HasFacilityAction || heldOpening) touch.Show(TouchAction.Interact,"互动");
            if (!backpack) return;
            if (backpack.TouchBagAvailable) touch.Show(TouchAction.Bag);
            var actions=backpack.ActiveActions;
            if ((actions & HandAction.Shutter)!=0) touch.Show(TouchAction.Use,"拍照");
            else if ((actions & HandAction.Primary)!=0) touch.Show(TouchAction.Use,"使用");
        }

        void LeaveSeat()
        {
            if (seat && seat.PlayerExit is Vector3 waterExit) seatEntry = waterExit;
            if (seat) seat.Release(this);
            seat = null;
            transform.position = seatEntry;
            body.enabled = true;
            vertical = 0;
        }

        void ClearOpeningAim()
        {
            heldOpening = aimedOpening = null;
        }

        bool UseFacilities(bool interact, bool held, bool jump, Vector3 movement, float dt)
        {
            if (!ReferenceEquals(seat, null))
            {
                if (!seat || interact || jump || seat.Step(this, movement, dt)) LeaveSeat();
                else transform.position = seat.UsePosition;
                return true;
            }
            var displayed = aimedSeat;
            var ray = Aim;
            aimedSeat = Physics.Raycast(ray, out var hit, 3.5f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? hit.collider.GetComponentInParent<WalkFacility>() : null;
            float limit = hit.collider ? hit.distance : 3.5f;
            foreach (var item in ResidentItem.Items)
            {
                if (!(item is IWalkFacilityAim area) || !(item is WalkFacility berth) || !berth.AvailableTo(this) ||
                    Vector3.Distance(transform.position, berth.UsePosition) > berth.Reach ||
                    !area.RaycastUseArea(ray, limit, out var contact)) continue;
                aimedSeat = berth;
                limit = contact.distance;
            }
            if (aimedSeat && (!aimedSeat.UseWhenAimed || !aimedSeat.AvailableTo(this) ||
                Vector3.Distance(transform.position, aimedSeat.UsePosition) > aimedSeat.Reach)) aimedSeat = null;
            // A casement moves when its sash is touched. Glass in front of a curtain only blocks the ray.
            aimedOpening = !aimedSeat && hit.collider ? hit.collider.GetComponentInParent<WalkCasementWindow>() : null;
            var opening = WalkWindowOpening.AimAtOpening(ray, limit);
            if (opening)
            {
                aimedOpening = opening;
                aimedSeat = null;
            }
            if (!held || heldOpening != aimedOpening) heldOpening = null;
            if (interact && aimedOpening)
            {
                heldOpening = aimedOpening;
                holdToOpen = heldOpening.OpenNext;
            }
            if (heldOpening && held) heldOpening.MoveWhileHeld(holdToOpen, dt);
            if (!aimedSeat || aimedSeat != displayed || !interact || !aimedSeat.Begin(this, transform.position)) return false;
            seatEntry = transform.position;
            seat = aimedSeat;
            aimedSeat = null;
            body.enabled = false;
            movingVessel = null;
            ExitWater();
            transform.position = seat.UsePosition;
            return true;
        }

        void UpdateFacilityPrompt()
        {
            if (heldOpening || (!aimedOpening && (!aimedSeat || !aimedSeat.AvailableTo(this))) || seat || slide || Paused || MenuOpen || climbPhase!=0)
            {
                if (facilityPrompt) facilityPrompt.gameObject.SetActive(false);
                return;
            }
            if (!facilityPrompt) CreateFacilityPrompt();
            var anchor = aimedOpening ? aimedOpening.transform.position : aimedSeat.UsePosition + Vector3.up * .62f;
            var screen = view.WorldToScreenPoint(anchor + view.transform.right * .35f);
            facilityPrompt.gameObject.SetActive(screen.z > 0);
            if (screen.z <= 0) return;
            var area = WalkPromptLayout.VisibleArea(view);
            var action = aimedOpening ? aimedOpening.Action : aimedSeat.UseAction;
            facilityLayout.Fit(action, area, 320);
            facilityLayout.Place(screen, Vector2.zero, area);
        }

        void CreateFacilityPrompt()
        {
            var canvas = backpack ? backpack.GetComponent<Canvas>() : null;
            if (!canvas)
            {
                canvas = new GameObject("Walk interaction overlay", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.transform.SetParent(transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var root = new GameObject("Facility action", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            facilityPrompt = (RectTransform)root.transform;
            facilityPrompt.SetParent(canvas.transform, false);
            facilityPrompt.pivot = new Vector2(0, .5f);
            var background = root.GetComponent<UnityEngine.UI.Image>();
            background.sprite = Resources.Load<Sprite>("PearlTide/InteractionPlate");
            background.type = UnityEngine.UI.Image.Type.Sliced;
            background.color = new Color32(30, 58, 63, 248);
            var key = new GameObject("Keycap", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            var cap = key.rectTransform;
            cap.SetParent(facilityPrompt, false);
            cap.anchorMin = cap.anchorMax = cap.pivot = new Vector2(0, .5f);
            cap.anchoredPosition = new Vector2(4, 0);
            cap.sizeDelta = new Vector2(24, 22);
            key.sprite = Resources.Load<Sprite>("PearlTide/WalkKeycap");
            key.type = UnityEngine.UI.Image.Type.Sliced;
            key.color = new Color32(249, 225, 183, 255);
            key.raycastTarget = false;
            var letter = new GameObject("Key", typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            letter.rectTransform.SetParent(cap, false);
            letter.rectTransform.anchorMin = Vector2.zero;
            letter.rectTransform.anchorMax = Vector2.one;
            letter.rectTransform.offsetMin = letter.rectTransform.offsetMax = Vector2.zero;
            letter.font = IslandUIFont.Display;
            letter.fontSize = 15;
            letter.alignment = TextAnchor.MiddleCenter;
            letter.color = new Color32(25, 54, 55, 255);
            letter.text = "F";
            letter.raycastTarget = false;
            background.raycastTarget = false;
            var facilityAction = new GameObject("Action", typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            facilityAction.rectTransform.SetParent(facilityPrompt, false);
            facilityAction.font = IslandUIFont.Display;
            facilityAction.fontSize = 18;
            facilityAction.alignment = TextAnchor.MiddleCenter;
            facilityAction.color = new Color32(255, 247, 228, 255);
            facilityAction.raycastTarget = false;
            facilityLayout = new WalkPromptLayout(facilityAction, 35, 12);
        }
    }
}
