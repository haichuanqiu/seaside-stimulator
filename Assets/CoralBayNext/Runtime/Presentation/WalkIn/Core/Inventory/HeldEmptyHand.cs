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
            var pickup = hit.collider.GetComponentInParent<IWalkPickup>();
            return pickup?.TryPickup(bag, input) ?? HandAction.None;
        }
    }
}
