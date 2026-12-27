using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class SeasonDesk
    {
        readonly IslandPlay game;
        readonly Island island;
        readonly IslandSeason state;
        readonly VisualElement root, rows, buttons, map, cover;
        readonly Action<int> page;
        readonly Action<string> showMail;
        readonly Func<VisualElement,string,string,Texture2D,VisualElement> row;
        readonly Action<VisualElement,string,Action> button;
        readonly FishingWaters waters;
        readonly SeasonCatalog catalog = SeasonCatalog.Current;
        readonly Label[] stopLabels=new Label[3];
        readonly Label homeLabel;
        int tab;
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public SeasonDesk(IslandPlay game, Action<int> page,
            Func<VisualElement,string,string,Texture2D,VisualElement> row,
            Action<VisualElement,string,Action> button,Action<string> showMail)
        {
            this.game=game;
            this.page=page;
            this.row=row;
            this.button=button;
            this.showMail=showMail;
            island=game.data;
            state=island.season;
            root=game.ui;
            waters=game.Outings.Waters;
            map=root.Q("seaMap");
            cover=root.Q("coverArt");
            rows=root.Q("seasonRows");
            buttons=root.Q("seasonButtons");
            homeLabel=map.Q<Label>("homeMark");
            for(int i=0;i<stopLabels.Length;i++)stopLabels[i]=map.Q<Label>("seaStop"+i);
            map.RegisterCallback<GeometryChangedEvent>(_=>LayoutChart());
            map.generateVisualContent += DrawMap;
            map.RegisterCallback<ClickEvent>(evt=>Inspect(evt.localPosition));
            for(int i=0;i<4;i++)
            {
                int index=i;
                root.Q<Button>("season"+i).clicked+=()=>Show(index);
            }
        }

        public void Offers(VisualElement list, int free, Action<string> accept)
        {
            int stars=catalog.guests.Count(g=>g.Teaching && state.completed.Contains(g.id));
            int plans=catalog.guests.Count(g=>!g.Teaching && state.completed.Contains(g.id));
            root.Q<Label>("guestTitle").text=$"预约      ★ {stars}     ✦ {plans}";
            foreach (var offer in catalog.Available(island))
            {
                var card=row(list,(state.returning.Contains(offer.id)?"应邀回访 · ":offer.Badge) + offer.name,offer.title,null);
                var detail=card.Q<Label>("detail");
                button(card,"心愿详情",()=>{
                    if(detail.text!=offer.title){detail.text=offer.title;return;}
                    string plans=GuestUnlocks.Names(offer.blueprint);
                    string gifts=GuestUnlocks.Names(offer.Thanks());
                    detail.text=offer.title+"\n"+offer.preparation+
                        (plans.Length>0?"\n灵感解锁　"+plans:"")+
                        (offer.allowance>0?"\n布置补贴　+"+offer.allowance:"")+
                        (gifts.Length>0?"\n心愿谢礼　"+gifts:"");
                });
                if (free>=0) button(card,"预约",()=>accept(offer.name));
            }
        }

        public void Open() => Show(0);
        void Change() { game.Save(); Show(tab); }
        void Caption(string text) => root.Q<Label>("mapCaption").text=text;
        internal void Show(int index)
        {
            tab=index;
            rows.Clear();
            buttons.Clear();
            waters.Survey();
            root.Q<Label>("isleName").text=game.words.desk.islandName;
            root.Q<Label>("isleLevel").text="Lv. "+island.Level + "   " + catalog.levels[Math.Min(7,island.Level-1)];
            for (int i=0;i<4;i++) root.Q("season"+i).EnableInClassList("active",i==tab);
            root.Q("showcase").style.display=tab==3 && island.Level>=4?DisplayStyle.Flex:DisplayStyle.None;
            cover.style.display=tab==3 ? DisplayStyle.Flex : DisplayStyle.None;
            map.style.display=tab==3 ? DisplayStyle.None : DisplayStyle.Flex;
            LayoutChart();
            map.MarkDirtyRepaint();
            root.Q("mapGoals").style.display=tab==0 && island.Level<8 ? DisplayStyle.Flex : DisplayStyle.None;
            if (tab==0) Progress();
            if (tab==1) Sailing();
            if (tab==2) Fishing();
            if (tab==3) Homepage();
        }

        internal void DrawTasks(VisualElement list,bool onMap)
        {
            list.Clear();
            int level=island.Level;
            if(level>=8)return;
            var tasks=IslandUpgrade.Tasks(island).ToArray();
            string total=$"{tasks.Count(g=>g.complete)} / {tasks.Length}";
            var heading=row(list,$"升至 {level+1} 级 · {catalog.levels[level]}",total,null);
            heading.AddToClassList("goalHeading");
            foreach(var task in tasks)
            {
                var card=row(list,(task.complete?"✓  ":"○  ")+task.title,task.complete?"已完成":task.detail,null);
                card.EnableInClassList("fulfilled",task.complete);
                if(!task.complete && task.visit!=null)
                {
                    var guest=island.bookings.Find(b=>b.visit==task.visit);
                    if(guest!=null && island.messages.Find(guest.id)!=null)
                        button(card,"查看信息",()=>showMail(guest.id));
                    else if(state.plans.Contains(task.visit))button(card,"灵感册",()=>page(7));
                    else button(card,guest==null?"预约客人":"查看预约",()=>page(2));
                }
            }
            if(level>1)
            {
                bool met=state.sales>=IslandUpgrade.Target(island);
                var turnover=row(list,(met?"✓  ":"○  ")+"累计营业额",$"{state.sales:N0} / {IslandUpgrade.Target(island):N0}",null);
                turnover.EnableInClassList("fulfilled",met);
            }
            if(!onMap && IslandUpgrade.Eligible(island))
                button(list,"去海岛升级",()=>page(0));
        }

        void Progress()
        {
            int level=island.Level;
            if(waters.Away)button(buttons,"快进返港",()=>game.Outings.ReturnToPort());
            else if(level>=3)button(buttons,"规划航线",()=>Show(1));
            if(level<8)
            {
                bool ready=IslandUpgrade.Eligible(island);
                Caption(ready?"升级条件已达成":IslandUpgrade.Remaining(island)>0?"完成升级任务后开放下一阶段":"继续接待客人，累积营业额");
                button(buttons,"升至 "+(level+1)+" 级",()=>{
                    if(IslandUpgrade.Confirm(island,level))Change();
                });
                buttons[buttons.childCount-1].SetEnabled(ready);
                DrawTasks(root.Q("mapGoals"),true);
            }
            else Caption($"满级 · 累计营业额 {state.sales:N0}");
            if(level==1)
            {
                if(!island.opening.Completed || !island.facilities.Available)button(buttons,"开业委托",()=>page(3));
                else if(!IslandUpgrade.Flower(island)||!IslandUpgrade.Coral(island))
                {
                    if(!IslandUpgrade.Coral(island) && !Array.Exists(island.reef.pieces,n=>n>0))
                        button(buttons,"领取珊瑚苗",()=>{
                            if(!IslandUpgrade.Coral(island) && !Array.Exists(island.reef.pieces,n=>n>0))
                            {
                                island.reef.pieces[0]++;
                                Change();
                            }
                        });
                    button(buttons,"返回岛上",()=>{game.pointerMode=false;game.Close();});
                }
            }
            else
            {
                button(buttons,"预约客人",()=>page(2));
                button(buttons,"查看信息",()=>showMail(null));
            }
            for(int i=0;i<catalog.levels.Length;i++)
            {
                int stage=i+1;
                string area=stage switch {3=>"海域 840 m · 帆船前往无人岛",5=>"海域 1,450 m · 鲸跃海沟、金枪鱼湾",_=>""};
                var line=row(rows,$"{stage}    {catalog.levels[i]}",area.Length>0?area:stage==level ? "当前阶段" : "",null);
                if(stage==level) line.style.backgroundColor=new Color(.98f,.82f,.45f,.4f);
            }
            if(level>=6 && !state.giftCollected)
                button(buttons,"领取岛礼",()=>{if(state.giftCollected)return;state.giftCollected=true;island.seeds+=5;island.coconuts+=3;Change();});
        }

        void SelectStop(int site)
        {
            if(!FishingWaters.Open(island.Level,site))
            {
                Caption($"海岛 {FishingWaters.Unlock(site)} 级扩张海域后开放{FishingWaters.Places[site]}");
                return;
            }
            if(tab!=1)Show(1);
            if(state.route.Exists(s=>s.site==site))
            {
                Caption(FishingWaters.Places[site]+"已在航线中");
                return;
            }
            state.route.Add(new SeaStop{site=site});
            Change();
        }

        void Sailing()
        {
            var quest=island.bookings.Find(b=>b.id==island.trackedQuest && b.request);
            var kind=SeasonCatalog.Current.Find(quest?.visit)?.target;
            int desired=Array.IndexOf(FishingWaters.Shows,kind);
            bool planned=desired>=0 && state.route.Exists(s=>s.site==desired);
            string hint=waters.Away?"从这里可以快进返回主岛":
                island.Level<3?"海岛 3 级开放无人岛航线":
                desired>=0 ? planned?$"找{quest.name}说「跟我来」，到接驳码头邀请上船":$"点选{FishingWaters.Places[desired]}，加入航线":
                state.route.Count==0?"点海图上的目的地，按顺序加入航线":"航行可快进，到无人岛后可下船";
            Caption($"探索半径 {waters.Reach:N0} m　"+hint);
            for(int i=0;i<waters.stops.Length;i++)
            {
                int site=i;
                if(state.route.Exists(s=>s.site==site))continue;
                bool open=FishingWaters.Open(island.Level,site);
                string detail=open ? $"{IslandPlay.Distance(waters.stops[i],waters.center):N0} m" : FishingWaters.Unlock(site)+" 级开放";
                var line=row(rows,(desired==site?"★ ":"")+FishingWaters.Places[site],detail,null);
                if(open)button(line,"加入",()=>SelectStop(site));
            }
            for(int i=0;i<state.route.Count;i++)
            {
                int n=i;
                var stop=state.route[i];
                var line=row(rows,$"{n+1} · {FishingWaters.Places[stop.site]}","停靠",null);
                button(line,stop.seconds+" 秒",()=>{stop.seconds=stop.seconds>=20 ? 5 : stop.seconds+5;Change();});
                if(i>0)button(line,"↑",()=>{state.route.RemoveAt(n);state.route.Insert(n-1,stop);Change();});
                button(line,"×",()=>{state.route.Remove(stop);Change();});
            }
            if(waters.Away)button(buttons,"快进返港",()=>game.Outings.ReturnToPort());
            else if(game.Outings.ValidRoute())
            {
                if(planned)button(buttons,"查看信息",()=>showMail(quest.id));
                button(buttons,"独自乘帆船",()=>{
                    if(!game.Outings.SailAlone())Caption("请上岸并检查接驳码头。");
                });
            }
        }

        void Fishing()
        {
            Caption("从上方起顺时针分为三片渔场。浮标落点决定鱼种。");
            for(int i=0;i<3;i++)
            {
                int species=i;
                string count=island.creative?"自由放游":$"{state.catchByKind[i]} 条 · 已合成 {state.schoolStock[i]} 群";
                var line=row(rows,(i+1)+"    "+FishingWaters.Names[i],count,null);
                if(!island.creative && island.Level>=3 && state.catchByKind[i]>=3)
                    button(line,"合成鱼群",()=>{
                        if(!waters.Assemble(species)){Caption("最多持有 12 群，需同种鱼 3 条");return;}
                        Show(2);
                        Caption("已合成，去建造 → 漂浮 → 鱼群放游");
                    });
            }
            row(rows,"建造 → 漂浮 → 鱼群",island.creative?"直接摆放":$"三级开放 · 同种三条合成一群 · {waters.StockCount}/12",null);
        }

        void Homepage()
        {
            int slots=IslandSeason.Slots(island.Level);
            state.Settle(Now);
            Caption(slots==0 ? "四级开放主页，先收集旅行照片。" : $"推荐位 {state.showcase.Count}/{slots}    每分钟 +{state.showcase.Count}");
            button(buttons,"拍照",()=>game.Outings.Snapshot());
            if(state.credit>0)button(buttons,"领取  "+state.credit,()=>{
                state.Settle(Now);island.money+=state.credit;state.credit=0;Change();
            });
            Texture2D featured=null;
            void Card(string key,string title,Texture2D picture,bool inspiration)
            {
                bool published=state.showcase.Contains(key);
                bool first=state.showcase.FirstOrDefault()==key;
                if(first || !featured)featured=picture;
                var line=row(rows,title,first?"封面":"",picture);
                if(!published && !inspiration)button(line,"删除",()=>{game.Outings.RemovePhoto(key);Change();});
                if(slots==0)return;
                if(published || (picture && state.showcase.Count<slots))
                    button(line,published?"撤下":"推荐",()=>{state.Publish(key,island.Level,Now,inspiration);Change();});
                if(published && !first)button(line,"封面",()=>{state.showcase.Remove(key);state.showcase.Insert(0,key);Change();});
            }
            if(game.Pictures!=null)
                foreach(var photo in game.Pictures())
                    Card(photo.key,photo.title,game.Outings.Thumbnail(photo),true);
            foreach(var key in state.photos.AsEnumerable().Reverse())
                Card(key,"旅行照片 "+(state.photos.IndexOf(key)+1),game.Outings.Photo(key),false);
            for(int i=0;i<6;i++)
            {
                var slot=root.Q("coverSlot"+i);
                slot.style.display=i<slots?DisplayStyle.Flex:DisplayStyle.None;
                var preview=i<state.showcase.Count?game.Outings.Photo(state.showcase[i]):null;
                slot.style.backgroundImage=preview?new StyleBackground(preview):new StyleBackground(StyleKeyword.None);
            }
            cover.style.backgroundImage=featured?new StyleBackground(featured):new StyleBackground(StyleKeyword.None);
        }

        float MapScale(Rect rect)=>.45f*Mathf.Min(rect.width,rect.height)/(tab==2?waters.Radius+32:FishingWaters.OuterRange);
        // Enlarge the lagoon on the overview without changing the direction of a waypoint.
        static float ChartRadius(float r)=>r<=FishingWaters.HomeRange ? r*1.6f :
            400+(r-FishingWaters.HomeRange)*(FishingWaters.OuterRange-400)/(FishingWaters.OuterRange-FishingWaters.HomeRange);
        Vector2 At(Rect rect,Vector3 world)
        {
            var d=new Vector2(world.x-waters.center.x,waters.center.z-world.z);
            return rect.center+(tab==2?d:d.normalized*ChartRadius(d.magnitude))*MapScale(rect);
        }
        void LayoutChart()
        {
            var rect=map.contentRect;
            void Place(Label label,Vector2 point,float width)
            {
                label.style.display=tab<2?DisplayStyle.Flex:DisplayStyle.None;
                if(rect.width<width || rect.height<60)return;
                label.style.left=Mathf.Clamp(point.x-width*.5f,4,rect.width-width-4);
                label.style.top=Mathf.Clamp(point.y+10,3,rect.height-30);
            }
            Place(homeLabel,rect.center,56);
            for(int i=0;i<stopLabels.Length;i++)
            {
                var label=stopLabels[i];
                int index=state.route.FindIndex(s=>s.site==i);
                label.text=(index<0?"":(index+1)+" · ")+FishingWaters.Places[i];
                label.EnableInClassList("locked",!FishingWaters.Open(island.Level,i));
                label.EnableInClassList("chosen",index>=0);
                Place(label,At(rect,waters.stops[i]),108);
            }
        }

        void Inspect(Vector2 pointer)
        {
            var rect=map.contentRect;
            if(rect.width<1 || rect.height<1)return;
            if(tab!=2)
            {
                for(int i=0;i<stopLabels.Length;i++)
                    if(Vector2.Distance(pointer,At(rect,waters.stops[i]))<=17 || stopLabels[i].layout.Contains(pointer))
                    {
                        SelectStop(i);
                        return;
                    }
                return;
            }
            var delta=(pointer-rect.center)/MapScale(rect);
            int species=waters.Species(waters.center+new Vector3(delta.x,0,-delta.y));
            Caption("渔场 "+(species+1)+"    "+FishingWaters.Names[species]);
        }

        void DrawMap(MeshGenerationContext ctx)
        {
            var rect=map.contentRect;
            if(rect.width<10 || rect.height<10 || waters.Radius==0)return;
            var pen=ctx.painter2D;
            float scale=MapScale(rect);
            Vector2 Point(Vector3 p)=>At(rect,p);
            void Dot(Vector2 at,float radius,Color color)
            {
                pen.fillColor=color;pen.BeginPath();pen.Arc(at,radius,0,360);pen.Fill();
            }
            if(tab!=2)
            {
                Dot(rect.center,scale*ChartRadius(waters.Reach),new Color(.14f,.54f,.55f));
                pen.lineWidth=1.2f;
                foreach(float ring in new[]{FishingWaters.HomeRange,FishingWaters.IslandRange,FishingWaters.OuterRange})
                {
                    pen.strokeColor=new Color(.63f,.93f,.88f,ring==waters.Reach?.9f:.25f);
                    pen.BeginPath();pen.Arc(rect.center,scale*ChartRadius(ring),0,360);pen.Stroke();
                }
            }
            else Dot(rect.center,(waters.Radius+32)*scale,new Color(.19f,.57f,.58f));
            pen.fillColor=new Color(.95f,.82f,.57f);
            pen.BeginPath();pen.MoveTo(Point(waters.shore[0]));
            foreach(var p in waters.shore)pen.LineTo(Point(p));
            pen.ClosePath();pen.Fill();
            pen.strokeColor=new Color(1,.9f,.7f);
            pen.lineWidth=1.6f;
            if(tab==2)
            {
                for(int i=0;i<3;i++){
                    pen.BeginPath();pen.MoveTo(rect.center);pen.LineTo(Point(waters.center+FishingWaters.Heading(60+120*i)*(waters.Radius+32)));pen.Stroke();
                }
            }
            else
            {
                var at=waters.Port;
                pen.BeginPath();pen.MoveTo(Point(at));
                foreach(var stop in state.route)
                {
                    var end=waters.stops[stop.site];
                    var path=waters.Course(at,end);
                    foreach(var vertex in path.points)pen.LineTo(Point(vertex));
                    at=end;
                }
                pen.Stroke();
                if(waters.Coast is Vector3 coast)Dot(Point(coast),9,new Color(.93f,.81f,.52f));
                for(int i=0;i<waters.stops.Length;i++)
                {
                    var p=Point(waters.stops[i]);
                    Dot(p,7,new Color(.05f,.25f,.29f));
                    Dot(p,5,FishingWaters.Open(island.Level,i)?new Color(1,.76f,.28f):new Color(.54f,.67f,.68f));
                }
            }
            Dot(Point(game.actor.position),4,Color.white);
        }
    }
}
