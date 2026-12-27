using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShoreIslandHudController
    {
        readonly IslandPlay _owner;
        internal ShoreIslandHudController(IslandPlay _owner) => this._owner = _owner;

        VisualElement touchBag, pinnedTask, hudScreen;

        bool CanTapGuide => IslandPlay.TouchMode && _owner.Ready && !_owner.MenuVisible &&
            (!_owner.Occupied || _owner.NurseryGuide && !_owner.PanelOpen);

        internal void BindTouchHud()
        {
            hudScreen=_owner.ui.Q("screen");
            pinnedTask=_owner.ui.Q("pinnedTask");
            touchBag=_owner.ui.Q("touchBag");
            _owner.ShoreUIFeature.Bind("touchBag",()=>{if(_owner.CanTapBag)_owner.OpenBag();});
            _owner.ShoreUIFeature.Bind("watchEarlier",()=>AdjustWatch(-120));
            _owner.ShoreUIFeature.Bind("watchLater",()=>AdjustWatch(120));
            pinnedTask.RegisterCallback<ClickEvent>(_=>{
                if(!CanTapGuide)return;
                _owner.ShoreUIFeature.Panel(3);
            });
        }

        internal void UpdateTouchHud()
        {
            bool touch=IslandPlay.TouchMode;
            hudScreen.EnableInClassList("touch",touch);
            touchBag.style.display=_owner.CanTapBag ? DisplayStyle.Flex : DisplayStyle.None;
            if(_owner.Leading || touch && _owner.UsingFacility)_owner.ShoreUIFeature.Show("pocketWatch",false);
            var pick=CanTapGuide ? PickingMode.Position : PickingMode.Ignore;
            if(pinnedTask.pickingMode!=pick)pinnedTask.pickingMode=pick;
        }

        internal void AdjustWatch(float wheel)
        {
            if(!_owner.WatchEquipped || _owner.diving || _owner.UsingFacility || wheel==0)return;
            float steps=Mathf.Abs(wheel)>=120?wheel/120f:Mathf.Sign(wheel);
            if(steps>0)_owner.simulation.AdvanceHours(steps/6f);
            else _owner.data.hour=Mathf.Max(0,_owner.data.hour+steps/6f);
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
            if (!session || !session.Ready || session.OnOuting || session.Paddling) return;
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
            if (session.PanelOpen) return;
            if (session.InWater) session.DiveHud(session.OnDivePlacement);
            else session.Refresh();
        }
    }
}
