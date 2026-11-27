using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HeldInspirationCamera : WalkHeldItem
    {
        InspirationPanel panel;
        InspirationDefinition assignment;
        PhotoTaskChecker checker;
        float nextRefresh;

        public void Bind(InspirationPanel owner, InspirationDefinition task, PhotoTaskChecker conditions)
        {
            panel = owner;
            assignment = task;
            checker = conditions;
            nextRefresh = 0;
        }

        public bool Evaluate(Camera view) => checker && view && checker.Evaluate(view);

        void LateUpdate()
        {
            if (!checker || !checker.isActiveAndEnabled || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .2f;
            Evaluate(Camera.main);
        }

        public override bool AnimateInHand => true;
        public override HandAction Actions => HandAction.Cancel | HandAction.Shutter;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            if (!panel || !assignment) return HandAction.None;
            if (input.Has(HandAction.Cancel)) panel.CancelAssignment(assignment);
            else if (input.Has(HandAction.Shutter))
            {
                GetComponent<WalkHandPresentation>()?.Act();
                panel.UseShutter(assignment);
            }
            return HandAction.Cancel | HandAction.Shutter;
        }
    }
}
