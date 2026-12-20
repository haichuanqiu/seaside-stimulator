using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HeldBeachBall : WalkHeldItem, IWalkInventoryInstance
    {
        string IWalkInventoryInstance.InventoryName => GameText.Get("HeldBeachBall.InventoryName");
        bool IWalkInventoryInstance.TryReleaseFromInventory()
        {
            if (!Entity) return true;
            var who = bag.Walker.transform;
            var aim = bag.Aim;
            if (Entity.PlaceFromHand(who, aim)) return true;
            // The inviting resident may be directly in front of the player.
            var forward = Vector3.ProjectOnPlane(aim.direction, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = who.forward;
            var side = Vector3.Cross(Vector3.up, forward);
            return Entity.PlaceFromHand(who, new Ray(aim.origin, side)) ||
                Entity.PlaceFromHand(who, new Ray(aim.origin, -side)) ||
                Entity.PlaceFromHand(who, new Ray(aim.origin, -forward));
        }
        public override Sprite ShortcutIcon(Sprite configured) => Entity ? Entity.icon : configured;

        public override float GripRadius => Entity ? Entity.BallRadius : 0f;
        public override bool FaceAimWhileHeld => true;
        internal WalkBeachBall Entity { get; private set; }
        WalkBackpack bag;
        bool windingUp;
        Image image;

        void LateUpdate()
        {
            if (image && bag && bag.Walker)
                image.enabled = !bag.Walker.TryBallCenter(Entity, out _);
        }

        void OnDisable()
        {
            windingUp = false;
            if (image) image.enabled = true;
        }

        internal void Bind(WalkBackpack owner, WalkBeachBall ball)
        {
            bag = owner;
            Entity = ball;
            image = gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = ball.icon;
        }

        public override bool AnimateInHand => true;
        public override HandAction Actions => HandAction.Primary | HandAction.PutDown;
        public override bool ShowsAim => true;

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            bag.ShowHandHint(GameText.Get("HeldBeachBall.UseFrame"));
            if (windingUp) return Actions;
            if (input.Has(HandAction.PutDown))
            {
                if (Entity && Entity.PlaceFromHand(bag.Walker.transform, bag.Aim))
                {
                    bag.Walker.PlayAction(WalkMotion.Pickup, 2.5f);
                    bag.RemovePackedBall(this);
                }
                else bag.ShowHandHint(GameText.Get("HeldBeachBall.UseFrame.2"));
                return Actions;
            }
            if (input.primaryPressed)
            {
                var aim = bag.Aim;
                if (Entity && bag.Walker.ThirdPerson)
                {
                    bag.Walker.PlayBallThrow(aim.direction, bag.LeftBall == Entity);
                    StartCoroutine(ReleaseAfterWindup(aim.direction));
                }
                else if (Entity && Entity.Throw(aim, bag.Walker.transform)) bag.RemovePackedBall(this);
                else bag.ShowHandHint(GameText.Get("HeldBeachBall.UseFrame.2"));
            }
            return Actions;
        }

        System.Collections.IEnumerator ReleaseAfterWindup(Vector3 direction)
        {
            windingUp = true;
            for (float t = 0; t < .28f; t += Time.deltaTime)
            {
                if (bag.Walker.Paused || bag.Walker.MenuOpen) { windingUp = false; yield break; }
                yield return null;
            }
            windingUp = false;
            if (Entity && Entity.Throw(new Ray(bag.Aim.origin,direction),bag.Walker.transform))
                bag.RemovePackedBall(this);
            else bag.ShowHandHint(GameText.Get("HeldBeachBall.UseFrame.2"));
        }
    }
}
