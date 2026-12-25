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

    public sealed partial class IslandGameSession
    {
        [SerializeField] HolidayView holiday;
        IslandLife Office => flow.Office;
        string port;
        int holidayPage;
        float nextTick, saveAt;
        bool HolidayOpen => holiday && holiday.book.activeSelf;
        IslandWalkPlayer host;
        static readonly string[] Ports = {"postmark","blue-bay","crescent","firefly-cove"};
        static readonly string[] ReefNames = {"绯枝珊瑚","碧冠珊瑚","金阶珊瑚","夜卷珊瑚","潮林珊瑚","玫瑰珊瑚","迷宫珊瑚","金鹿角珊瑚","紫瀑珊瑚","桃花珊瑚"};
        static readonly string[] Wishes={"寻找浅滩的绯色","海风里的双人晚餐","给家里寄张照片","从滑梯跃入大海","一汪小小的水"};
        static readonly string[] Ideas={
            "「能替我找一枝这座岛的珊瑚吗？」\n\n朝标记游去，在珊瑚旁按住 R 采苗。\n想帮它长快一些？再按住 R 刷掉藻膜。",
            "「听着海浪吃饭，会是什么味道？」\n\n用蓝图在平坦沙滩放一桌两椅。保存后，\n靠近任一餐椅按 F 坐下，邀请客人同桌。\n也可以用自己摆好的对座餐桌。",
            "「想把这座小岛装进信封里。」\n\n翻开摄影手记，按线索取景，\n拍到满意的画面后发表照片。",
            "「想在入海前，先兜一个大弯！」\n\n建造里选择水滑梯，调整末端对向海面。\n保存后走到顶端，亲自滑一趟。",
            "「我想在树影下游一会儿。」\n\n改造时选中泳池，试试「改成浅塘」。\n想要更自由的岸线，可以继续拖动轮廓点。\n回到漫游，在泳池里游起来就好。"};
        static string Clock(float time) => TimeSpan.FromSeconds(Mathf.CeilToInt(Mathf.Max(0,time))).ToString(@"mm\:ss");
        int Species => Mathf.Max(0,Array.IndexOf(Ports,port));

        void BindHoliday()
        {
            if(!holiday)throw new InvalidOperationException("缺少旅行手册视图。");
            holiday.book.SetActive(false);
            holiday.badge.gameObject.SetActive(false);
            holiday.grid.gameObject.SetActive(false);
            holiday.badge.onClick.AddListener(()=>OpenHoliday(Office.Tutorial?1:0));
            holiday.close.onClick.AddListener(CloseHoliday);
            holiday.primary.onClick.AddListener(()=>Act(false));
            holiday.extra.onClick.AddListener(()=>Act(true));
            holiday.grid.onClick.AddListener(build.CycleLattice);
            for(int i=0;i<holiday.tabs.Length;i++)
            {
                int page=i;
                holiday.tabs[i].onClick.AddListener(()=>OpenHoliday(page));
            }
            build.Permit=Unlocked;
            BindPort();
        }
        bool Unlocked(string id)
        {
            if(id=="lesson-supper")return Office.DinnerPlan;
            if(id==null||!id.StartsWith("tide-",StringComparison.Ordinal))return true;
            int index=id[id.Length-1]-'0';
            return index>=4 ? Office.Known(index) : index>=0 && index<Ports.Length && Office.Grown(Ports[index]);
        }
        IslandNatureManager natureGuide;
        void Survey()
        {
            if(port==null || !natureGuide || natureGuide.CurrentProgress==null)return;
            int reward=Office.Survey(port,natureGuide.CurrentProgress.discovered);
            if(reward>0)Notify("新发现  ·  +"+reward+" 贝币","潜水观察");
        }
        void ApplyTide()
        {
            if(port!=null && flow.islandWorld.SeaSurface is IHolidayTide shore)
                shore.SetTide(Office.Lit(port),holiday.tide,holiday.strand);
        }
        void VisitShore()
        {
            port=flow.islandController.CurrentIsland.islandId;
            saveAt=Time.unscaledTime+15;
            nextTick=0;
            natureGuide=flow.islandController.islandScope.nature;
            if(natureGuide){natureGuide.Changed+=Survey;Survey();}
            ApplyTide();
            selectedReef=Species;
            tracking=true;
            if(!Office.Tutorial)Office.Begin();
            if(!Office.Tutorial)Notify("WASD 走动    按住 Alt 点击图标    H 读信","欢迎回家，岛主");
            else if(port=="blue-bay")Notify("H 查看双体块小屋的改造提示","蓝湾岛");
            else if(port=="crescent")Notify("游到水下观察，记录新发现","月牙岛");
            else if(port=="firefly-cove")Notify("养成夜卷珊瑚，带走这片荧光","荧光岛");
        }
        void SetHost(IslandWalkPlayer next)
        {
            if(host==next)return;
            if(host)host.SlideEnded-=AfterSlide;
            host=next;
            if(host&&!nursery)gardenWait=Time.frameCount+4;
            if(host && port!=null)walk.WelcomeGuests(Office.At(port).visits);
            if(host)host.SlideEnded+=AfterSlide;
        }
        void AfterSlide(WalkSlide slide,float length){if(length>0)Witness(Experience.Ride);}
        void Dined(bool guest)
        {
            if(port==null||!Walking)return;
            Witness(Experience.Dinner);
            if(guest&&Office.Welcome(port))Notify("客人坐到了桌前  ·  +180 贝币","第一桌晚餐");
            else if(!guest)Notify("对面的位子留给下一位有空的客人","开饭啦");
        }
        void Witness(Experience e)
        {
            if(port!=null&&Office.Witness(port,e))
                Notify("按 H 收取住客的谢礼","心愿达成");
        }
        void LeaveShore()
        {
            ClearGarden();
            if(natureGuide)natureGuide.Changed-=Survey;
            natureGuide=null;
            SetHost(null);
            if(holiday)
            {
                holiday.book.SetActive(false);
                holiday.badge.gameObject.SetActive(false);
                holiday.grid.gameObject.SetActive(false);
                if(holiday.glitter)holiday.glitter.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if(port!=null)Office.Flush();
            port=null;
        }
        void OnApplicationPause(bool pause){if(pause&&port!=null)Office.Flush();}
        void UnbindHoliday()
        {
            if(build)build.Permit=null;
            DiningChair.Served-=Dined;
            LeaveShore();
        }
        bool UpdateHoliday()
        {
            if(port==null)return false;
            var kb=Keyboard.current;
            bool key=kb!=null && kb.hKey.wasPressedThisFrame;
            if(HolidayOpen)
            {
                if(key||kb?.escapeKey.wasPressedThisFrame==true)
                {
                    if(Port.tray.activeSelf)OpenHoliday(2);else CloseHoliday();
                }
                return true;
            }
            SetHost(IslandWalkPlayer.Active);
            bool clear=GameplayVisible&&!launching&&!(walk.Backpack&&walk.Backpack.Open);
            bool show=clear&&Walking&&host&&!host.MenuOpen;
            holiday.badge.gameObject.SetActive(false);
            var gridLabel=clear&&build.IsEditing&&!build.inventoryPanel.activeSelf?build.LatticeName:null;
            if(gridLabel!=null)
            {
                var grid=(RectTransform)holiday.grid.transform;
                grid.anchoredPosition=new Vector2(build.ObjectDockVisible?642:126,grid.anchoredPosition.y);
            }
            holiday.grid.gameObject.SetActive(gridLabel!=null);
            if(gridLabel!=null)holiday.gridText.text=gridLabel;
            if(show&&key){OpenHoliday(1);return true;}
            if(show&&host.CanSpeak&&kb?.yKey.wasPressedThisFrame==true)
            {
                var guest=walk.GuestInReach(host.transform.position);
                if(guest){guest.FacePoint(host.transform.position);OpenHoliday(1);return true;}
            }
            if(!clear){DismissNotice();return false;}
            if(show)TendShore(kb);
            if(holiday.glitter)
            {
                bool emit=show&&Office.Lit(port)&&host.IsInSea;
                if(emit)
                {
                    holiday.glitter.transform.position=host.transform.position+Vector3.up*.08f;
                    if(!holiday.glitter.isPlaying)holiday.glitter.Play();
                }
                else if(holiday.glitter.isPlaying)holiday.glitter.Stop();
            }
            var group=Office.At(port).visits;
            var msg=Office.Advance(port,Time.unscaledDeltaTime,resort==null);
            if(group!=Office.At(port).visits)walk.WelcomeGuests(Office.At(port).visits);
            if(msg!=null)Notify(msg,"旅岛来信");
            if(Time.unscaledTime>=saveAt){saveAt=Time.unscaledTime+15;Office.Flush();}
            return false;
        }
        void OpenHoliday(int page)
        {
            if(!ready||port==null||launching)return;
            DismissNotice();
            Port.tray.SetActive(false);
            Port.journal.SetActive(true);
            holidayPage=page;
            if(page==2)selectedReef=Species;
            holiday.badge.gameObject.SetActive(false);
            holiday.book.SetActive(true);
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            RefreshHud();PaintHoliday();
        }
        void CloseHoliday()
        {
            if(!Office.Tutorial)Office.Begin();
            holiday.book.SetActive(false);
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            nextTick=0; RefreshHud();
        }
        void Act(bool extra)
        {
            var s=Office.At(port);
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
                    Office.Redeem(port);
                    if(previous==0){CloseHoliday();Notify("B 改造里可随时布置一桌两椅","收到蓝图 · 海风晚餐");return;}
                }
                else if(extra)Office.Pass(port);
                else
                {
                    CloseHoliday();
                    if(s.request==1){OpenBuild();build.BeginSupper();}
                    else if(s.request==2)ToggleBook();
                    else if(s.request==3){OpenBuild();build.BeginPlacement("water-slide");}
                    else if(s.request==4){OpenBuild();build.BeginPlacement("pool-basin");}
                    else tracking=true;
                    return;
                }
            }
            if(holidayPage==2)
            {
                if(extra){OpenTray();}
                else if(Office.Grown(Ports[selectedReef]))PlantInBuild(selectedReef);
                else {tracking=true;CloseHoliday();return;}
            }
            if(holidayPage==3)
            {
                if(extra&&Office.Glow){Office.ToggleGlow(port);ApplyTide();}
                else {CloseHoliday();OpenAtlas();return;}
            }
            PaintHoliday();
        }
        void PaintHoliday()
        {
            var s=Office.At(port);
            holiday.SetPage(holidayPage);
            var art=holiday.port;
            art.nursery.SetActive(holidayPage==2);
            art.growth.transform.parent.gameObject.SetActive(holidayPage==2);
            holiday.wallet.text=Office.Wallet.ToString("N0")+"  贝币";
            holiday.byline.text=flow.islandController.CurrentIsland.displayName+"    /    旅岛手册";
            switch(holidayPage)
            {
                case 0:
                    if(Species==1)
                    {
                        holiday.Show("让两间房连起来","这栋水屋有两块不同朝向的房间。\nB   选中床，点左上角切换网格 A 或 B。\n再点一次关闭。按住 Alt 可临时自由摆放。\n\n进入房屋结构，拖动侧屋与主屋重叠，\n看看它们怎样连成同一个空间。","H   手册     V   返回漫游     N   群岛海图",1,"蓝湾的转角","去看看","看看心愿");
                        break;
                    }
                    if(Species>1)
                    {
                        bool night=Species==3;
                        holiday.Show(night?"带走一片星海":"沙洲上的第一天",night?
                            "游向 60 米外的浅滩，按住 R 采夜卷。\n在海中按住 R 除藻，可以提早长成。\n\n养成后去其他岛屿，打开手册的航线页，\n就能在那里的海岸点亮荧光。":
                            "带上种子和椰子，选一片沙滩。\n在生活模式手持种子或椰子，左键种下。\n浇水能加快生长，成熟后采收再种。\n按 G 接取开业委托，决定第一处码头的位置。","M   本岛地图     B   建造     N   群岛海图",night?8:7,night?"夜航":"沙洲散步","去看看","看看心愿");
                        break;
                    }
                    holiday.Show("海边的小屋，留给你了",
                        "WASD   沿沙滩游向标记，按住 R 采苗。\nH   收下住客的谢礼，看看珊瑚苗。\n\nB   改造水屋，选中栈道，点向右弯。\n点保存并漫游，走走新栈道。","I   摄影手记      N   群岛海图      Esc   收起",4,"海边的家","去海边看看","看看心愿");
                    break;
                case 1:
                    holiday.Show(s.satisfied?"谢谢你，岛主！":s.request==0?"寻找"+ReefNames[Species]:Wishes[s.request],
                        s.satisfied?(s.request==0?"「水下的颜色真美。我留了张餐桌图纸，\n下次想约你来海边坐坐。」\n\n谢礼    350 贝币   ·   海风晚餐蓝图":"「这正是我想要的假期。」\n\n住客留下了 350 贝币。\n收下谢礼，看看下一封来信。"):s.request==0&&s.started?"「上次的珊瑚长得还好吗？」\n\n请游到标记处，帮我看看它。":Ideas[s.request],
                        "客船离港  "+Clock(IslandLife.StaySeconds-s.stay)+"   ·   住宿费 250 贝币   ·   心愿可保留",s.request,
                        "住客来信  ·  "+(s.welcome+1).ToString("00"),s.satisfied?"收下谢礼":new[]{"带我去浅滩","布置晚餐","打开手记","放置滑梯","布置泳池"}[s.request],s.satisfied?null:"换一封信");
                    if(s.request==4)PortView.Paint(holiday.port.wish,5);
                    break;
                case 2:
                    DescribeGarden();
                    break;
                case 3:
                    holiday.Show("下一座岛，去哪儿？",
                        "蓝湾岛   1,200     养成碧冠，搭配绯枝\n邮戳小岛   1,800     体验弯桥与绯枝珊瑚\n荧光岛   2,500     养成夜卷，带走荧光海浪\n\n住宿、心愿和摄影赚贝币。施工预算另计。",Office.Glow?"荧光海已解锁，登上其他岛后可在此点亮":"海图上选中岛屿，确认购买即可出发",9,"群岛航线","展开海图",Office.Glow?(Office.Lit(port)?(Species==3?"关闭水迹":"关闭荧光海"):(Species==3?"点亮水迹":"点亮荧光海")):null);
                    break;
            }
        }
    }
}
