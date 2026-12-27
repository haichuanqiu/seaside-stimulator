using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class IslandWalkPlayerFacilitiesController
    {
        readonly IslandWalkPlayer _owner;
        internal IslandWalkPlayerFacilitiesController(IslandWalkPlayer _owner) => this._owner = _owner;

        bool holdToOpen;
        WalkPromptLayout facilityLayout;
        Vector3 seatEntry;

        internal void LeaveSeat()
        {
            if (_owner.seat && _owner.seat.PlayerExit is Vector3 waterExit) seatEntry = waterExit;
            if (_owner.seat) _owner.seat.Release(_owner);
            _owner.seat = null;
            _owner.transform.position = seatEntry;
            _owner.body.enabled = true;
            _owner.vertical = 0;
        }

        internal void ClearOpeningAim()
        {
            _owner.heldOpening = _owner.aimedOpening = null;
        }

        internal bool UseFacilities(bool interact, bool held, bool jump, Vector3 movement, float dt)
        {
            if (!IslandWalkPlayer.ReferenceEquals(_owner.seat, null))
            {
                if (!_owner.seat || interact || jump || _owner.seat.Step(_owner, movement, dt)) LeaveSeat();
                else _owner.transform.position = _owner.seat.UsePosition;
                return true;
            }
            var displayed = _owner.aimedSeat;
            var ray = _owner.Aim;
            _owner.aimedSeat = Physics.Raycast(ray, out var hit, 3.5f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? hit.collider.GetComponentInParent<WalkFacility>() : null;
            float limit = hit.collider ? hit.distance : 3.5f;
            foreach (var item in ResidentItem.Items)
            {
                if (!(item is IWalkFacilityAim area) || !(item is WalkFacility berth) || !berth.AvailableTo(_owner) ||
                    Vector3.Distance(_owner.transform.position, berth.UsePosition) > berth.Reach ||
                    !area.RaycastUseArea(ray, limit, out var contact)) continue;
                _owner.aimedSeat = berth;
                limit = contact.distance;
            }
            if (_owner.aimedSeat && (!_owner.aimedSeat.UseWhenAimed || !_owner.aimedSeat.AvailableTo(_owner) ||
                Vector3.Distance(_owner.transform.position, _owner.aimedSeat.UsePosition) > _owner.aimedSeat.Reach)) _owner.aimedSeat = null;
            // A casement moves when its sash is touched. Glass in front of a curtain only blocks the ray.
            _owner.aimedOpening = !_owner.aimedSeat && hit.collider ? hit.collider.GetComponentInParent<WalkCasementWindow>() : null;
            var opening = WalkWindowOpening.AimAtOpening(ray, limit);
            if (opening)
            {
                _owner.aimedOpening = opening;
                _owner.aimedSeat = null;
            }
            if (!held || _owner.heldOpening != _owner.aimedOpening) _owner.heldOpening = null;
            if (interact && _owner.aimedOpening)
            {
                _owner.heldOpening = _owner.aimedOpening;
                holdToOpen = _owner.heldOpening.OpenNext;
            }
            if (_owner.heldOpening && held) _owner.heldOpening.MoveWhileHeld(holdToOpen, dt);
            if (!_owner.aimedSeat || _owner.aimedSeat != displayed || !interact || !_owner.aimedSeat.Begin(_owner, _owner.transform.position)) return false;
            seatEntry = _owner.transform.position;
            _owner.seat = _owner.aimedSeat;
            _owner.aimedSeat = null;
            _owner.body.enabled = false;
            _owner.Deck.Release();
            _owner.ExitWater();
            _owner.transform.position = _owner.seat.UsePosition;
            return true;
        }

        internal void UpdateFacilityPrompt()
        {
            if (_owner.heldOpening || (!_owner.aimedOpening && (!_owner.aimedSeat || !_owner.aimedSeat.AvailableTo(_owner))) || _owner.seat || _owner.slide || _owner.Paused || _owner.MenuOpen || _owner.climbPhase!=0)
            {
                if (_owner.facilityPrompt) _owner.facilityPrompt.gameObject.SetActive(false);
                return;
            }
            if (!_owner.facilityPrompt) CreateFacilityPrompt();
            var anchor = _owner.aimedOpening ? _owner.aimedOpening.transform.position : _owner.aimedSeat.UsePosition + Vector3.up * .62f;
            var screen = _owner.view.WorldToScreenPoint(anchor + _owner.view.transform.right * .35f);
            _owner.facilityPrompt.gameObject.SetActive(screen.z > 0);
            if (screen.z <= 0) return;
            var area = WalkPromptLayout.VisibleArea(_owner.view);
            var action = _owner.aimedOpening ? _owner.aimedOpening.Action : _owner.aimedSeat.UseAction;
            facilityLayout.Fit(action, area, 320);
            facilityLayout.Place(screen, Vector2.zero, area);
        }

        void CreateFacilityPrompt()
        {
            var canvas = _owner.backpack ? _owner.backpack.GetComponent<Canvas>() : null;
            if (!canvas)
            {
                canvas = new GameObject("Walk interaction overlay", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.transform.SetParent(_owner.transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var root = new GameObject("Facility action", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            _owner.facilityPrompt = (RectTransform)root.transform;
            _owner.facilityPrompt.SetParent(canvas.transform, false);
            _owner.facilityPrompt.pivot = new Vector2(0, .5f);
            var background = root.GetComponent<UnityEngine.UI.Image>();
            background.sprite = Resources.Load<Sprite>("PearlTide/InteractionPlate");
            background.type = UnityEngine.UI.Image.Type.Sliced;
            background.color = new Color32(30, 58, 63, 248);
            var key = new GameObject("Keycap", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            var cap = key.rectTransform;
            cap.SetParent(_owner.facilityPrompt, false);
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
            facilityAction.rectTransform.SetParent(_owner.facilityPrompt, false);
            facilityAction.font = IslandUIFont.Display;
            facilityAction.fontSize = 18;
            facilityAction.alignment = TextAnchor.MiddleCenter;
            facilityAction.color = new Color32(255, 247, 228, 255);
            facilityAction.raycastTarget = false;
            facilityLayout = new WalkPromptLayout(facilityAction, 35, 12);
        }
    }
}
