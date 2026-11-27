namespace CoralBayNext.Presentation
{
    public interface ITaggedSource
    {
        bool HasTag(string tag);
    }

    public interface ISurfaceTagSource : ITaggedSource { }

    public enum InteractionReset { WalkEnded, LayoutRestored }

    // Reset live interaction state to the current layout. This may also be called on an inactive object.
    public interface IIslandInteraction
    {
        void ResetInteraction(InteractionReset reason);
    }
}
