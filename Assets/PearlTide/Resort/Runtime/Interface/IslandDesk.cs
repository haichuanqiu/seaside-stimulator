using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    [Serializable] internal sealed class DeskWords
    {
        public string unique,pierEdge,dry,steep,palmBlock,safeZone,wallOnly,move,children,snap,free,resting,arrivalTime,departed;
        public string track,untrack,inspect,submit,repairHotel,routeHelp,
            mandatory,applyUpgrade,missingRoom,helpDesk;
        public string assignRoom,chooseRoom,startPoint;
        public string[] destinations,activities,sections,names,state;
        public string blockedRoute,leadRoute,walkStart,walkEnd,failedRoute,recorded,fix,waiting,routeIn;

        public string conchGoal,facilities,afford,wash,tide,apply,seek,earn,tomorrow,brief,restore,acceptOpening,confirmOpening,inProgress,reviewReady,completed,offered,prize,taskLink,seeTask,checkIn,privateLevel,privatePerks,hotelLevel,hotelPerks,upgrade,maxLevel;
        public string openingTitle,levelName,noRooms,availableRoom,incoming,readyRoom,wishName,land,book,room,empty,unavailable,accept,nights,when,needs,emptyTasks,invite,busy,pay,
            open,progress,done,sell,visit,first,second,total,islandName,filter,locked;
    }

    // Static layout lives in Shore.uxml. Only the variable room, booking and recipe rows are repeated.
    internal sealed class IslandDesk
    {
        readonly VisualElement root,list,ledger;
        readonly Island data;
        readonly SeasonDesk season;
        readonly GuestInbox inbox;
        int sectionId;
        readonly DeskWords w;
        readonly Design[] designs;
        readonly Action<int> page;
        readonly Action<string> accept;
        readonly Action saveQuest;
        readonly Action<Kind> build;
        readonly Action<Booking> lead;
        readonly ReefNotebook notebook;
        readonly string[] keys={"build","hotel","journal","tasks","island"};
        public bool Visible {get;private set;}

        readonly IslandPlay game;
    internal IslandDesk(IslandPlay owner,VisualElement root,Island island,DeskWords words,IslandPlay.ReefWords reef,
            Design[] designs,Sprite[] sprites,Action<int> open,Action<string> reserve,Action save,Action<Kind> start,Action<Booking> teach)
        {
            game=owner;this.root=root;data=island;w=words;this.designs=designs;page=open;accept=reserve;saveQuest=save;build=start;lead=teach;
            season = new SeasonDesk(owner, page, Row, ActionButton,ReadMail);
            inbox = new GuestInbox(root,island,w,ActionButton,save,()=>page(1),OpenIdea,tab=>{page(0);season.Show(tab);},guest=>{
                data.trackedQuest=guest.id;
                owner.pointerMode=false;
                owner.Close();
                save();
            });
            list=root.Q("deskList");
            ledger=root.Q("roomList");
        root.Q<Button>("ideaBuild").clicked+=BuildIdea;
        root.Q<Button>("ideaShoot").clicked+=()=>game.Outings.FrameIdea(SeasonCatalog.Current.Find(selectedIdea));
            var levels=root.Q("deskFrame");
            levels.RegisterCallback<GeometryChangedEvent>(e=>{
                levels.EnableInClassList("stacked",e.newRect.width<920);
                levels.EnableInClassList("shortPage",e.newRect.height<660);
            });
            IslandInk.Bind(root);
            root.Q<Button>("tracking").clicked+=()=>ToggleTracking(Opening);
            root.Q<Button>("acceptOpening").clicked+=()=>{
                if(!data.opening.Accept())return;
                data.shellErrand=false;
                data.opening.Inspect(data.facilities.Ready);
                data.trackedQuest=Opening;
                save();
                page(3);
            };
            root.Q<Button>("confirmOpening").clicked+=()=>{
                data.opening.Inspect(data.facilities.Ready);
                if(!data.opening.Confirm()){page(3);return;}
                if(data.trackedQuest==Opening)data.trackedQuest=null;
                if(!IslandUpgrade.Flower(data) && data.seeds==0)data.seeds++;
                if(!IslandUpgrade.Coral(data) && !Array.Exists(data.reef.pieces,n=>n>0))
                    data.reef.pieces[0]++;
                save();
                page(0);
            };
            root.Q<Button>("openingLink").clicked+=()=>page(3);
            root.Q<Button>("openingCatalog").clicked+=()=>{
                if(data.opening.Status==OpeningQuest.Stage.Offered)return;
                foreach(var part in OpeningQuest.RequiredBuildings)
                {
                    if(data.facilities.Ready(part))continue;
                    build(part);
                    return;
                }
            };
            for(int i=0;i<keys.Length;i++)root.Q<Label>(keys[i]+"Label").text=w.sections[i];
            var mix=root.Q<Button>("mixTab");
            var giant=root.Q<Button>("giantTab");
            mix.text=w.first;
            giant.text=w.second;
            mix.clicked+=()=>page(5);
            giant.clicked+=()=>page(6);
            notebook=new ReefNotebook(root,w,reef,sprites,data.reef);
            Hide();
        }

        void Show(string id,bool value)=>root.Q(id).style.display=value?DisplayStyle.Flex:DisplayStyle.None;
        void SetReading(bool reading)
        {
            Visible=reading;
            if(!reading)root.Q("deskFrame").RemoveFromClassList("chat");
            root.Q("deskFrame").EnableInClassList("reading",reading);
            Show("deskBackdrop",reading);
            Show("desk",reading);
            Show("deskFrame",reading);
        }

        internal void OpenSeasonTab(int tab)=>season.Show(tab);
        public void Hide()
        {
            SetReading(false);
        }

        internal void UpdateMessages(bool inWorld)=>inbox.UpdateNotice(inWorld);
        internal void OpenInbox(bool notification=false)=>ShowInbox(notification?inbox.NotificationBooking:null,null,null);

        void ReadMail(string booking)
        {
            int from=sectionId;
            string label=from==7?"灵感册":from==0?w.sections[4]:from==3?w.sections[3]:w.sections[1];
            ShowInbox(booking,"返回"+label,()=>page(from));
        }

        void ShowInbox(string booking,string origin,Action goBack)
        {
            SetLayout(false,true);
            inbox.Open(booking,origin,goBack);
        }

        void SetLayout(bool research,bool mail)
        {
            SetReading(true);
            root.Q("deskFrame").EnableInClassList("chat",mail);
            root.Q("deskFrame").EnableInClassList("spread",!research);
            Show("deskHeader",research);
            Show("notebook",research);
            Show("pager",research);
            Show("islandScroll",!research && !mail);
            Show("mailPage",mail);
        Show("ideaSpread",false);
        }

        public void Open(int section,bool swimming)
        {
            sectionId=section;
            bool research=section is 5 or 6;
            SetLayout(research,false);
            bool hotel=section==1||section==2;
            bool tasks=section==3;
            bool showProgress=section!=7 && (section==0||data.Level<2);
            if(research)
            {
                Text("deskTitle",w.sections[2]);
                root.Q("mixTab").EnableInClassList("active",section==5);
                root.Q("giantTab").EnableInClassList("active",section==6);
                notebook.Open(section==6);
                return;
            }

            root.Q<ScrollView>("islandScroll").scrollOffset=Vector2.zero;
            Show("season", section==0);
            Show("taskPage",tasks);
            Show("guide",tasks&&!swimming && data.Level>=2 && (data.TrackedGuest!=null || !data.facilities.Available));
            var goals=root.Q("upgradeTasks");
            bool showGoals=tasks && data.Level<8 && (data.Level>1 || data.opening.Completed);
            goals.style.display=showGoals?DisplayStyle.Flex:DisplayStyle.None;
            if(showGoals)season.DrawTasks(goals,false);
            Show("onLand",tasks&&swimming);
            Show("hotelPage",hotel);

            Show("requirements",showProgress && section!=0 && !(tasks && data.opening.Completed && data.facilities.Available));
            Show("guestPage",!showProgress);
            Show("deskLead",false);
            list.Clear();
            ledger.Clear();
            if(section==7){Ideas();return;}
        if(hotel)Rooms();
            if(tasks)
            {
                Text("taskTitle",w.sections[3]);
                Text("onLand",w.land);
            }
            if(section==0){season.Open();return;}
            if(showProgress)OpeningPage(tasks,hotel);
            else if(hotel)Reservations();
            else Tasks(swimming);
        }

    string selectedIdea;
    internal void OpenIdea(string id)
    {
        selectedIdea=id;
        page(7);
    }

    readonly VisualTreeAsset ideaTile=Resources.Load<VisualTreeAsset>("PearlResort/IdeaTile");
    void Ideas()
    {
        Show("islandScroll",false);
        Show("ideaSpread",true);
        var grid=root.Q("ideaGrid");
        grid.Clear();
        var plans=data.season.plans;
        Show("ideaEmpty",plans.Count==0);
        Show("ideaDetail",plans.Count!=0);
        if(plans.Count==0)return;
        if(!plans.Contains(selectedIdea))selectedIdea=plans[^1];
        for(int i=plans.Count-1;i>=0;i--)
        {
            var offer=SeasonCatalog.Current.Find(plans[i]);
            if(offer==null)continue;
            var button=(Button)ideaTile.Instantiate()[0];
            button.userData=offer.id;
            button.Q<Label>("name").text=offer.title;
            Artwork(button.Q("art"),offer);
            button.clicked+=()=>SelectIdea(offer);
            grid.Add(button);
        }
        SelectIdea(SeasonCatalog.Current.Find(selectedIdea));
    }

    bool Artwork(VisualElement image,VisitOffer offer)
    {
        var shot=data.season.shots.Find(s=>s.visit==offer.id);
        var photo=shot!=null?game.Outings.Photo(shot.photo):null;
        if(photo){image.style.backgroundImage=photo;return true;}
        var sample=Resources.Load<Texture2D>("PearlResort/Samples/"+offer.target);
        image.style.backgroundImage=sample;
        return false;
    }

    void SelectIdea(VisitOffer offer)
    {
        selectedIdea=offer.id;
        foreach(var card in root.Q("ideaGrid").Children())card.EnableInClassList("active",Equals(card.userData,selectedIdea));
        Text("ideaTitle",offer.title);
        Text("ideaThought",offer.thought);
        bool taken=Artwork(root.Q("ideaPreview"),offer);
        Text("ideaBadge",taken?"我的照片":"示例图");
        Text("ideaShoot",taken?"重拍":"拍摄");
        bool route=Array.IndexOf(FishingWaters.Shows,offer.target)>=0;
        Text("ideaBuild",offer.Construction!=null?"布置蓝图":route?"规划航线":"打开主页");
        root.Q("ideaBuild").SetEnabled(offer.Construction==null || game.renovate!=null && data.Follower==null);
    }

    void BuildIdea()
    {
        var offer=SeasonCatalog.Current.Find(selectedIdea);
        if(offer.Construction!=null){game.Close();game.OpenBlueprint(offer.Construction);return;}
        page(0);
        season.Show(Array.IndexOf(FishingWaters.Shows,offer.target)>=0?1:3);
    }

    void Text(string key,string text)=>root.Q<TextElement>(key).text=text;

        readonly VisualTreeAsset rowTemplate = Resources.Load<VisualTreeAsset>("PearlResort/DeskRow");
        readonly VisualTreeAsset actionTemplate = Resources.Load<VisualTreeAsset>("PearlResort/DeskAction");

        VisualElement Row(VisualElement parent,string title,string detail,Texture2D icon=null)
        {
            var row = rowTemplate.Instantiate()[0];
            var picture = row.Q("picture");
            if (icon) picture.style.backgroundImage = icon;
            else picture.style.display = DisplayStyle.None;
            row.Q<Label>("title").text = title;
            var subtitle = row.Q<Label>("detail");
            if (string.IsNullOrEmpty(detail)) subtitle.style.display = DisplayStyle.None;
            else subtitle.text = detail;
            parent.Add(row);
            return row;
        }

        void ActionButton(VisualElement row,string name,Action callback)
        {
            var button = (Button)actionTemplate.Instantiate()[0];
            button.text = name;
            button.clicked += callback;
            row.Add(button);
        }


        static string FacilityId(Kind kind)=>kind switch
        {
            Kind.Pier=>"pier",Kind.Lobby=>"lobby",Kind.Room=>"room",
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };

        void OpeningPage(bool tasks,bool hotel)
        {
            var quest=data.opening;
            bool review=tasks&&quest.Status!=OpeningQuest.Stage.Offered;
            Show("tracking",tasks&&review&&!quest.Completed);
            Text("tracking",TrackLabel(Opening));
            Show("acceptOpening",tasks&&!review);
            Show("checklist",review);
            Show("openingCatalog",false);
            Show("confirmOpening",false);
            Show("upgradeProgress",false);
            Show("upgradeIsland",false);
            Show("islandNext",false);
            Show("pointsHint",false);
            Show("islandBalance",false);
            Show("questSummary",!review);
            Text("nextHeading",w.openingTitle);
            Text("questSummary",w.brief);
            Text("acceptOpening",w.acceptOpening);
            if(review)
            {
                bool active=quest.Status==OpeningQuest.Stage.Active;
                int count=quest.Inspect(data.facilities.Ready);
                if(active&&quest.Status==OpeningQuest.Stage.Ready)saveQuest();
                if(quest.Completed)count=System.Linq.Enumerable.Count(OpeningQuest.RequiredBuildings,data.facilities.Ready);
                Text("facilityCount",$"{count} / {OpeningQuest.RequiredBuildings.Count}");
            }
            string status=quest.Status switch{
                OpeningQuest.Stage.Completed=>w.completed, OpeningQuest.Stage.Ready=>w.reviewReady,
                OpeningQuest.Stage.Active=>w.inProgress,_=>w.offered};
            Show("questState",tasks);
            Text("questState",status);
            if(!review)return;
            bool pending=quest.Status==OpeningQuest.Stage.Ready;
            Text("facilityTitle",w.facilities);
            foreach(var kind in OpeningQuest.RequiredBuildings)
            {
                string id=FacilityId(kind);
                var button=root.Q<Button>(id+"Build");
                bool done=pending||data.facilities.Ready(kind);
                Text(id+"Need",OpeningQuest.Label(kind));
                if(!done)Show("openingCatalog",true);
                Text(id+"Progress",done?w.done:(kind==Kind.Room?"房子 · 水屋":kind==Kind.Pier?"栈道末端或图册":"房子 · 其它"));
                button.EnableInClassList("built",done);
                button.SetEnabled(false);
            }
            Show("confirmOpening",pending);
            Text("confirmOpening",w.confirmOpening);
        }

        void Lead(string text)
        {
            Show("deskLead",true);
            root.Q<Label>("deskLead").text=text;
        }

        void Rooms()
        {
            int count=data.plots.FindAll(p=>p.kind==Kind.Room).Count;
            int reserved=0,occupied=0,free=0;
            for(int i=0;i<count;i++)
            {
                var b=data.Occupant(i);
                if(b==null){if(data.facilities.RoomReady(data.facilities.RoomAt(i)))free++;}
                else if(b.phase<Stay.InRoom)reserved++;
                else occupied++;
            }
            Text("hotelTitle",w.sections[1]);
            Text("hotelStatus",data.CanReceiveGuests?w.open:data.opening.Completed?w.waiting:w.incoming);
            root.Q<ScrollView>("roomLedger").scrollOffset=Vector2.zero;
            Text("occupancy",count==0?w.noRooms:string.Format(w.readyRoom,occupied,reserved,free));
            for(int i=0;i<count;i++)
            {
                var b=data.Occupant(i);
                var room=data.facilities.RoomAt(i);
                bool good=data.facilities.RoomReady(room);
                string detail=b==null?(good?w.empty:w.missingRoom):b.name+"   ·   "+(b.waiting?w.helpDesk:b.sleeping?w.resting:w.state[(int)b.phase]);
                if(b!=null&&b.BeforeBoat(data.day,data.hour))detail=b.name+"   ·   "+string.Format(w.arrivalTime,b.arrival);
                if(b!=null&&b.phase>=Stay.InRoom&&b.phase<Stay.Leaving)
                    detail+="\n"+string.Format(w.when,data.day-b.arrival+1,b.departure);
                var row=Row(ledger,string.Format(w.room,i+1),detail,designs[(int)Kind.Room].icon);
                if(b!=null && data.messages.Find(b.id)!=null)
                    ActionButton(row,"查看信息",()=>ReadMail(b.id));
            }
        }
        void Reservations()
        {
            int free=data.FreeRoom();
            Text("guestTitle",data.nextGuest==0?"邀请首位客人":w.book);
            foreach(var guest in data.bookings)
            {
                if(guest.phase==Stay.Empty||guest.phase==Stay.Leaving||!string.IsNullOrEmpty(guest.roomId))continue;
                var row=Row(list,guest.name,w.chooseRoom);
                for(int i=0;i<data.plots.Count;i++)
                {
                    var room=data.facilities.RoomAt(i);
                    if(room==null)break;
                    if(!data.facilities.RoomReady(room)||data.Occupant(i)!=null)continue;
                    int index=i;
                    ActionButton(row,string.Format(w.assignRoom,i+1),()=>{
                        if(data.Occupant(index)!=null||!data.facilities.RoomReady(room))return;
                        guest.roomId=room.id;
                        data.facilities.paths.Forget(guest);
                        saveQuest();page(2);
                    });
                }
            }
            if(!data.CanReceiveGuests)
            {
                Lead(w.restore);
                foreach(var k in OpeningQuest.RequiredBuildings)
                    if(!data.facilities.Ready(k))
                    {
                        var part=k;
                        ActionButton(list,designs[(int)part].label,()=>build(part));
                    }
                return;
            }
            Lead(free<0?w.unavailable:string.Format(w.availableRoom,string.Format(w.room,free+1)));
            season.Offers(list, free, accept);
            int shown=0;
            for(int i=0;shown<3;i++)
            {
                int id=(i+data.nextGuest)%w.names.Length;
                string name=w.names[id]+(i<w.names.Length?"":" "+(i/w.names.Length+1));
                if (Array.Exists(SeasonCatalog.Current.guests,g=>g.name==name) || data.bookings.Exists(b=>b.name==name)) continue;
                var row=Row(list,name,"普通客人 · " + w.nights);
                if(free>=0)ActionButton(row,w.accept,()=>accept(name));
                shown++;
            }
        }
        const string Opening="opening";
        string TrackLabel(string id)=>data.trackedQuest==id?w.untrack:w.track;
        void ToggleTracking(string id)
        {
            data.trackedQuest=data.trackedQuest==id?null:id;
            saveQuest();
            page(3);
        }
        void TrackButton(VisualElement row,string id)=>ActionButton(row,TrackLabel(id),()=>ToggleTracking(id));

        int lastRevision=-1,lastPhase,lastStops;
        string lastId;
        public void PresentTracking(bool visible)
        {
            var id=data.trackedQuest;
            var world=data.facilities;
            bool opening=id==Opening;
            var b=opening||string.IsNullOrEmpty(id)?null:data.bookings.Find(g=>g.id==id);
            bool blocked=b!=null&&world.paths.Failed(b);
            bool show=visible&&(opening?data.opening.Status==OpeningQuest.Stage.Active||
                data.opening.Status==OpeningQuest.Stage.Ready:b!=null&&b.phase!=Stay.Empty&&
                (blocked||b.waiting||b.request ||
                b.phase<Stay.Finished && SeasonCatalog.Current.Find(b.visit)!=null));
            Show("pinnedTask",show);
            if(!show){lastId=null;return;}
            int phase=opening?(int)data.opening.Status:data.Follower==b?-4:blocked?-1:b.waiting?-2:b.sleeping?-3:
                b.BeforeBoat(data.day,data.hour)?-5:b.phase==Stay.Arriving?20+b.leg:b.request?100+(int)b.phase:(int)b.phase;
            int stops=0;
            foreach(var stop in data.season.route)stops|=1<<stop.site;
            if(lastId==id&&lastRevision==world.Revision&&lastPhase==phase&&lastStops==stops)return;
            lastStops=stops;
            lastRevision=world.Revision;lastPhase=phase;lastId=id;
            if(opening)
            {
                int count=0;
                var steps=new System.Collections.Generic.List<string>();
                foreach(var kind in OpeningQuest.RequiredBuildings)
                    if(world.Ready(kind)||data.opening.Status==OpeningQuest.Stage.Ready)count++;
                    else steps.Add(designs[(int)kind].label);
                Text("pinnedTitle",w.openingTitle+"    "+count+" / 3");
                Text("pinnedSteps",data.opening.Status==OpeningQuest.Stage.Ready?w.submit:
                    steps.Count==0?w.inspect:string.Join("\n",steps));
                return;
            }
            var offer = SeasonCatalog.Current.Find(b.visit);
            if (!blocked && !b.waiting && offer != null)
            {
                Text("pinnedTitle", b.name + " · " + offer.title);
                Text("pinnedSteps", GuestStep(b,offer));
                return;
            }
            Text("pinnedTitle",b.name+"  ·  "+(blocked?w.routeHelp:b.waiting?w.repairHotel:w.wishName));
            string detail=blocked?w.blockedRoute:b.waiting?w.helpDesk:w.state[(int)b.phase];
            Text("pinnedSteps",detail);
        }

        internal string GuestStep(Booking guest,VisitOffer offer)
        {
            if(guest.BeforeBoat(data.day,data.hour))return string.Format(w.arrivalTime,guest.arrival);
            if(guest.phase==Stay.Arriving && guest.leg==3)return "前往客房";
            if(guest.phase!=Stay.InRoom)return w.state[(int)guest.phase];
            if(data.Follower==guest)return offer.target switch {
                "dinner"=>"到餐桌旁选择「邀请」",
                "sunset" or "whale" or "tuna"=>"接驳码头 · 邀请上船，航行可快进",
                "photo" or "cover"=>"到码头选择「邀请」",
                _=>offer.preparation+" · 邀请"
            };
            if(guest.sleeping)return "客人休息中，早上再去聊聊";
            if(!guest.request)return "找"+guest.name+"聊聊心愿";
            int site=Array.IndexOf(FishingWaters.Shows,offer.target);
            if(site>=0)
            {
                if(!data.season.route.Exists(s=>s.site==site))return "酒店海岛 → 航线，点选"+FishingWaters.Places[site];
                return "找"+guest.name+"说「跟我来」，再到接驳码头邀请上船";
            }
            if(offer.Construction==null)return data.Ideas.Ready(offer.id)?"找"+guest.name+"说「跟我来」，到码头选择「邀请」":offer.preparation;
        if(data.Ideas.Ready(offer.id))return "找"+guest.name+"说「做好了，跟我来」，到设施旁选择「邀请」";
        return "灵感册 · "+(offer.preparation??offer.message)+"\n准备好后找"+guest.name+"说「做好了，跟我来」";
        }

        public string Destination(Booking b,Demonstration path)
        {
            var key=path.key;
            if(key.StartsWith("refuge/"))return w.destinations[data.facilities.Host(Kind.Lobby)==null?1:0];
            if(key.StartsWith("exit/"))return w.destinations[2];
            if(key.EndsWith("/seat"))return w.destinations[3];
            if(key.Contains("/bed/")||b.leg==3)
            {
                int index=0;
                foreach(var p in data.plots)if(p.kind==Kind.Room){index++;if(p.id==b.roomId)break;}
                return string.Format(w.room,index)+" · "+w.destinations[key.Contains("/bed/")?4:5];
            }
            return w.destinations[6+Mathf.Clamp(b.leg,0,2)];
        }
        internal bool AcceptWish(Booking b)
        {
            if(!GuestWish.Accept(data,b))return false;
        selectedIdea=b.visit;
            saveQuest();
            return true;
        }
        void Tasks(bool swimming)
        {
            Text("guestTitle",w.needs);
            bool any=false;
            var world=data.facilities;
            foreach(var b in data.bookings)
            {
                if(b.waiting&&!world.paths.Failed(b))
                {
                    any=true;
                    var issue=Row(list,b.name,w.helpDesk);
                    TrackButton(issue,b.id);
                    ActionButton(issue,w.fix,()=>page(2));
                    if(b.phase!=Stay.InRoom)continue;
                }
                if(world.paths.Failed(b))
                {
                    any=true;
                    var error=Row(list,b.name,Destination(b,world.paths.Failure(b))+" · "+w.blockedRoute);
                    TrackButton(error,b.id);
                    if(!swimming)ActionButton(error,w.leadRoute,()=>lead(b));
                    if(b.phase!=Stay.InRoom)continue;
                }
                if(b.phase>Stay.Empty && b.phase<Stay.InRoom && SeasonCatalog.Current.Find(b.visit) is VisitOffer announced)
                {
                    any=true;
                    var notice=Row(list,announced.Badge+b.name+" · "+announced.title,GuestStep(b,announced));
                    TrackButton(notice,b.id);
                    if(data.messages.Find(b.id)!=null)ActionButton(notice,"查看信息",()=>ReadMail(b.id));
                }
                if(b.phase<Stay.InRoom||b.phase>=Stay.Leaving)continue;
                if(b.phase==Stay.Finished || b.visit=="ordinary")continue;
                var offer = SeasonCatalog.Current.Find(b.visit);
                if(offer==null)continue;
            any=true;
            var letter=Row(list,offer.Badge+b.name+" · "+offer.title,GuestStep(b,offer));
            TrackButton(letter,b.id);
            if(b.request)ActionButton(letter,"灵感册",()=>OpenIdea(b.visit));
            if(data.messages.Find(b.id)!=null)ActionButton(letter,"查看信息",()=>ReadMail(b.id));
        }
        if(data.season.plans.Exists(id=>!data.season.completed.Contains(id) &&
            !data.bookings.Exists(b=>b.visit==id && b.phase!=Stay.Empty)))
        {
            any=true;
            ActionButton(list,"离岛客人的心愿 · 灵感册",()=>page(7));
        }
        if(!any)
            {
                Lead(w.emptyTasks);
                if(swimming||data.stay!=Stay.Empty)ActionButton(list,w.checkIn,()=>page(2));
            }
        }
    }
}
