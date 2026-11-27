namespace CoralBayNext.Presentation
{
    // Called while an empty hand is aimed at this object's collider.
    internal interface IWalkPickup
    {
        HandAction TryPickup(WalkBackpack bag, HandInput input);
    }
}