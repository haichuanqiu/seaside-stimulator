using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HeldEmptyHand : WalkHeldItem
    {
        WalkBackpack bag;

        internal void Bind(WalkBackpack owner)
        {
            bag = owner;
        }

        public override HandAction Actions => HandAction.Primary;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            if (!Physics.Raycast(bag.Aim, out var hit, 3.5f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)) return HandAction.None;
            var ball = hit.collider.GetComponentInParent<WalkBeachBall>();
            if (!ball || !ball.GetComponentInParent<NodeView>()) return HandAction.None;
            var index = bag.FreeBallSlot();
            bag.ShowPickupHint(index < 0 ? "快捷栏已满" : "点击拿起沙滩球");
            if (index < 0) return HandAction.None;
            if (input.primaryPressed) bag.PackBall(ball, index);
            return Actions;
        }
    }
}
