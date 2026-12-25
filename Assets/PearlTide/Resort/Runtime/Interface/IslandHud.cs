using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        internal bool WatchEquipped => held==Item.Watch && Looking;
        static bool TouchMode => PearlTide.Presentation.IslandPointer.Mobile;
        VisualElement touchBag, pinnedTask, hudScreen;

        void BindTouchHud()
        {
            hudScreen=ui.Q("screen");
            pinnedTask=ui.Q("pinnedTask");
            touchBag=ui.Q("touchBag");
            Bind("touchBag",()=>{if(CanTapBag)OpenBag();});
            Bind("watchEarlier",()=>AdjustWatch(-120));
            Bind("watchLater",()=>AdjustWatch(120));
            pinnedTask.RegisterCallback<ClickEvent>(_=>{
                if(!TouchMode || !Ready || Occupied || MenuVisible)return;
                if(data.Level<2)FollowGuide();
                else Panel(3);
            });
        }

        void UpdateTouchHud()
        {
            bool touch=TouchMode;
            hudScreen.EnableInClassList("touch",touch);
            touchBag.style.display=CanTapBag ? DisplayStyle.Flex : DisplayStyle.None;
            if(Leading || touch && UsingFacility)Show("pocketWatch",false);
            var pick=touch && !Occupied && !MenuVisible ? PickingMode.Position : PickingMode.Ignore;
            if(pinnedTask.pickingMode!=pick)pinnedTask.pickingMode=pick;
        }

        bool CanTapBag => !Leading && TouchMode && !building && !modal && !Scrubbing && !UsingFacility && !MenuVisible;

        void AdjustWatch(float wheel)
        {
            if(!WatchEquipped || diving || UsingFacility || wheel==0)return;
            float steps=Mathf.Abs(wheel)>=120?wheel/120f:Mathf.Sign(wheel);
            if(steps>0)simulation.AdvanceHours(steps/6f);
            else data.hour=Mathf.Max(0,data.hour+steps/6f);
        }

        internal void ReadWatch(in PlayerInputFrame input)
        {
            Show("pocketWatch",input.Watch);
            if(!input.Watch)return;
            AdjustWatch(input.WatchScroll);
            ui.Q("watchHour").style.rotate=new Rotate(Angle.Degrees(data.hour*30));
            ui.Q("watchMinute").style.rotate=new Rotate(Angle.Degrees(data.hour*360));
        }
    }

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
