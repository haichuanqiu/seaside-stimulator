using System;
using PearlTide.Life;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    public interface IHolidayTide
    {
        void SetTide(bool active, Material tide, Material strand);
    }

    internal sealed class IslandGameSessionHolidayController
    {
        readonly IslandGameSession _owner;
        internal IslandGameSessionHolidayController(IslandGameSession _owner) => this._owner = _owner;

        int holidayPage;

        internal void BindHoliday()
        {
            if(!_owner.holiday)throw new InvalidOperationException("缺少旅行手册视图。");
            _owner.holiday.book.SetActive(false);
            _owner.holiday.badge.gameObject.SetActive(false);
            _owner.holiday.grid.gameObject.SetActive(false);
            _owner.holiday.badge.onClick.AddListener(()=>OpenHoliday(_owner.Office.Tutorial?1:0));
            _owner.holiday.close.onClick.AddListener(CloseHoliday);
            _owner.holiday.primary.onClick.AddListener(()=>Act(false));
            _owner.holiday.extra.onClick.AddListener(()=>Act(true));
            if (_owner.build) _owner.holiday.grid.onClick.AddListener(_owner.build.CycleLattice);
            for(int i=0;i<_owner.holiday.tabs.Length;i++)
            {
                int page=i;
                _owner.holiday.tabs[i].onClick.AddListener(()=>OpenHoliday(page));
            }
            if (_owner.build) _owner.build.Permit=Unlocked;
            _owner.ShoreFeature.BindPort();
        }
        internal bool Unlocked(string id)
        {
            if(_owner.flow.IsCreative)return true;
            if(_owner.resort is IShoreRewards shore)
            {
                if(!shore.AllowsConstruction(id))return false;
            }
            else if(id=="lesson-supper")return _owner.Office.DinnerPlan;
            if(id==null||!id.StartsWith("tide-",StringComparison.Ordinal))return true;
            int index=id[id.Length-1]-'0';
            return index>=4 ? _owner.Office.Known(index) : index>=0 && index<IslandGameSession.Ports.Length && _owner.Office.Grown(IslandGameSession.Ports[index]);
        }
        IslandNatureManager natureGuide;
        void Survey()
        {
            if(_owner.port==null || !natureGuide || natureGuide.CurrentProgress==null)return;
            int reward=_owner.Office.Survey(_owner.port,natureGuide.CurrentProgress.discovered);
            if(reward>0)_owner.Notify("新发现  ·  +"+reward+" 贝币","潜水观察");
        }
        void ApplyTide()
        {
            if(_owner.port!=null && _owner.flow.islandWorld.SeaSurface is IHolidayTide shore)
                shore.SetTide(_owner.Office.Lit(_owner.port),_owner.holiday.tide,_owner.holiday.strand);
        }
        internal void VisitShore()
        {
            _owner.port=_owner.flow.islandController.CurrentIsland.islandId;
            _owner.saveAt=Time.unscaledTime+15;
            _owner.nextTick=0;
            natureGuide=_owner.flow.islandController.islandScope.nature;
            if(natureGuide){natureGuide.Changed+=Survey;Survey();}
            ApplyTide();
            _owner.selectedReef=_owner.Species;
            _owner.tracking=!_owner.flow.IsCreative;
            if(_owner.flow.IsCreative)return;
            if(!_owner.Office.Tutorial)_owner.Office.Begin();
            if(!_owner.Office.Tutorial)_owner.Notify("WASD 走动    按住 Alt 点击图标    H 读信","欢迎回家，岛主");
            else if(_owner.port=="blue-bay")_owner.Notify("H 查看双体块小屋的改造提示","蓝湾岛");
            else if(_owner.port=="crescent")_owner.Notify("游到水下观察，记录新发现","月牙岛");
            else if(_owner.port=="firefly-cove")_owner.Notify("养成夜卷珊瑚，带走这片荧光","荧光岛");
        }
        void SetHost(IslandWalkPlayer next)
        {
            if(_owner.host==next)return;
            if(_owner.host)_owner.host.SlideEnded-=AfterSlide;
            _owner.host=next;
            if(_owner.host&&!_owner.nursery)_owner.gardenWait=Time.frameCount+4;
            if(_owner.host && _owner.port!=null)_owner.walk.WelcomeGuests(_owner.Office.At(_owner.port).visits);
            if(_owner.host)_owner.host.SlideEnded+=AfterSlide;
        }
        void AfterSlide(WalkSlide slide,float length){if(length>0)Witness(Experience.Ride);}
        internal void Dined(bool guest)
        {
            if(_owner.port==null||!_owner.Walking)return;
            Witness(Experience.Dinner);
            if(guest&&_owner.Office.Welcome(_owner.port))_owner.Notify("客人坐到了桌前  ·  +180 贝币","第一桌晚餐");
            else if(!guest)_owner.Notify("对面的位子留给下一位有空的客人","开饭啦");
        }
        internal void Witness(Experience e)
        {
            if(_owner.port!=null&&_owner.Office.Witness(_owner.port,e))
                _owner.Notify("按 H 收取住客的谢礼","心愿达成");
        }
        internal void LeaveShore()
        {
            _owner.ShoreFeature.ClearGarden();
            if(natureGuide)natureGuide.Changed-=Survey;
            natureGuide=null;
            SetHost(null);
            if(_owner.holiday)
            {
                _owner.holiday.book.SetActive(false);
                _owner.holiday.badge.gameObject.SetActive(false);
                _owner.holiday.grid.gameObject.SetActive(false);
                if(_owner.holiday.glitter)_owner.holiday.glitter.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if(!string.IsNullOrEmpty(_owner.port))_owner.Office.Flush();
            _owner.port=null;
        }
        internal void UnbindHoliday()
        {
            if(_owner.build)_owner.build.Permit=null;
            DiningChair.Served-=Dined;
            LeaveShore();
        }
        internal bool UpdateHoliday()
        {
            if(_owner.port==null)return false;
            var kb=Keyboard.current;
            bool key=kb!=null && kb.hKey.wasPressedThisFrame;
            if(_owner.HolidayOpen)
            {
                if(key||kb?.escapeKey.wasPressedThisFrame==true)
                {
                    if(_owner.Port.tray.activeSelf)OpenHoliday(2);else CloseHoliday();
                }
                return true;
            }
            SetHost(IslandWalkPlayer.Active);
            bool clear=_owner.GameplayVisible&&!_owner.launching&&!(_owner.walk.Backpack&&_owner.walk.Backpack.Open);
            bool show=clear&&_owner.Walking&&_owner.host&&!_owner.host.MenuOpen;
            _owner.holiday.badge.gameObject.SetActive(false);
            var gridLabel=clear&&_owner.Editing&&!_owner.build.inventoryPanel.activeSelf?_owner.build.LatticeName:null;
            if(gridLabel!=null)
            {
                var grid=(RectTransform)_owner.holiday.grid.transform;
                grid.anchoredPosition=new Vector2(_owner.build.ObjectDockVisible?642:126,grid.anchoredPosition.y);
            }
            _owner.holiday.grid.gameObject.SetActive(gridLabel!=null);
            if(gridLabel!=null)_owner.holiday.gridText.text=gridLabel;
            if(show&&key){OpenHoliday(1);return true;}
            if(show&&_owner.host.CanSpeak&&kb?.yKey.wasPressedThisFrame==true)
            {
                var guest=_owner.walk.GuestInReach(_owner.host.transform.position);
                if(guest){guest.FacePoint(_owner.host.transform.position);OpenHoliday(1);return true;}
            }
            if(!clear){_owner.DismissNotice();return false;}
            if(show)_owner.ShoreFeature.TendShore(kb);
            if(_owner.holiday.glitter)
            {
                bool emit=show&&_owner.Office.Lit(_owner.port)&&_owner.host.IsInSea;
                if(emit)
                {
                    _owner.holiday.glitter.transform.position=_owner.host.transform.position+Vector3.up*.08f;
                    if(!_owner.holiday.glitter.isPlaying)_owner.holiday.glitter.Play();
                }
                else if(_owner.holiday.glitter.isPlaying)_owner.holiday.glitter.Stop();
            }
            var group=_owner.Office.At(_owner.port).visits;
            var msg=_owner.Office.Advance(_owner.port,Time.unscaledDeltaTime,_owner.resort==null);
            if(group!=_owner.Office.At(_owner.port).visits)_owner.walk.WelcomeGuests(_owner.Office.At(_owner.port).visits);
            if(msg!=null)_owner.Notify(msg,"旅岛来信");
            if(Time.unscaledTime>=_owner.saveAt){_owner.saveAt=Time.unscaledTime+15;_owner.Office.Flush();}
            return false;
        }
        internal void OpenHoliday(int page)
        {
            if(!_owner.ready||_owner.port==null||_owner.launching)return;
            _owner.DismissNotice();
            _owner.Port.tray.SetActive(false);
            _owner.Port.journal.SetActive(true);
            holidayPage=page;
            if(page==2)_owner.selectedReef=_owner.Species;
            _owner.holiday.badge.gameObject.SetActive(false);
            _owner.holiday.book.SetActive(true);
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            _owner.RefreshHud();PaintHoliday();
        }
        internal void CloseHoliday()
        {
            if(!_owner.Office.Tutorial)_owner.Office.Begin();
            _owner.holiday.book.SetActive(false);
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            _owner.nextTick=0; _owner.RefreshHud();
        }
        void Act(bool extra)
        {
            var s=_owner.Office.At(_owner.port);
            if(holidayPage==0)
            {
                if(extra){OpenHoliday(1);return;}
                CloseHoliday();return;
            }
            if(holidayPage==1)
            {
                if(s.satisfied)
                {
                    int previous=s.request;
                    _owner.Office.Redeem(_owner.port);
                    if(previous==0){CloseHoliday();_owner.Notify("B 改造里可随时布置一桌两椅","收到蓝图 · 海风晚餐");return;}
                }
                else if(extra)_owner.Office.Pass(_owner.port);
                else
                {
                    CloseHoliday();
                    if(s.request==1){_owner.OpenBuild();if (_owner.Editing) _owner.build.BeginSupper();}
                    else if(s.request==2)_owner.ToggleBook();
                    else if(s.request==3){_owner.OpenBuild();if (_owner.Editing) _owner.build.BeginPlacement("water-slide");}
                    else if(s.request==4){_owner.OpenBuild();if (_owner.Editing) _owner.build.BeginPlacement("pool-basin");}
                    else _owner.tracking=true;
                    return;
                }
            }
            if(holidayPage==2)
            {
                if(extra){_owner.CultivationFeature.OpenTray();}
                else if(_owner.Office.Grown(IslandGameSession.Ports[_owner.selectedReef]))_owner.CultivationFeature.PlantInBuild(_owner.selectedReef);
                else {_owner.tracking=true;CloseHoliday();return;}
            }
            if(holidayPage==3)
            {
                if(extra&&_owner.Office.Glow){_owner.Office.ToggleGlow(_owner.port);ApplyTide();}
                else {CloseHoliday();_owner.OpenAtlas();return;}
            }
            PaintHoliday();
        }
        void PaintHoliday()
        {
            var s=_owner.Office.At(_owner.port);
            _owner.holiday.SetPage(holidayPage);
            var art=_owner.holiday.port;
            art.nursery.SetActive(holidayPage==2);
            art.growth.transform.parent.gameObject.SetActive(holidayPage==2);
            _owner.holiday.wallet.text=_owner.Office.Wallet.ToString("N0")+"  贝币";
            _owner.holiday.byline.text=_owner.flow.islandController.CurrentIsland.displayName+"    /    旅岛手册";
            switch(holidayPage)
            {
                case 0:
                    if(_owner.Species==1)
                    {
                        _owner.holiday.Show("让两间房连起来","这栋水屋有两块不同朝向的房间。\nB   选中床，点左上角切换网格 A 或 B。\n再点一次关闭。按住 Alt 可临时自由摆放。\n\n进入房屋结构，拖动侧屋与主屋重叠，\n看看它们怎样连成同一个空间。","H   手册     V   返回漫游     N   群岛海图",1,"蓝湾的转角","去看看","看看心愿");
                        break;
                    }
                    if(_owner.Species>1)
                    {
                        bool night=_owner.Species==3;
                        _owner.holiday.Show(night?"带走一片星海":"沙洲上的第一天",night?
                            "游向 60 米外的浅滩，按住 R 采夜卷。\n在海中按住 R 除藻，可以提早长成。\n\n养成后去其他岛屿，打开手册的航线页，\n就能在那里的海岸点亮荧光。":
                            "带上种子和椰子，选一片沙滩。\n在生活模式手持种子或椰子，左键种下。\n浇水能加快生长，成熟后采收再种。\n按 G 接取开业委托，决定第一处码头的位置。","M   本岛地图     B   建造     N   群岛海图",night?8:7,night?"夜航":"沙洲散步","去看看","看看心愿");
                        break;
                    }
                    _owner.holiday.Show("海边的小屋，留给你了",
                        "WASD   沿沙滩游向标记，按住 R 采苗。\nH   收下住客的谢礼，看看珊瑚苗。\n\nB   改造水屋，选中栈道，点向右弯。\n点保存并漫游，走走新栈道。","I   摄影手记      N   群岛海图      Esc   收起",4,"海边的家","去海边看看","看看心愿");
                    break;
                case 1:
                    _owner.holiday.Show(s.satisfied?"谢谢你，岛主！":s.request==0?"寻找"+IslandGameSession.ReefNames[_owner.Species]:IslandGameSession.Wishes[s.request],
                        s.satisfied?(s.request==0?"「水下的颜色真美。我留了张餐桌图纸，\n下次想约你来海边坐坐。」\n\n谢礼    350 贝币   ·   海风晚餐蓝图":"「这正是我想要的假期。」\n\n住客留下了 350 贝币。\n收下谢礼，看看下一封来信。"):s.request==0&&s.started?"「上次的珊瑚长得还好吗？」\n\n请游到标记处，帮我看看它。":IslandGameSession.Ideas[s.request],
                        "客船离港  "+IslandGameSession.Clock(IslandLife.StaySeconds-s.stay)+"   ·   住宿费 250 贝币   ·   心愿可保留",s.request,
                        "住客来信  ·  "+(s.welcome+1).ToString("00"),s.satisfied?"收下谢礼":new[]{"带我去浅滩","布置晚餐","打开手记","放置滑梯","布置泳池"}[s.request],s.satisfied?null:"换一封信");
                    if(s.request==4)PortView.Paint(_owner.holiday.port.wish,5);
                    break;
                case 2:
                    _owner.ShoreFeature.DescribeGarden();
                    break;
                case 3:
                    _owner.holiday.Show("下一座岛，去哪儿？",
                        "蓝湾岛   1,200     养成碧冠，搭配绯枝\n邮戳小岛   1,800     体验弯桥与绯枝珊瑚\n荧光岛   2,500     养成夜卷，带走荧光海浪\n\n住宿、心愿和摄影赚贝币。施工预算另计。",_owner.Office.Glow?"荧光海已解锁，登上其他岛后可在此点亮":"海图上选中岛屿，确认购买即可出发",9,"群岛航线","展开海图",_owner.Office.Glow?(_owner.Office.Lit(_owner.port)?(_owner.Species==3?"关闭水迹":"关闭荧光海"):(_owner.Species==3?"点亮水迹":"点亮荧光海")):null);
                    break;
            }
        }
    }
}
