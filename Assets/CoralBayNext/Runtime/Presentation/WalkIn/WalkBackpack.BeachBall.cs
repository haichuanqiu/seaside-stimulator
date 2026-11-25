using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        const string BallSlot = "@beach-ball/";

        internal int FreeBallSlot()
        {
            if (rightSlot >= 0 && !ItemAt(rightSlot)) return rightSlot;
            for (int i = 0; i < quickSlots.Length; i++)
                if (!ItemAt(i)) return i;
            return -1;
        }

        internal void PackBall(WalkBeachBall ball, int index)
        {
            var held = NewSlotItem<HeldBeachBall>("Held beach ball");
            held.Bind(this, ball);
            ball.Pack();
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
