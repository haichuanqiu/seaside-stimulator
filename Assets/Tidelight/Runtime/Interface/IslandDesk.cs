using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tidelight
{
    [Serializable] internal sealed class DeskWords
    {
        public string unique,pierEdge,dry,steep,palmBlock,safeZone,wallOnly,move,children,snap,free,resting,confirmDinner,claimDinner,arrivalTime,departed;
        public string track,untrack,inspect,submit,placeAtBeach,goInvite,repairHotel,routeHelp,
            mandatory,applyUpgrade,readyTask,missingRoom,helpDesk;
        public string assignRoom,chooseRoom,startPoint;
        public string[] destinations,activities,sections,names,state;
        public string blockedRoute,leadRoute,walkStart,walkEnd,failedRoute,recorded,dinnerDone,planPlaced,noPlan,beachOnly,onTable,removeCandle,missingDesk,progressDinner,menuDinner,light,snuff,front,fix,waiting,routeIn;

        public string conchGoal,facilities,buildFor,afford,wash,tide,apply,seek,earn,tomorrow,brief,restore,acceptOpening,confirmOpening,inProgress,reviewReady,completed,offered,prize,taskLink,seeTask,checkIn,privateLevel,privatePerks,hotelLevel,hotelPerks,upgrade,maxLevel;
        public string letter,openingTitle,levelName,noRooms,availableRoom,incoming,readyRoom,wishName,wishDetail,land,book,room,empty,unavailable,accept,nights,when,needs,emptyTasks,take,invite,place,busy,pay,
            open,progress,done,sell,visit,first,second,total,islandName,filter,locked;
    }

    // Static layout lives in Shore.uxml. Only the variable room, booking and recipe rows are repeated.
    internal sealed class IslandDesk
    {
        readonly VisualElement root,list,ledger;
        readonly Island data;
        readonly DeskWords w;
        readonly Design[] designs;
        readonly Action<int> page;
        readonly Action<string> accept;
        readonly Action commit,saveQuest,paid;
        readonly Action<Kind> build;
        readonly Action<Booking> lead;
        readonly ReefNotebook notebook;
        readonly string[] keys={"build","hotel","journal","tasks","island"};
        public bool Visible {get;private set;}

        internal IslandDesk(VisualElement root,Island island,DeskWords words,IslandPlay.ReefWords reef,
            Design[] designs,Sprite[] sprites,Action<int> open,Action<string> reserve,Action save,Action guestCommit,Action<Kind> start,Action<Booking> teach,Action paid)
        {
            this.root=root;data=island;w=words;this.designs=designs;page=open;accept=reserve;commit=guestCommit;saveQuest=save;build=start;lead=teach;this.paid=paid;
            list=root.Q("deskList");
            ledger=root.Q("roomList");
            var levels=root.Q("deskFrame");
            levels.RegisterCallback<GeometryChangedEvent>(e=>{
                levels.EnableInClassList("stacked",e.newRect.width<920);
                levels.EnableInClassList("shortPage",e.newRect.height<660);
            });
            IslandInk.Bind(root);
            root.Q<Button>("tracking").clicked+=()=>ToggleTracking(Opening);
            root.Q<Button>("acceptOpening").clicked+=()=>{
                if(!data.opening.Accept())return;
                data.trackedQuest=Opening;
                save();
                page(3);
            };
            root.Q<Button>("confirmOpening").clicked+=()=>{
                if(!data.opening.Confirm()){page(3);return;}
                if(data.trackedQuest==Opening)data.trackedQuest=null;
                save();
                page(0);
            };
            root.Q<Button>("openingLink").clicked+=()=>page(3);
            root.Q<Button>("upgradeIsland").clicked+=()=>{
                if(IslandUpgrade.Confirm(data,quotedCost))save();
                page(0);
            };
            root.Q<Button>("islandNext").clicked+=()=>page(data.Level>=2?2:0);
            foreach(var kind in OpeningQuest.RequiredBuildings)
                root.Q<Button>(FacilityId(kind)+"Build").clicked+=()=>{
                    var replacement=data.facilities.Repair(kind);
                    if(data.opening.Status==OpeningQuest.Stage.Active&&!data.facilities.Ready(kind)&&data.money>=designs[(int)replacement].cost)build(replacement);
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
            root.Q("deskFrame").EnableInClassList("reading",reading);
            Show("deskBackdrop",reading);
            Show("desk",reading);
            Show("deskFrame",reading);
        }

        public void Hide()
        {
            SetReading(false);
        }

        public void Open(int section,bool swimming)
        {
            SetReading(true);
            bool research=section>=5;
            bool hotel=section==1||section==2;
            bool tasks=section==3;
            bool showProgress=section==0||data.Level<2;
            root.Q("deskFrame").EnableInClassList("spread",!research);
            Show("deskHeader",research);
            Show("notebook",research);
            Show("pager",research);
            Show("islandScroll",!research);
            if(research)
            {
                Text("deskTitle",w.sections[2]);
                root.Q("mixTab").EnableInClassList("active",section==5);
                root.Q("giantTab").EnableInClassList("active",section==6);
                notebook.Open(section==6);
                return;
            }

            root.Q<ScrollView>("islandScroll").scrollOffset=Vector2.zero;
            Show("perks",section==0);
            Show("taskPage",tasks);
            Show("guide",tasks&&!swimming);
            Show("onLand",tasks&&swimming);
            Show("hotelPage",hotel);
            Show("requirements",showProgress);
            Show("guestPage",!showProgress);
            Show("deskLead",false);
            list.Clear();
            ledger.Clear();
            if(hotel)Rooms();
            if(tasks)
            {
                Text("taskTitle",w.sections[3]);
                Text("onLand",w.land);
            }
            if(section==0)Levels();
            if(showProgress)OpeningPage(tasks,hotel);
            else if(hotel)Reservations();
            else Tasks(swimming);
        }

        void Text(string key,string text)=>root.Q<TextElement>(key).text=text;

        VisualElement Row(VisualElement parent,string title,string detail,Texture2D icon=null)
        {
            var row=new VisualElement();row.AddToClassList("deskRow");
            if(icon)
            {
                var pic=new VisualElement();pic.AddToClassList("deskPic");
                pic.style.backgroundImage=icon;row.Add(pic);
            }
            var body=new VisualElement();body.AddToClassList("deskBody");
            body.Add(new Label(title));
            if(detail!=""){var sub=new Label(detail);sub.AddToClassList("deskSub");body.Add(sub);}
            row.Add(body);parent.Add(row);
            return row;
        }
        static void ActionButton(VisualElement row,string name,Action callback)
        {
            var b=new Button(callback){text=name};b.AddToClassList("deskAction");row.Add(b);
        }
        int quotedCost;
        static string FacilityId(Kind kind)=>kind switch
        {
            Kind.Pier=>"pier",Kind.Lobby=>"lobby",Kind.Room=>"room",
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };

        void Levels()
        {
            bool open=data.Level>=2;
            Text("isleName",w.islandName);
            Text("isleLevel",string.Format(w.levelName,data.Level));
            Text("privateNumber","1");
            Text("hotelNumber","2");
            Text("privateLevel",w.privateLevel);
            Text("privatePerks",w.privatePerks);
            Text("hotelLevel",w.hotelLevel);
            Text("hotelPerks",w.hotelPerks);
            root.Q("hotelStage").EnableInClassList("upcoming",!open);
        }

        void OpeningPage(bool tasks,bool hotel)
        {
            var quest=data.opening;
            bool review=tasks&&quest.Status!=OpeningQuest.Stage.Offered;
            bool upgrade=!tasks&&!hotel&&data.Level==1;
            Show("tracking",tasks&&review&&!quest.Completed);
            Text("tracking",TrackLabel(Opening));
            Show("acceptOpening",tasks&&!review);
            Show("checklist",review);
            Show("confirmOpening",review&&!quest.Completed);
            Show("upgradeProgress",upgrade);
            Show("upgradeIsland",upgrade);
            Show("islandNext",hotel||data.Level>=2);
            Show("pointsHint",upgrade);
            Show("islandBalance",data.Level>=2);
            Show("questSummary",!review);
            Text("nextHeading",tasks?w.openingTitle:data.Level>=2?w.maxLevel:w.upgrade);
            Text("questSummary",data.Level>=2?string.Format(w.visit,data.visits):tasks?w.brief:w.prize);
            Text("islandBalance",string.Format(w.progress,data.Conches));
            Text("islandNext",data.Level>=2?w.checkIn:w.sections[4]);
            Text("acceptOpening",w.acceptOpening);
            if(review)
            {
                bool active=quest.Status==OpeningQuest.Stage.Active;
                int count=quest.Inspect(data.facilities);
                if(active&&quest.Status==OpeningQuest.Stage.Ready)saveQuest();
                Text("facilityCount",$"{count} / {OpeningQuest.RequiredBuildings.Length}");
            }
            string status=quest.Status switch{
                OpeningQuest.Stage.Completed=>w.completed, OpeningQuest.Stage.Ready=>w.reviewReady,
                OpeningQuest.Stage.Active=>w.inProgress,_=>w.offered};
            Show("questState",tasks);
            Text("questState",status);
            if(upgrade)
            {
                quotedCost=IslandUpgrade.Shortfall(data);
                Text("pointsHint",string.Format(w.tide,data.echoes,data.OnBeach,data.journal.Available));
                Text("pointsNeed",w.conchGoal);
                Text("pointsProgress",$"{data.Conches} / {IslandUpgrade.Cost}");
                root.Q("tideFill").style.width=Length.Percent(Math.Min(100,100f*data.Conches/IslandUpgrade.Cost));
                Text("mandatory",w.mandatory);
                Text("openingLink",w.openingTitle+"     ·     "+status+"    ›");
                bool enabled=IslandUpgrade.Eligible(data);
                root.Q("upgradeIsland").SetEnabled(enabled);
                Text("upgradeIsland",enabled&&quotedCost>0?string.Format(w.applyUpgrade,quotedCost):w.upgrade);
            }
            if(!review)return;
            bool pending=quest.Status!=OpeningQuest.Stage.Active;
            Text("facilityTitle",w.facilities);
            foreach(var kind in OpeningQuest.RequiredBuildings)
            {
                string id=FacilityId(kind);
                var design=designs[(int)data.facilities.Repair(kind)];
                var button=root.Q<Button>(id+"Build");
                bool done=pending||data.facilities.Ready(kind);
                bool afford=data.money>=design.cost;
                Text(id+"Need",kind==Kind.Lobby?w.front:designs[(int)kind].label);
                Text(id+"Progress",done?w.done:(data.facilities.Host(kind)!=null?design.label+"  ":"")+string.Format(afford?w.buildFor:w.afford,
                    (afford?design.cost:design.cost-data.money).ToString("N0")));
                button.EnableInClassList("built",done);
                button.SetEnabled(!done&&afford);
            }
            root.Q("confirmOpening").SetEnabled(pending);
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
                if(b!=null&&b.BeforeBoat(data))detail=b.name+"   ·   "+string.Format(w.arrivalTime,b.arrival);
                if(b!=null&&b.phase>=Stay.InRoom&&b.phase<Stay.Leaving)
                    detail+="\n"+string.Format(w.when,data.day-b.arrival+1,b.departure);
                var row=Row(ledger,string.Format(w.room,i+1),detail,designs[(int)Kind.Room].icon);
                if(!good)
                {
                    var f=data.facilities.Building(room);
                    var kind=data.facilities.Get(f.slots[0])==null?Kind.Bed:Kind.Lantern;
                    ActionButton(row,designs[(int)kind].label,()=>build(kind));
                }
            }
        }
        void Reservations()
        {
            int free=data.FreeRoom();
            Text("guestTitle",w.book);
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
                        guest.room=index;guest.roomId=room.id;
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
                        var part=data.facilities.Repair(k);
                        ActionButton(list,designs[(int)part].label,()=>build(part));
                    }
                return;
            }
            Lead(free<0?w.unavailable:string.Format(w.availableRoom,string.Format(w.room,free+1)));
            int shown=0;
            for(int i=0;shown<3;i++)
            {
                int id=(i+data.nextGuest)%w.names.Length;
                string name=w.names[id]+(i<w.names.Length?"":" "+(i/w.names.Length+1));
                if(data.bookings.Exists(b=>b.name==name))continue;
                var row=Row(list,name,w.nights);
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

        int lastRevision=-1,lastPhase;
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
                (blocked||b.waiting||b.request));
            Show("pinnedTask",show);
            if(!show)return;
            int phase=opening?(int)data.opening.Status:blocked?-1:b.waiting?-2:b.sleeping?-3:(int)b.phase;
            if(lastId==id&&lastRevision==world.Revision&&lastPhase==phase)return;
            lastRevision=world.Revision;lastPhase=phase;lastId=id;
            if(opening)
            {
                int count=0;
                var steps=new System.Collections.Generic.List<string>();
                foreach(var kind in OpeningQuest.RequiredBuildings)
                    if(world.Ready(kind)||data.opening.Status==OpeningQuest.Stage.Ready)count++;
                    else steps.Add(designs[(int)world.Repair(kind)].label);
                Text("pinnedTitle",w.openingTitle+"    "+count+" / 3");
                Text("pinnedSteps",data.opening.Status==OpeningQuest.Stage.Ready?w.submit:
                    steps.Count==0?w.inspect:string.Join("\n",steps));
                return;
            }
            Text("pinnedTitle",b.name+"  ·  "+(blocked?w.routeHelp:b.waiting?w.repairHotel:w.wishName));
            var f=world.Plan(b);
            string detail=blocked?w.blockedRoute:b.waiting?w.helpDesk:
                b.phase!=Stay.InRoom?w.state[(int)b.phase]:f==null?w.placeAtBeach:
                world.Complete(f)?w.goInvite:string.Format(w.progressDinner,world.Get(f.slots[0])!=null?1:0,
                    (world.Get(f.slots[1])!=null?1:0)+(world.Get(f.slots[2])!=null?1:0),world.Get(f.slots[3])!=null?1:0);
            Text("pinnedSteps",detail);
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
        internal void AcceptWish(Booking b)
        {
            if(b.phase!=Stay.InRoom||b.request||!data.bookings.Contains(b))return;
            b.request=true;
            data.trackedQuest=b.id;
            saveQuest();
        }
        internal void Invite(Booking b)
        {
            if(b.phase!=Stay.InRoom||!b.request||!data.bookings.Contains(b)||!data.facilities.Complete(data.facilities.Plan(b)))return;
            b.phase=Stay.Invited;
            commit();
        }
        void Tasks(bool swimming)
        {
            Text("guestTitle",w.needs);
            bool any=false;
            var world=data.facilities;
            foreach(var reward in data.dinnerRewards)
            {
                any=true;
                var card=Row(list,reward.name+"   ·   "+w.wishName,w.dinnerDone+"   ·   "+w.pay);
                card.AddToClassList("letter");
                if(!reward.confirmed)
                    ActionButton(card,w.confirmDinner,()=>{reward.confirmed=true;saveQuest();page(3);});
                else ActionButton(card,w.claimDinner,()=>{
                    if(!data.ClaimDinner(reward.id))return;
                    saveQuest();paid();page(3);
                });
            }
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
                if(b.phase<Stay.InRoom||b.phase>=Stay.Leaving)continue;
                if(b.phase==Stay.Finished)continue;
                any=true;
                var f=world.Plan(b);
                var ready=world.Complete(f);
                var detail=b.phase!=Stay.InRoom?w.state[(int)b.phase]:
                    !b.request?w.letter:f==null?w.wishDetail:ready?w.readyTask:
                    string.Format(w.progressDinner,world.Get(f.slots[0])!=null?1:0,
                    (world.Get(f.slots[1])!=null?1:0)+(world.Get(f.slots[2])!=null?1:0),world.Get(f.slots[3])!=null?1:0);
                var row=Row(list,b.name+"   ·   "+w.wishName,detail);
                row.AddToClassList("letter");
                if(b.request)TrackButton(row,b.id);
                if(b.phase!=Stay.InRoom)continue;
                if(!b.request)
                {
                    var reward=new Label(w.pay);reward.AddToClassList("reward");row.Add(reward);
                    ActionButton(row,w.take,()=>{AcceptWish(b);page(3);});
                }
                else if(f==null)
                {
                    if(!swimming)ActionButton(row,w.place,()=>{world.Select(b);build(Kind.Dinner);});
                }
                else
                {
                    if(ready)ActionButton(row,w.invite,()=>Invite(b));
                    else if(!swimming&&!ready)
                    {
                        int i=Array.FindIndex(f.slots,id=>world.Get(id)==null);
                        var k=world.Example(f,i);
                        ActionButton(row,designs[(int)k].label,()=>build(k));
                    }
                }
            }
            if(!any)
            {
                Lead(w.emptyTasks);
                if(swimming||data.stay!=Stay.Empty)ActionButton(list,w.checkIn,()=>page(2));
            }
        }
    }
}
