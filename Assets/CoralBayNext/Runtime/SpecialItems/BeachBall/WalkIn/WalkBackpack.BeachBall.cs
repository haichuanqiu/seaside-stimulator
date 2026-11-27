using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        internal WalkBeachBall RightBall => (rightItem as HeldBeachBall)?.Entity;
        internal WalkBeachBall LeftBall => (equipped as HeldBeachBall)?.Entity;

        internal void PackBall(WalkBeachBall ball, int index)
        {
            if (!ball.TryPack(player.transform)) return;
            if (!ball.CaughtFrom) player.PlayAction(WalkMotion.Pickup);
            var held = NewSlotItem<HeldBeachBall>("Held beach ball");
            held.Bind(this, ball);
            quickSlots[index].item = held;
            if (selectedSlot == index) SelectSlot(-1);
            SetRight(index);
        }

        internal void RemovePackedBall(HeldBeachBall held)
        {
            int index = System.Array.FindIndex(quickSlots, slot => slot.item == held);
            if (index < 0) return;
            quickSlots[index].item = null;
            if (equipped == held) equipped = null;
            if (rightItem == held) rightItem = null;
            held.gameObject.SetActive(false);
            Destroy(held.gameObject);
            RefreshSlots();
        }
    }
}
