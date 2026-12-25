using System;
using UnityEngine;

namespace PearlResort
{
    // The only owner of calendar advancement. No input, camera or UI dependencies.
    internal sealed class IslandSimulation
    {
        readonly Island island;
        readonly Func<int> chooseWeather;
        public event Action<bool,int> DayChanged;
        public event Action Dawn;
        public int ReefDay => Math.Max(1, island.hour < 6 ? island.day - 1 : island.day);

        public IslandSimulation(Island island, Func<int> chooseWeather)
        {
            this.island = island;
            this.chooseWeather = chooseWeather;
        }

        public void AdvanceHours(float hours)
        {
            if (hours <= 0) return;
            island.hour += hours;
            while (island.hour >= 24) StartDay(false, island.hour - 24);
            if (ReefDay > island.reef.dawn) Dawn?.Invoke();
        }

        public void Sleep() => StartDay(true, 7);

        void StartDay(bool slept, float hour)
        {
            int tide = island.echoes;
            island.AdvanceDay(chooseWeather());
            island.hour = hour;
            if (slept && ReefDay > island.reef.dawn) Dawn?.Invoke();
            DayChanged?.Invoke(slept, tide);
        }
    }
}
