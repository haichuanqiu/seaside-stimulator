using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        WalkFacility seat, aimedSeat;
        internal bool HasFacilityAction => aimedSeat;
        internal bool FacilityUsesHands => seat && seat.UsesHands;
        internal WalkAvatar VisibleAvatar => ThirdPerson && cameraDistance > .48f ? avatar : null;
        internal RectTransform VisibleFacilityPrompt => facilityPrompt && facilityPrompt.gameObject.activeInHierarchy ? facilityPrompt : null;

        RectTransform facilityPrompt;
        WalkPromptLayout facilityLayout;
        public SuspendedSeat SeatHammock => seat as SuspendedSeat;
        Vector3 seatEntry;
        public string HammockHint => seat ? seat.Controls : null;

        void LeaveSeat()
        {
            if (seat && seat.PlayerExit is Vector3 waterExit) seatEntry = waterExit;
            if (seat) seat.Release(this);
            seat = null;
            transform.position = seatEntry;
            body.enabled = true;
            vertical = 0;
        }

        bool UseSeat(bool interact, bool jump, Vector3 movement, float dt)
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
            if (!aimedSeat || aimedSeat != displayed || !interact || !aimedSeat.Begin(this, transform.position)) return false;
            seatEntry = transform.position;
            seat = aimedSeat;
            aimedSeat = null;
            body.enabled = false;
            movingVessel = null;
            IsSwimming = false;
            transform.position = seat.UsePosition;
            return true;
        }

        void UpdateFacilityPrompt()
        {
            if (!aimedSeat || seat || slide || Paused || MenuOpen || !aimedSeat.AvailableTo(this))
            {
                if (facilityPrompt) facilityPrompt.gameObject.SetActive(false);
                return;
            }
            if (!facilityPrompt) CreateFacilityPrompt();
            var screen = view.WorldToScreenPoint(aimedSeat.UsePosition + Vector3.up * .62f + view.transform.right * .35f);
            facilityPrompt.gameObject.SetActive(screen.z > 0);
            if (screen.z <= 0) return;
            var area = WalkPromptLayout.VisibleArea(view);
            facilityLayout.Fit("[F]  " + aimedSeat.UseAction, area, 320);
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
            background.color = new Color32(25, 59, 60, 235);
            background.raycastTarget = false;
            var facilityAction = new GameObject("Action", typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            facilityAction.rectTransform.SetParent(facilityPrompt, false);
            facilityAction.font = IslandUIFont.Display;
            facilityAction.fontSize = 18;
            facilityAction.alignment = TextAnchor.MiddleCenter;
            facilityAction.color = new Color32(255, 239, 206, 255);
            facilityAction.raycastTarget = false;
            facilityLayout = new WalkPromptLayout(facilityAction);
        }
    }
}
