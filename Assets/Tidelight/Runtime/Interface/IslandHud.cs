using UnityEngine;
using UnityEngine.UIElements;

namespace Tidelight
{
    // Binds the scene document. A missing or disabled view must not stop the simulation.
    [DisallowMultipleComponent]
    public sealed class IslandHud : MonoBehaviour
    {
        IslandPlay session;
        Island data;
        Label date, time, wallet;
        int minute = -1, day = -1, money = -1, weather = -1;

        internal void Initialize(IslandPlay owner, Island model, VisualElement root)
        {
            session = owner;
            data = model;
            date = root.Q<Label>("date");
            time = root.Q<Label>("time");
            wallet = root.Q<Label>("wallet");
            minute = day = money = weather = -1;
        }

        void LateUpdate()
        {
            if (!session || !session.Ready) return;
            int now = (int)(data.hour * 60);
            if (now != minute)
            {
                minute = now;
                time.text = $"{minute/60:00}:{minute%60:00}";
            }
            if (data.day != day || data.weather != weather)
            {
                day = data.day;
                weather = data.weather;
                date.text = $"第 {day} 天   {session.Weather}";
            }
            if (data.money != money)
            {
                money = data.money;
                wallet.text = money.ToString("N0");
            }
            session.TickFeed();
            session.RefreshBelt();
            session.PresentNavigation();
            session.PresentCoralIndicators();
            if (session.PanelOpen || session.IsBuilding) return;
            if (session.InWater) session.DiveHud(session.OnDivePlacement);
            else if (!session.IsBuilding) session.Refresh();
        }
    }
}
