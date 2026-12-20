using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HeldHammer : WalkHeldItem
    {
        [SerializeField, Min(.1f)] float holdSeconds = 1f;
        WalkBackpack bag;
        string target, message;
        float started, messageUntil;

        void OnEnable() => bag = GetComponentInParent<WalkBackpack>();
        void OnDisable() { target = null; message = null; }

        public override bool AnimateInHand => true;
        public override HandAction Actions => HandAction.Primary;
        public override bool ShowsAim => true;
        public override void InterruptUse() => target = null;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            if (!bag || bag.Builder == null) return HandAction.None;
            if (!input.Has(HandAction.Primary))
                target = null;
            else if (input.primaryPressed || target != null)
            {
                var aimed = bag.Builder.DemolitionTarget(bag.Aim,bag.Walker.transform,out var name);
                if (input.primaryPressed)
                {
                    target = aimed;
                    started = Time.unscaledTime;
                    if (target != null) GetComponent<WalkHandPresentation>()?.Act();
                    message = null;
                }
                if (target != aimed) target = null;
                if (target != null)
                {
                    float progress = (Time.unscaledTime - started) / holdSeconds;
                    if (progress < 1f)
                    {
                        bag.Builder.HighlightDemolition(target);
                        
                        bag.ShowHandHint(GameText.Format("HeldHammer.UseFrame", name, Mathf.FloorToInt(progress*100)));
                        return HandAction.Primary;
                    }
                    var completed = target;
                    target = null;
                    message = bag.Builder.Demolish(completed);
                    messageUntil = Time.unscaledTime + 1.5f;
                }
            }
            bag.ShowHandHint(message != null && Time.unscaledTime < messageUntil ? message : GameText.Get("HeldHammer.UseFrame.2"));
            return HandAction.Primary;
        }
    }
}
