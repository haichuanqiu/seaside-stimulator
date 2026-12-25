namespace PearlResort
{
    // Owns a single interaction, not the clock or the lifetime of any scene objects.
    internal sealed class CoralCleaning
    {
        public Reef Site { get; private set; }
        public Plug Plug { get; private set; }
        public float Progress { get; private set; }
        public bool Active => Site != null;

        public bool Start(Reef site, Plug plug, int day)
        {
            if (Active || site == null || !site.Dirty(day)) return false;
            if (plug == null || !site.plugs.Contains(plug) || !plug.Dirty(day)) return false;
            Site = site;
            Plug = plug;
            Progress = 0;
            return true;
        }

        public bool Advance(float fraction)
        {
            if (!Active) return false;
            Progress = System.Math.Min(1f, Progress + fraction);
            return Progress >= 1;
        }

        public bool Commit(ReefGarden garden)
        {
            if (!Active || Progress < 1) return false;
            bool cleaned = garden.sites.Contains(Site) && garden.Clean(Site, garden.dawn, Plug);
            Reset();
            return cleaned;
        }

        public void Reset()
        {
            Site = null;
            Plug = null;
            Progress = 0;
        }
    }
}
