using System.Collections.Generic;
using UnityEngine;

namespace Tidelight
{
    // The list shown last frame is also the list F acts on. Never substitute another
    // target if the displayed guest walks away or a pickup disappears before the press.
    internal sealed class NearbyInteractions
    {
        internal readonly struct Option
        {
            public readonly Collectible pickup;
            public readonly Plot plot;
            public readonly Booking guest;
            public readonly float distance;
            public object Target => (object)pickup ?? (object)plot ?? guest;

            public Option(float distance, Collectible pickup = null, Plot plot = null, Booking guest = null)
            {
                this.distance = distance;
                this.pickup = pickup;
                this.plot = plot;
                this.guest = guest;
            }
        }

        readonly List<Option> options = new();
        readonly Island island;
        readonly PickupRange sensor;
        object pinned;
        public int Index { get; private set; }
        public int Count => options.Count;
        public Option this[int index] => options[index];

        public NearbyInteractions(Island island, PickupRange sensor)
        {
            this.island = island;
            this.sensor = sensor;
        }

        public void Scroll(float delta)
        {
            if (Count < 2 || delta == 0) return;
            Index = (Index + (delta > 0 ? -1 : 1) + Count) % Count;
            pinned = options[Index].Target;
        }

        bool Available(Option option, Vector3 feet, bool swimming, bool submerged)
        {
            var item = option.pickup;
            if (item)
                return item.isActiveAndEnabled && (item.transform.position - sensor.transform.position).sqrMagnitude < 7.4f &&
                    (item.reef != null ? submerged && island.reef.sites.Contains(item.reef)
                                      : !swimming && island.plots.Contains(item.shell));
            if (swimming) return false;
            var guest = option.guest;
            if (guest != null)
                return guest.phase >= Stay.Arriving && !guest.sleeping &&
                    (guest.position - feet).sqrMagnitude <= 2.6f * 2.6f;
            var plot = option.plot;
            if (plot == null) return false;
            if (plot.kind == Kind.Home) return plot.cabin != null && plot.cabin.AtBed(feet);
            return plot.Plant && plot.Mature && !plot.harvested && (plot.position - feet).sqrMagnitude <= 2.6f * 2.6f;
        }

        public bool TrySelect(Vector3 feet, bool swimming, bool submerged, out Option option)
        {
            option = Count == 0 ? default : options[Index];
            if (!Available(option, feet, swimming, submerged)) return false;
            if (option.guest != null) return island.bookings.Contains(option.guest);
            return option.plot == null || island.plots.Contains(option.plot);
        }

        public void Refresh(Vector3 feet, bool swimming, bool submerged, bool enabled)
        {
            options.Clear();
            Index = 0;
            if (!enabled) { pinned = null; return; }
            sensor.nearby.RemoveAll(item => !item);
            foreach (var item in sensor.nearby)
            {
                var option = new Option((item.transform.position - sensor.transform.position).sqrMagnitude, pickup: item);
                if (Available(option, feet, swimming, submerged)) options.Add(option);
            }
            if (!swimming)
            {
                foreach (var plot in island.plots)
                {
                    if (plot.kind != Kind.Home && !plot.Plant) continue;
                    var option = new Option((plot.position - feet).sqrMagnitude, plot: plot);
                    if (Available(option, feet, false, false)) options.Add(option);
                }
                foreach (var guest in island.bookings)
                {
                    var option = new Option((guest.position - feet).sqrMagnitude, guest: guest);
                    if (Available(option, feet, false, false)) options.Add(option);
                }
            }
            // Keep loose items together for consecutive pickups. Preserve an explicit
            // wheel selection by identity, even when a moving visitor changes rank.
            if (Count > 1) options.Sort(Compare);
            if (pinned == null) return;
            for (int i = 0; i < Count; i++)
                if (ReferenceEquals(options[i].Target, pinned)) { Index = i; return; }
            pinned = null;
        }

        static int Compare(Option a, Option b)
        {
            if ((a.pickup != null) != (b.pickup != null)) return a.pickup != null ? -1 : 1;
            return a.distance.CompareTo(b.distance);
        }
    }
}
