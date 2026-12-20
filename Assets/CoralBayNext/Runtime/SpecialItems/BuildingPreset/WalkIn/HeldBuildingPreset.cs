using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HeldBuildingPreset : WalkHeldItem
    {
        public override Sprite ShortcutIcon(Sprite configured) => Definition.icon;
        internal BuildingDefinition Definition { get; private set; }
        WalkBackpack bag;
        Transform firstMount;
        Vector3 localMount;
        string message;
        float messageUntil;

        internal void Bind(WalkBackpack owner, BuildingDefinition definition)
        {
            bag = owner;
            Definition = definition;
        }

        public override HandAction Actions => HandAction.Primary;
        public override bool ShowsAim => true;
        public override void InterruptUse()
        {
            firstMount = null;
            message = null;
        }
        void OnDisable() => InterruptUse();

        public override HandAction UseFrame(IslandController island, HandInput input)
        {
            if (bag.Builder == null) return HandAction.None;
            if (input.primaryPressed)
            {
                message = bag.Builder.Place(bag.Aim, bag.Walker.transform, Definition, ref firstMount, ref localMount);
                messageUntil = Time.unscaledTime + 2;
            }
            bag.ShowHandHint(message != null && Time.unscaledTime < messageUntil
                ? message : GameText.Get("HeldBuildingPreset.UseFrame"));
            return Actions;
        }
    }
}
