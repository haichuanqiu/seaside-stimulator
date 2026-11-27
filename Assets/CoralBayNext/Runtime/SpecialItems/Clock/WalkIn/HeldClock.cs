using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HeldClock : WalkHeldItem
    {
        [SerializeField, Range(1, 60)] int minutesPerStep = 10;
        [SerializeField] Text readout;
        [SerializeField] RectTransform hourHand, minuteHand;
        public override bool AnimateInHand => true;
        public override HandAction Actions => HandAction.Scroll;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            var clock = island.DayNight;
            if (clock == null) return HandAction.None;
            float wheel = input.scroll;
            if (input.Has(HandAction.Scroll))
            {
                // Input System can report normalized steps or native Windows wheel units.
                float steps = Mathf.Abs(wheel) >= 120 ? wheel / 120f : Mathf.Sign(wheel);
                clock.SetHour(Mathf.Repeat(clock.Hour + steps * minutesPerStep / 60f, 24));
                GetComponent<WalkHandPresentation>()?.Act();
            }
            hourHand.localRotation = Quaternion.Euler(0, 0, -clock.Hour * 30f);
            minuteHand.localRotation = Quaternion.Euler(0, 0, -clock.Hour * 360f);
            int minutes = Mathf.FloorToInt(clock.Hour * 60) % 1440;
            readout.text = $"{minutes / 60:00}:{minutes % 60:00}";
            return HandAction.Scroll;
        }
    }
}
