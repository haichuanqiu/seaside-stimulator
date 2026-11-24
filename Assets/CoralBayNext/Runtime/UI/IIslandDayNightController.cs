using UnityEngine;

namespace CoralBayNext.Presentation
{
    [System.Flags]
    public enum IslandClockPause
    {
        Manual = 1,
        Building = 2,
        Photography = 4
    }

    public interface IIslandDayNightController
    {
        float Hour { get; }
        Light Sun { get; }
        Light Moon { get; }
        bool IsPaused { get; }
        void SetHour(float hour);
        void SetPaused(bool paused, IslandClockPause reason = IslandClockPause.Manual);
    }

    public interface IIslandDayNightEnvironment
    {
        IIslandDayNightController DayNight { get; }
        void ActivateLighting();
        void DeactivateLighting();
    }
}
