using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HeldBeachBall : WalkHeldItem
    {
        internal WalkBeachBall Entity { get; private set; }
        WalkBackpack bag;

        internal void Bind(WalkBackpack owner, WalkBeachBall ball)
        {
            bag = owner;
            Entity = ball;
            var image = gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = ball.icon;
        }

        public override HandAction Actions => HandAction.Primary;
        public override bool ShowsAim => true;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            bag.ShowHandHint("沙滩球  ·  点击投掷");
            if (input.primaryPressed)
            {
                if (Entity && Entity.Throw(bag.Walker.ViewCamera, bag.Walker.transform))
                    bag.RemovePackedBall(this);
                else bag.ShowHandHint("前方空间不足");
            }
            return Actions;
        }
    }
}
