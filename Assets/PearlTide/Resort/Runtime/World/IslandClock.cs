using UnityEngine;

namespace PearlResort
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-200)]
    public sealed class IslandClock : MonoBehaviour
    {
        [SerializeField, Min(0)] float hoursPerSecond = .04f;
        IslandPlay owner;
        IslandSimulation calendar;

        internal void Initialize(IslandPlay session, IslandSimulation simulation)
        {
            owner = session;
            calendar = simulation;
        }

        void Update()
        {
            if (owner && owner.Ready && !owner.SimulationPaused)
                calendar.AdvanceHours(Time.deltaTime * hoursPerSecond);
        }
    }
}
