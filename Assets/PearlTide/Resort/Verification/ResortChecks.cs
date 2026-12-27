#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using PearlTide.Presentation;

namespace PearlResort
{
    public static class ResortChecks
    {
        [MenuItem("Tools/Pearl Tide/Verify resort interactions")]
        static void Menu() => Debug.Log(Verify());

        static void Check(bool pass, string message)
        {
            if (!pass) throw new InvalidOperationException(message);
        }

        sealed class TestTerrain : IGuestTerrain
        {
            public int Revision { get; set; }
            public bool Closed { get; set; }
            public bool Blocks(Vector3 point) => Closed;
            public Func<Vector3,float> Ground = _ => 0;
            public float HeightAt(Vector3 point) => Ground(point);
            public bool AllowsTransfer { get; set; }
            public bool TryLobbyPoint(float x, float z, out Vector3 position)
            {
                position = default;
                return false;
            }
        }

        static void VerifyNavigation()
        {
            var terrain = new TestTerrain();
            var guest = new Booking();
            var paths = new FacilityRoutes(terrain, new System.Collections.Generic.List<Demonstration>());
            var motion = new GuestMotion(terrain, paths, guest, p => p);
            var target = Vector3.right * 4;
            motion.Follow(target, .1f);
            Check(guest.position.x > 0 && motion.HasRoute, "Guest follows on land");
            var last = guest.position;
            terrain.Closed = true;
            terrain.Revision++;
            motion.Follow(target, .1f);
            Check(!motion.HasRoute && guest.position == last && !paths.Failed(guest), "Optional route invalidation");
            terrain.Closed = false;
            terrain.Revision++;
            motion.Follow(target, .1f);
            Check(guest.position.x > last.x, "Resume after terrain change");
            motion.Follow(guest.position, .1f);
            Check(!motion.HasDestination && motion.Direction == Vector3.zero, "Stop near player");
            terrain.Closed = true;
            Check(!motion.Walk("bed", target, .1f) && paths.Failed(guest), "Blocked mandatory route");
            motion.ClearRoute();
            Check(!paths.Failed(guest), "Cancel route");

            // Two long piers lead to the same beach, far outside the direct crossing.
            terrain.Closed=false;
            terrain.AllowsTransfer=true;
            terrain.Ground=p=>p.z>=22 || (p.z>=-1 && (Mathf.Abs(p.x)<1 || Mathf.Abs(p.x-12)<1)) ? 1 : -3;
            guest.position=Vector3.zero;
            var room=Vector3.right*12;
            var walk=paths.Find(guest,"suite",room);
            Check(walk!=null && walk.Exists(p=>p.z>=22) && walk.TrueForAll(p=>terrain.HeightAt(p)>0),
                "Walk around the bay via the shore before requesting a transfer");
            guest.position=room;
            Check(paths.Find(guest,"escort",Vector3.zero,true)?.Exists(p=>p.z>=22)==true,
                "Escort can return along the same boardwalks");
            // A floor seam narrower than a sample must never change travel mode.
            terrain.Ground=p=>1;
            var seam=new GuestMotion(terrain,paths,guest,p=>new Vector3(p.x,-1,p.z));
            seam.Walk("seam",Vector3.zero,.05f);
            Check(!guest.transfer && guest.position.y==1,"Keep walking across a deck seam");
            terrain.Ground=p=>Mathf.Abs(p.z)<=1 && (Mathf.Abs(p.x)<=1 || Mathf.Abs(p.x-12)<=1) ? 1 : -3;
            Check(paths.Find(guest,"escort",Vector3.zero,true)==null,"No ferry for optional trips");
            Check(paths.Find(guest,"return",Vector3.zero)?.Exists(p=>terrain.HeightAt(p)<0)==true,
                "Detached decks still allow a transfer");
            seam.Walk("return",Vector3.zero,.05f);
            Check(guest.transfer,"Use the tender only on a transfer route");
        }

        static void VerifyDiscovery()
        {
            var island = new Island { islandId = "test", reef = new ReefGarden() };
            int rewards = 0;
            OceanJournal.Connect(island, null, () => rewards++);
            var journal = OceanJournal.Connect(island, null, () => rewards++);
            var piece = new Plug();
            var coral = new Reef { stage = ReefStage.Base, age = 1, stock = new() {0, 0, 0, 0} };
            coral.plugs.Add(piece);
            Check(island.reef.Clean(coral, 2, piece) && coral.stage == ReefStage.Colony, "Coral maturity");
            Check(rewards == 1 && journal.Available == 1, "Multiple journal subscriptions");
        }

        static void VerifyGuestUnlocks()
        {
            var catalog=SeasonCatalog.Current;
            var rights=catalog.Unlocks;
            var fresh=new IslandSeason();
            foreach(string key in new[]{"arrival-dock","reception-center","sea-house","bed","wall-lantern",
                "boardwalk","straight-stairs","house-block-plain","house-block-ridge","finish.plaster","finish.wood","finish.clay"})
                Check(rights.Allows(fresh,key),"Missing starter item "+key);
            foreach(var offer in catalog.guests)
            {
                var test=new Island();
                var guest=new Booking{id="test",visit=offer.id,phase=Stay.InRoom};
                test.bookings.Add(guest);
                Check(Resources.Load<Texture2D>("PearlResort/Samples/"+offer.target),"Missing example for "+offer.id);
                Check(!string.IsNullOrWhiteSpace(offer.thought) && GuestUnlocks.Names(offer.blueprint).Length>0 && GuestUnlocks.Names(offer.Thanks()).Length>0,
                    "Missing bundle "+offer.id);
                foreach(var key in offer.blueprint)
                    Check(!rights.Allows(test.season,key),"Unlocked before receiving plan "+key);
                int budget=test.money, turnover=test.season.sales;
                Check(GuestWish.Accept(test,guest) && !GuestWish.Accept(test,guest),"Accept once "+offer.id);
                Check(test.money==budget+offer.allowance && test.season.sales==turnover,"Preparation grant "+offer.id);
                foreach(var key in offer.blueprint)
                    Check(rights.Allows(test.season,key),"Missing with plan "+key);
                string needed=offer.target switch
                {
                    "restaurant-chair"=>"restaurant-chair","sofa"=>"ivory-sofa", "slide"=>"water-slide","net"=>"overwater-hammock",
                    "hammock"=>"hammock","swing"=>"hanging-chair","vine"=>"climbing-bougainvillea",
                    "sunken"=>"undersea-platform","corner"=>"house-block-plain","dinner"=>"restaurant-table",
                    _=>"arrival-dock"
                };
                Check(rights.Allows(test.season,needed),"Unreachable request "+offer.id);
                if(offer.target=="dinner")Check(rights.Allows(test.season,"restaurant-chair") &&
                    rights.Allows(test.season,"lesson-supper"),"Dinner plan must be usable on acceptance");
                foreach(var key in offer.Thanks())
                    Check(!rights.Allows(test.season,key),"Early thank-you "+key);
                Check(test.season.Finish(guest) && !test.season.Finish(guest),"Finish once "+offer.id);
                var restored=JsonUtility.FromJson<IslandSeason>(JsonUtility.ToJson(test.season));
                restored.Validate();
                foreach(var key in offer.Thanks())
                    Check(rights.Allows(restored,key),"Missing reward after reload "+key);
                Check(GuestUnlocks.Names(offer.blueprint,restored)=="" && GuestUnlocks.Names(offer.Thanks(),restored)=="",
                    "Duplicate grant after reload "+offer.id);
            }
            for(int level=2;level<=7;level++)
            {
                var late=new Island{level=level};
                late.opening.Accept();
                late.opening.Inspect(_=>true);
                late.opening.Confirm();
                late.season.sales=IslandUpgrade.Target(late);
                int required=Array.FindAll(catalog.guests,g=>g.level==level && g.requiredForUpgrade).Length;
                Check(required>0 && IslandUpgrade.Remaining(late)==required && !IslandUpgrade.Confirm(late,level),
                    "Sales cannot skip tasks at level "+level);
                foreach(var offer in catalog.guests)
                {
                    if(offer.level!=level || !offer.requiredForUpgrade)continue;
                    Check(!IslandUpgrade.Eligible(late),"Pending "+offer.id);
                    late.season.Finish(new Booking{visit=offer.id});
                }
                Check(IslandUpgrade.Confirm(late,level) && !IslandUpgrade.Confirm(late,level),"Upgrade once at level "+level);
                if(level==7)Check(!IslandUpgrade.Eligible(late),"Maximum level");
            }
            var shared=new IslandSeason();
            shared.plans.Add("lounge");
            Check(rights.Allows(shared,"ivory-sofa") && !rights.Allows(shared,"lagoon-sofa") &&
                !rights.Allows(shared,"lesson-supper") && !rights.Allows(fresh,"ivory-sofa"),"Guest and island isolation");
        }

        static void VerifySeason(Island island,Scene scene)
        {
            VerifyGuestUnlocks();
            var wild=new Island();
            wild.plots.Add(new Plot{kind=Kind.Flower,authored=true});
            wild.reef.Add(ReefStage.Colony,Vector3.zero,0);
            Check(!IslandUpgrade.Flower(wild) && !IslandUpgrade.Coral(wild),"Wild plants cannot skip the tutorial");
            wild.reef.pieces[0]=1;
            Check(wild.reef.Insert(wild.reef.Add(ReefStage.Nursery,Vector3.zero,0),0,0) &&
                IslandUpgrade.Coral(wild) && !IslandUpgrade.Flower(wild),"Player-planted coral");
            var guest=new Booking{visit="ordinary",phase=Stay.InRoom};
            island.bookings.Add(guest);
            Check(!GuestWish.Accept(island,guest),"Regular guest requests");
            island.bookings.Clear();
            var catalog=SeasonCatalog.Current;
            Check(catalog.levels.Length==8 && catalog.sales.Length==7,"Island milestones");
            island.opening.Accept();island.opening.Inspect(_=>true);island.opening.Confirm();
            island.level=2;
            island.season.sales=IslandUpgrade.Target(island);
            Check(!IslandUpgrade.Eligible(island),"Missing teaching requests");
            foreach(var offer in catalog.guests)
                if(offer.level==2 && offer.Teaching)island.season.Finish(new Booking{visit=offer.id});
            island.season.sales--;
            Check(!IslandUpgrade.Eligible(island),"Sales gate");
            island.season.sales++;
            Check(IslandUpgrade.Confirm(island,2) && !IslandUpgrade.Confirm(island,2),"Upgrade once");
            island.season.Finish(new Booking{visit="giftSeat"});
            island.season.Finish(new Booking{visit="giftSeat"});
            Check(island.season.presets.Count==1,"One preset");
            Check(island.season.Finish(new Booking{visit="sunset"}) && island.season.presets.Count==1,"Travel grants no plant");
            var state=island.season;
            state.photos.Add("test");
            Check(!state.Publish("test",3,200) && state.Publish("test",4,200),"Publish after unlock");
            state.Settle(200+60*600);state.Settle(200+60*600);
            Check(state.credit==480,"Eight-hour limit");
            Check(state.Publish("test",4,200+60*600),"Unpublish");
            state.Settle(200+60*700);
            Check(state.credit==480,"Inactive income");
            var prefab=Resources.Load<GameObject>("PearlResort/ShoreSession");
            var owner=((GameObject)UnityEngine.Object.Instantiate(prefab,scene)).GetComponent<IslandPlay>();
            owner.testSession=true;
            owner.data=island;
            owner.actor=owner.transform;
            owner.words=JsonUtility.FromJson<IslandPlay.Words>(owner.copy.text);
            owner.beach=new ShoreTerrain(owner.gameObject.AddComponent<MeshCollider>(),System.Array.Empty<ShorePatch>());
            owner.ui=owner.GetComponent<UIDocument>().rootVisualElement;
            Check(owner.ui.Q("amenities")==null && owner.ui.Q("buildBar")==null && owner.ui.Q("ideas")!=null,"One workshop and an idea book");
            owner.PrepareOutings(Vector3.zero);
            var waters=owner.Outings.Waters;
            island.fish=3;
            state.catchByKind[2]=3;
            Check(waters.Assemble(2) && !waters.Assemble(2) && owner.SchoolCapacity(2)==1 &&
                island.fish==0 && state.catchByKind[2]==0,"Assemble a school once");
            Check(waters.StockCount==1,"Only assembled schools count toward stock");
            for(int i=0;i<3;i++)Check(waters.Species(FishingWaters.Heading(i*120))==i,"Habitat");
            IslandDesk desk=null;
            Kind? requested=null;
            desk=new IslandDesk(owner,owner.ui,island,owner.words.desk,owner.words.reef,owner.designs,
                owner.coralIcons,i=>desk.Open(i,false),null,()=>{},k=>requested=k,null);
            void Click(Button button)
            {
                using var submit=NavigationSubmitEvent.GetPooled();
                submit.target=button;
                button.SendEvent(submit);
            }
            desk.Open(0,false);
            Check(owner.ui.Q("seasonRows").childCount==8 && owner.ui.Q("mapGoals").childCount>2,"Stage panel");
            desk.OpenSeasonTab(1);desk.OpenSeasonTab(2);desk.OpenSeasonTab(3);
            Check(owner.ui.Q("seasonRows").childCount==1,"Photo panel");
            var host=new Booking{visit="sunset",name="小满",id="a",phase=Stay.InRoom,request=true};
            var incoming=new Booking{visit="lounge",name="米拉",id="b",phase=Stay.Sailing,arrival=island.day+1};
            island.bookings.Add(host);
            island.bookings.Add(incoming);
            Check(owner.ui.Q("nav").Q<Button>("messages")!=null,"Inbox in resort menu");
            desk.OpenInbox();
            Check(owner.ui.Q<ScrollView>("mailList").childCount==0,"Offers do not generate conversations");
            island.messages.Arrive(island,host);
            island.messages.CheckIn(island,host);
            desk.Open(3,false);
            Check(owner.ui.Q("deskList").Query<Button>().ToList().FindAll(b=>b.text=="查看信息").Count==1,
                "Pre-arrival reservation is not a chat");
            incoming.phase=Stay.Arriving;
            island.messages.Arrive(island,incoming);
            island.messages.Arrive(island,incoming);
            Check(island.messages.Find("b").lines.Count==1,"One greeting on docking");
            incoming.phase=Stay.InRoom;
            island.messages.CheckIn(island,incoming);
            desk.UpdateMessages(true);
            Check(owner.ui.Q<Label>("messageCount").text=="4","Unread counter");
            desk.Open(3,false);
            Click(owner.ui.Q("deskList").Query<Button>().ToList().FindLast(b=>b.text=="查看信息"));
            Check(owner.ui.Q("mailPage").style.display.value==DisplayStyle.Flex &&
                owner.ui.Q<Label>("mailFrom").text=="米拉" &&
                owner.ui.Q<ScrollView>("mailContent").contentContainer[1].Q<Label>("bubble").text==catalog.Find("lounge").chat &&
                island.messages.Find("a").unread==2 && island.messages.Find("b").unread==0,"Read only selected contact");
            Click(owner.ui.Q<Button>("chatSend"));
            var copy=JsonUtility.FromJson<GuestChat>(JsonUtility.ToJson(island.messages));
            Check(copy.Find("b").lines.Count==4 && copy.Find("b").lines[2].mine &&
                !copy.Reply(island,copy.Find("b")) && copy.Find("a").unread==2,"Reply and read receipts persist");
            Check(owner.ui.Q("mailLinks").Q<Button>().text=="去找米拉" && !incoming.request,"Blueprint still requires meeting");
            island.trackedQuest=incoming.id;
            desk.PresentTracking(true);
            Check(island.Current==incoming && owner.ui.Q<Label>("pinnedSteps").text.Contains("聊聊"),"Tracked arrival");
            incoming.request=true;
            desk.PresentTracking(true);
            Check(owner.ui.Q<Label>("pinnedSteps").text.Contains("组合沙发"),"Tracking switches when blueprint accepted");
            island.trackedQuest=null;
            incoming.request=false;
            incoming.phase=Stay.Sailing;
            Click(owner.ui.Q<Button>("mailBack"));
            Check(owner.ui.Q("mailPage").style.display.value==DisplayStyle.None &&
                owner.ui.Q("taskPage").style.display.value==DisplayStyle.Flex,"Back to tasks");
            desk.Open(0,false);
            Click(owner.ui.Q("seasonButtons").Query<Button>().ToList().Find(b=>b.text=="查看信息"));
            Check(owner.ui.Q<ScrollView>("mailList").contentContainer.childCount==2,"Only arrived contacts");
            Check(owner.ui.Q<Label>("mailFrom").text=="小满" &&
                owner.ui.Q("mailLinks").childCount==2,"Accepted wish links");
            Click(owner.ui.Q("mailLinks").Q<Button>());
            Check(island.trackedQuest=="a" && owner.ui.Q<Label>("mailFrom").text=="小满","Track without losing the letter");
            Click(owner.ui.Q("mailLinks").Q<Button>());
            Check(island.trackedQuest==null,"Untrack the selected guest");
            desk.OpenInbox();
            Check(owner.ui.Q<Button>("mailBack").style.display.value==DisplayStyle.None &&
                owner.ui.Q<Label>("mailFrom").text=="小满","Menu remembers selection");
            incoming.phase=Stay.InRoom;
            island.season.completed.Remove(incoming.visit);
            owner.renovate=()=>{};
            Check(desk.AcceptWish(incoming),"In-person acceptance");
            desk.Open(7,false);
            Check(owner.ui.Q("ideaGrid").childCount>0 && owner.ui.Q<Button>("ideaBuild").text=="布置蓝图" && owner.ui.Q<Button>("ideaShoot").text=="拍摄","Inspiration book has construction shortcut");
            island.season.plans.Add("dinner");
            desk.Open(7,false);
            Click((Button)owner.ui.Q("ideaGrid")[0]);
            Check(owner.ui.Q<Label>("ideaTitle").text==catalog.Find("dinner").title &&
                owner.ui.Q("ideaPreview").style.backgroundImage.value.texture &&
                owner.ui.Q<Label>("ideaBadge").text=="示例图","Grid selects a rendered example");
            island.season.plans.Remove("dinner");
            owner.renovate=null;
            island.bookings.Clear();
            Check(island.messages.contacts.Count==2,"Checkout preserves history");
            var regular=new Booking{visit="ordinary",name="明月",id="trip",phase=Stay.Arriving};
            var messages=new GuestChat();
            messages.Arrive(island,regular);
            regular.phase=Stay.InRoom;
            messages.CheckIn(island,regular);
            regular.phase=Stay.Leaving;
            messages.Leave(island,regular);
            regular.id="return";
            messages.Arrive(island,regular);
            Check(messages.contacts.Count==1 && messages.Find("return").lines.Count==4 &&
                messages.Find("trip")==null,"Return visits reuse the contact without stale booking links");
            Check(owner.Outings.Preparation("sunset")!=null,"Cruise needs stop");
            desk.Open(0,false);
            island.level=2;
            desk.OpenSeasonTab(1);
            var ports=owner.ui.Q("seasonRows");
            Check(!waters.Contains(waters.stops[0]) && ports.Query<Button>().ToList().Count==0 &&
                !waters.CanMove(waters.center,waters.stops[0],false),"Early island boundary");
            island.level=3;
            desk.OpenSeasonTab(1);
            Check(waters.Contains(waters.stops[0]) && !waters.Contains(waters.stops[1]) &&
                ports.Query<Button>().ToList().Count==1,"First sea expansion");
            Click(ports.Q<Button>());
            Check(state.route.Count==1 && state.route[0].site==0 && owner.Outings.ValidRoute() &&
                owner.ui.Q<Label>("seaStop0").text.StartsWith("1"),"Chart plots island route");
            var leg=waters.Course(waters.Port,waters.stops[0]);
            Check(leg.Length>600 && Vector3.Distance(leg.Sample(1),waters.stops[0])<.01f,"Fast forward to destination");
            var originalActor=owner.actor;
            owner.actor=new GameObject("Test passenger").transform;
            owner.actor.SetParent(originalActor,false);
            owner.eye=new GameObject("Test cruise camera").AddComponent<Camera>();
            owner.eye.transform.SetParent(originalActor,false);
            owner.eye.enabled=false;
            using(var cruise=new IslandCruise(owner,waters))
            {
                int frames=0;
                foreach(var heading in cruise.Travel(0,()=>true))
                    Check(++frames==1,"Fast forward should skip travel");
                cruise.Arrive(0,false);
                Check(frames==1 && Vector3.Distance(cruise.Landing,waters.stops[0])<2 &&
                    Vector3.Distance(owner.actor.position,waters.stops[0])<4,"Boat and passenger arrive together");
            }
            owner.actor=originalActor;
            island.level=5;
            Check(waters.Contains(waters.stops[1]) && waters.Contains(waters.stops[2]),"Outer sea expansion");
            island.level=3;
            Check(owner.Outings.Preparation("sunset")==null && owner.Outings.Preparation("tuna")!=null,"Correct stop");
            var art=Resources.Load<SeaLifeArt>("PearlResort/SeaLife");
            Check(art && art.sailboat && art.whale && art.tuna && art.fish.Length==3 && Array.TrueForAll(art.fish,x=>x),"Sea life prefabs");
            island.opening=new();island.level=1;
            island.season=new();
            island.reef.planted=false;
            desk.Open(3,false);
            Click(owner.ui.Q<Button>("acceptOpening"));
            Check(island.opening.Status==OpeningQuest.Stage.Active && island.trackedQuest=="opening" &&
                requested==null,"Accept without selecting a building");
            Click(owner.ui.Q<Button>("openingCatalog"));
            Check(requested==Kind.Lobby,"Open the catalog for the first missing facility");
            ShoreService Point(ShoreRole role)=>new ShoreService(role,role.ToString(),Vector3.zero,0,Vector3.zero);
            var ready=new[]{Point(ShoreRole.Reception),Point(ShoreRole.Pier),Point(ShoreRole.Suite)};
            island.facilities.RefreshServices(ready);
            desk.Open(3,false);
            Check(island.opening.Status==OpeningQuest.Stage.Ready && !IslandUpgrade.Eligible(island),"Manual inspection required");
            island.facilities.RefreshServices(new[]{ready[0],ready[1]});
            Click(owner.ui.Q<Button>("confirmOpening"));
            Check(island.opening.Status==OpeningQuest.Stage.Active && !IslandUpgrade.Eligible(island),"Missing room blocks stale confirmation");
            island.facilities.RefreshServices(ready);
            desk.Open(3,false);
            Click(owner.ui.Q<Button>("confirmOpening"));
            Check(island.opening.Completed && IslandUpgrade.Remaining(island)==2,"Opening enables gardening objectives");
            island.season.flower=true;
            Check(!IslandUpgrade.Eligible(island),"Planting one type is not enough");
            island.reef.planted=true;
            desk.Open(0,false);
            var upgrade=owner.ui.Query<Button>().ToList().Find(b=>b.text=="升至 2 级");
            Check(upgrade!=null && upgrade.enabledSelf,"Upgrade button enabled");
            Click(upgrade);
            Check(island.Level==2,"First promotion from the island panel");
            island.facilities.RefreshServices(Array.Empty<ShoreService>());
            island.trackedQuest=null;
            island.reef.planted=false;
            island.opening=new();island.level=1;
            island.season=new();
        }

        static void VerifySharedIdeas()
        {
            var island=new Island{level=8,day=3};
            var first=new Booking{id="one",visit="slide",name="夏树",phase=Stay.InRoom};
            var second=new Booking{id="two",visit="giftPool",name="海蓝",phase=Stay.InRoom};
            Check(SeasonCatalog.Current.Find("giftSeat").BlueprintId=="restaurant-chair" &&
                SeasonCatalog.Current.Find("lounge").BlueprintId=="ivory-sofa","Distinct woodworking and reading wishes");
            island.bookings.Add(first);island.bookings.Add(second);
            island.facilities=new Facilities(island,new FacilityStore(),_=>0);
            var one=new GuestStay(island,first,p=>p,null);
            var two=new GuestStay(island,second,p=>p,null);
            bool present=false;
            island.Ideas.Bind(offer=>offer.BlueprintId=="water-slide" && present);
            Check(GuestWish.Accept(island,first) && GuestWish.Accept(island,second),"Shared blueprint acceptance");
            Check(!one.Lead(),"Cannot lead before preparation");
            present=true;
            island.Ideas.Refresh();island.Ideas.Refresh();
            Check(island.season.shots.Count==0 && island.Ideas.Ready(first.visit) && island.Ideas.Ready(second.visit) &&
                island.season.completed.Count==0,"One slide, two independent promises, no auto-completion");
            island.season.photos.Add("test-shot");
            island.season.RecordShot(first.visit,"test-shot");
            Check(island.season.shots.Count==1 && island.season.completed.Count==0 && island.Follower==null,
                "Photograph records only its inspiration");
            Check(island.Follower==null && one.Lead() && island.Follower==first && !two.Lead(),"Only approached guest follows");
            one.PauseWish();
            Check(island.Follower==null && island.season.completed.Count==0 && one.Lead(),"Pause and resume without rewards");
            int before=island.money;
            Check(!GuestWish.CompleteExperience(island,second,"slide") &&
                !GuestWish.CompleteExperience(island,first,"sofa") && island.money==before,"No reward for wrong guest or object");
            Check(GuestWish.CompleteExperience(island,first,"slide") && island.money>before &&
                !GuestWish.CompleteExperience(island,first,"slide"),"Only one reward per experience");
            Check(!island.Ideas.Ready(first.visit) && island.Ideas.Ready(second.visit),"Slide remains reusable");
            Check(two.Lead() && island.Follower==second,"Second guest needs a separate conversation");
            two.PauseWish();
            one.Dispose();two.Dispose();
            present=false;island.Ideas.Refresh();
            Check(!island.Ideas.Ready(second.visit),"Removed slide");
            island.messages.Leave(island,second);
            island.bookings.Remove(second);
            var loaded=JsonUtility.FromJson<Island>(JsonUtility.ToJson(island));
            var offer=SeasonCatalog.Current.Find(second.visit);
            Check(loaded.season.shots.Count==1 && loaded.season.shots[0].visit==first.visit,"Shot survives reload");
            loaded.Ideas.Bind(offer=>offer.BlueprintId=="water-slide");
            loaded.messages.Find(second.id).retryDay=loaded.day;
            Check(loaded.Ideas.CanRecall(offer) && loaded.Ideas.Recall(offer) &&
                !loaded.Ideas.Recall(offer) && SeasonCatalog.Current.Offer(loaded,offer.name)==offer,"Recall after reload");
        }

        public static string Verify()
        {
            VerifyNavigation();
            VerifySharedIdeas();
            VerifyDiscovery();
            var opening = new OpeningQuest();
            Check(!opening.Confirm() && opening.Accept() && !opening.Accept(), "Opening accepted once");
            opening.Inspect(_ => true);
            opening.Inspect(k => k != Kind.Room);
            Check(!opening.Confirm(), "Opening must recheck removed facilities");
            opening.Inspect(_ => true);
            Check(opening.Confirm() && !opening.Confirm(), "Opening confirmation");
            var scene = EditorSceneManager.NewPreviewScene();
            string folder = Path.Combine(Path.GetTempPath(), "PearlTide-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var island = new Island { islandId = "check" };
                var store = new FacilityStore { islandId = island.islandId };
                var guest = new Booking { id = "guest", visit="net", phase = Stay.InRoom };
                island.bookings.Add(guest);
                var world = island.facilities = new Facilities(island,
                    store, _ => 0);
                VerifySeason(island,scene);
                island.bookings.Add(guest);
                Check(GuestWish.Accept(island,guest), "Accept");
                var pot = new Plot { id = "flower", kind = Kind.Flower, growth = 2 };
                var flower=new GameObject("Test plant");
                SceneManager.MoveGameObjectToScene(flower,scene);
                var plant=flower.AddComponent<GardenPlant>();
                plant.Bind(pot);
                Check(plant.TryWater(false) && GardenPlant.NewDay(pot,false) &&
                    plant.TryHarvest(out var harvest) && harvest == Item.Seed && !plant.TryHarvest(out _), "Plant cycle");
                island.plots.Add(pot);
                island.plots.Add(new Plot { id = "transient", service = true });
                string path = Path.Combine(folder,"check.json");
                island.season.route.Add(new SeaStop{site=1,seconds=15});
                island.season.catchByKind[1]=2;
                island.season.schoolStock[2]=2;
                store.Save(path,island);
                Check(!File.ReadAllText(path).Contains("\"plots\""), "Decor in player data");
                var restored = FacilityStore.ReadIsland(path);
                FacilityStore.Load(path,restored);
                Check(restored.season.route[0].seconds==15 && restored.season.catchByKind[1]==2 &&
                    restored.season.schoolStock[2]==2 && restored.season.sales==island.season.sales,"Season reload");
                Check(restored.plots.Count == 1 && restored.Find(Kind.Flower).harvested &&
                    restored.money == island.money && restored.Follower == null, "Resort reload");
                return "Blueprint sharing, separate escorts, invitation rewards, guest inbox navigation, tracking, season panels, upgrades, sales, photo income, habitats, guest invitations, plant cycle, coral discovery and split saves OK";
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                if (Directory.Exists(folder)) Directory.Delete(folder,true);
            }
        }
    }
}
#endif
