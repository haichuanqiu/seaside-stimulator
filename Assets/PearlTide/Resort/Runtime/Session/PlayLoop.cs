using UnityEngine;
using Cursor=UnityEngine.Cursor;
using UnityEngine.UIElements;
using System.IO;
using System;

namespace PearlResort
{
    public partial class IslandPlay
    {
        enum Gain { Shell, Fish, Seed, Coconut, Money, Echo, Conch, Universal, Coral }

        [SerializeField,Range(0,1)] float echoChance=.25f;
        internal void RollEcho()
        {
            if(echoChance<=0||UnityEngine.Random.value>echoChance)return;
            data.echoes++;
            ShowGain(Gain.Echo,1,Item.Empty);
        }

        void Receive(Gain kind,int count=1,Item coral=Item.Empty)
        {
            if(count<=0)return;
            var incoming=kind switch
            {
                Gain.Shell=>Item.Shell, Gain.Fish=>Item.Fish,
                Gain.Seed=>Item.Seed, Gain.Coconut=>Item.Coconut,
                Gain.Coral=>coral, _=>Item.Empty
            };
            var previous=held;
            Belt.Receive(incoming);
            if(previous!=held)RefreshHand();
            ShowGain(kind,count,coral);
        }

        Island data;
        FacilityGhosts ghosts;
        float fishing,noticeUntil;
        IslandSimulation simulation;
        bool initialized;
        bool PlacingUnderwater => !building && submerged && new PlacementChoice(held).Marine;
        bool PauseSimulation => building || modal;
        Vector3 destination;
        Plot nearby;
        bool modal;
        [HideInInspector] public bool testSession;
        [System.NonSerialized] public string trialSlot;
        string Slot=>trialSlot??savePath;
        void Start()
        {
            route=null;
            cards=new Button[8];
            palms=new();
            paints=new();
            spawn=landing;
            pointerMode=modal=building=erase=relocating=false;
            guestNotice=null;
            fishing=noticeUntil=0;
            zoom=3.2f;yaw=126;tilt=10;
            if(!testSession)FacilityStore.Recover(Slot);
            data=!testSession&&File.Exists(Slot)?FacilityStore.ReadIsland(Slot):new Island();
            words=JsonUtility.FromJson<Words>(copy.text);
            words.desk.islandName=shoreName;
            if(string.IsNullOrEmpty(data.islandId))data.islandId=Guid.NewGuid().ToString("N");
            var catalog=Resources.Load<FacilityCatalog>("PearlFacilities/Catalog");
            designs=catalog.Extend(designs);
            // Preserve existing Tidelight-only saves without creating replacement buildings.
            void Legacy(Kind kind,string name)
            {
                if(data.Find(kind)!=null)designs[(int)kind].model=Resources.Load<GameObject>("PearlResort/"+name);
            }
            Legacy(Kind.Home,"IslandHome");Legacy(Kind.Room,"GuestVilla");
            Legacy(Kind.Pier,"PassengerPier");Legacy(Kind.Lobby,"WelcomePavilion");
            designs[(int)Kind.Lobby].label="接待中心";
            designs[(int)Kind.Room].label="水上别墅";
            designs[(int)Kind.Pier].label="接驳码头";
            designs[(int)Kind.Lobby].width=5;
            designs[(int)Kind.Lobby].depth=6;
            designs[(int)Kind.Home].depth=designs[(int)Kind.Room].depth=3;
            placement=new Placement(data,designs,Ground,palms,words.noSeeds,words.noCash,words.reef.blocked){labels=words.desk};
            data.facilities=new Facilities(data,catalog,FacilityStore.Load(testSession||!File.Exists(Slot)?null:Slot,data),point=>WalkingSurface(point).y,services);
            data.facilities.paths.Blocked+=b=>Toast(b.name+"   ·   "+desk.Destination(b,data.facilities.paths.Failure(b))+"   ·   "+words.desk.blockedRoute);
            // The arrival island owns its lighting rig.
            simulation = new IslandSimulation(data, () => UnityEngine.Random.Range(0,3));
            simulation.DayChanged += DayChanged;
            simulation.Dawn += Sunrise;
            GetComponent<IslandClock>().Initialize(this,simulation);
            GetComponent<LagoonRenderer>().Initialize(data);
            actor=Instantiate(player,transform).transform;
            view=new ResortView(eye,actor);
            playerRig=actor.GetComponentInChildren<Animator>();
            swimAnimator=GetComponent<SwimAnimator>();
            swimAnimator.Initialize(this, actor, playerRig);
            actor.gameObject.SetActive(true);
            bodyTransition=new BodyTransition(playerRig);
            if(playerRig)playerRig.applyRootMotion=false;
            foreach(var t in land.GetComponentsInChildren<Transform>())
                if(t.name=="crescent-palm"||t.name.StartsWith("CoconutPalm")||t.name.StartsWith("palm-"))palms.Add(t.position);
            GetComponent<GuestController>().Initialize(this,data,Surface,Boat,GuestChanged);
            floatBob=Shape(null,Vector3.zero,Vector3.one*.35f,"FF602E",PrimitiveType.Sphere);
            floatBob.transform.SetParent(transform);floatBob.SetActive(false);
            foreach(var p in data.plots)if(!p.service)p.model=Make(p);
            ghosts=new FacilityGhosts(data.facilities);
            RefreshRocks();PlantCover();
            if(!testSession&&File.Exists(Slot))destination=Surface(data.playerPosition);
            else {destination=Surface(spawn);Scatter();}
            actor.position=destination;
            actor.rotation=Quaternion.Euler(0,yaw,0);
            // The pickup sphere is a trigger. Give the upright avatar its own solid body.
            walker=actor.GetComponent<CharacterController>();
            if(!walker)walker=actor.gameObject.AddComponent<CharacterController>();
            walker.height=1.76f;walker.radius=.28f;walker.center=Vector3.up*.88f;
            walker.skinWidth=.028f;walker.stepOffset=.26f;walker.minMoveDistance=0;
            walker.slopeLimit=48;
            data.reef??=new ReefGarden();
            Garden.stored??=new();
            OceanJournal.Connect(data,testSession||trialSlot!=null?null:Slot,
                ()=>ShowGain(Gain.Universal,1,Item.Empty));
            ConnectUI();SetupInteractions();
            brush=GetComponent<BrushAction>();
            brush.Initialize(this,Garden,ui);
            SetupReefs();
            initialized=true;
            Save();
            CameraPose(true);
            FindNearby();
            Refresh();
            if(!testSession && !data.familyRead && data.opening.Status==OpeningQuest.Stage.Offered &&
                StartingBeach)FamilyCall();
        }
        internal void Save()
        {
            if(!initialized||data==null||!actor)return;
            if(data.hotbar!=null&&data.reef!=null)
            {
                var before=held;
                Belt.Sync(Quantity);
                if(before!=held&&isActiveAndEnabled)RefreshHand();
            }
            if(testSession)return;
            data.playerPosition=UsingFacility?seatEntry:diving?lastShore:actor.position;
            Directory.CreateDirectory(Path.GetDirectoryName(Slot));
            data.facilities.store.Save(Slot,data);
        }
        void OnApplicationQuit()=>Save();
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnEnable()
        {
            if(!initialized)return;
            SyncPointer();
        }
        void OnDisable()
        {
            if(UsingFacility)StandUp();
            bodyTransition?.Clear();
            shoreContact.Release();
            if(brush)brush.EndScrub();
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            if(actor && Application.isPlaying) Save();
        }
        void OnDestroy()
        {
            ghosts?.Dispose();
            if(diving)RestoreSea();
            if(paints!=null)foreach(var mat in paints.Values)Destroy(mat);
            if(cover)Destroy(cover);
            initialized=false;
        }
        void DayChanged(bool sleep, int tide)
        {
            foreach(var p in data.plots)
                if(p.Plant){Destroy(p.model);p.model=Make(p);}
            Scatter();PlantCover();
            if(sleep)
            {
                fishing=0;floatBob.transform.SetParent(transform);floatBob.SetActive(false);
                var home=data.Find(Kind.Home);
                if(home!=null && !home.service){
                    yaw=home.yaw+90;
                    jumpHeight=verticalSpeed=0;
                    actor.position=destination=Surface(home.position+Quaternion.Euler(0,home.yaw,0)*Vector3.right*.72f);
                    CameraPose(true);
                }
            }
            Save();

            Toast(tide>0?string.Format(words.desk.wash,tide):"第 "+data.day+" 天    ·    "+Weather);
        }
        ResortView view;
        float interiorWeight,jumpHeight,verticalSpeed;
        CharacterController walker;
        internal void ChangeView()=>view.Toggle();
        void CameraPose(bool snap=false)
        {
            bool cutaway=building&&view.OrbitPitch>=45;
            if(cutaway!=roofHidden)InteriorView(cutaway);
            Cabin interior=null;
            foreach(var plot in data.plots)
                if(plot.cabin!=null && plot.cabin.Present(actor.position,building,yaw,view.FirstPerson,cutaway))interior=plot.cabin;
            if(building)
            {
                view.Visibility(false,heldObject);
                view.Orbit(focus,Ground,choice.Marine,snap);
                return;
            }
            float blend=1-Mathf.Exp(-10*Time.deltaTime);
            float weight=interior!=null&&!view.FirstPerson?1:0;
            interiorWeight=snap?weight:Mathf.Lerp(interiorWeight,weight,blend);
            var rot=Quaternion.Euler(Mathf.Lerp(tilt,49,interiorWeight),yaw,0);
            var anchor=actor.position+Vector3.up*(view.FirstPerson?1.56f:1.32f);
            if(activeSeat || activeSlide)anchor=SeatCameraAnchor();
            var point=view.Follow(ref anchor,ref rot,Mathf.Lerp(zoom,4.1f,interiorWeight),interiorWeight,snap,beach,data.plots,interior);
            view.Visibility(view.FirstPerson||(point-anchor).sqrMagnitude<.29f,UsingFacility?null:heldObject);
            view.Pose(point,rot,view.FirstPerson?72:Mathf.Lerp(64,56,interiorWeight),snap,true);
        }
        bool pointerMode;
        bool Looking => !building && !modal && !pointerMode;
        internal void SyncPointer()
        {
            bool capture=Looking && !PearlTide.Presentation.IslandPointer.Mobile;
            var mode=capture?CursorLockMode.Locked:CursorLockMode.None;
            if(Cursor.lockState!=mode)Cursor.lockState=mode;
            Cursor.visible=!capture;
        }
        internal void ShoreControls(in PlayerInputFrame input, float dt)
        {
            if(Looking&&Application.isFocused)
            {
                yaw+=input.Look.x*ResortView.Sensitivity;
                tilt=Mathf.Clamp(tilt-input.Look.y*ResortView.Sensitivity,view.FirstPerson?-85:-48,82);
            }
            var motion=Quaternion.Euler(0,yaw,0)*input.Movement;
            if(input.HasPointer)
            {
                var screen=input.Pointer;
                var pointer=RuntimePanelUtils.ScreenToPanel(ui.panel,new Vector2(screen.x,Screen.height-screen.y));
                var pick=ui.panel.Pick(pointer);
                bool over=pick!=null && pick!=ui && pick!=ui.parent && pick!=ui.panel.visualTree;
                bool aim=!over&&beach.Raycast(eye.ScreenPointToRay(screen),out _,200);
                if(building)
                {
                    if(view.Navigate(input,ref focus,placement.Moving?.position,over,dt))
                    {
                        CancelTool();
                        return;
                    }
                    if(input.Delete&&placement.Moving is Plot selectedPlot)
                    {
                        CancelMove();
                        Dismantle(selectedPlot,true);
                        return;
                    }
                    if(input.Guide)ToggleSnap();
                    if(HasBuildChoice)
                    {
                        if(placement.SnapEnabled&&input.Rotate)RotateBuild();
                        if(!placement.SnapEnabled&&placement.Moving!=null&&!dragging&&input.Rotate)RotateBuild();
                        if(!placement.SnapEnabled&&(placement.Moving==null||dragging)&&input.RotateHeld)turn=Mathf.Repeat(turn+dt*(input.Sprint?18:80),360);
                    }
                    focus.y=Mathf.Clamp(focus.y,choice.Marine?-15:0,24);
                    if(choice.Marine&&!over&&placement.Trace(eye.ScreenPointToRay(screen),200,beach,out var point,out var support))
                        Edit(point,input.Primary,support);
                    else if(!choice.Marine&&aim&&beach.Raycast(eye.ScreenPointToRay(screen),out var h,200))
                        EditLand(eye.ScreenPointToRay(screen),h.point,input);
                    else if(dragging&&!input.HeldPrimary)CancelMove();
                    else if(placement.Moving==null)HidePlacement();
                }
                else
                {
                    if(!view.FirstPerson&&(Looking?input.ControlHeld:!over&&(!ChoosingInteraction||input.ControlHeld)))
                        zoom=Mathf.Clamp(zoom*Mathf.Exp(-input.Scroll/120*.12f),1.65f,16);
                    if(Looking && input.Primary&&!HandPlanting)Interact();
                    else if(!Looking&&aim&&input.Primary&&!HandPlanting&&beach.Raycast(eye.ScreenPointToRay(screen),out var hit,200))
                        {route?.Clear();destination=hit.point;}
                }
            }
            if(building){CameraPose();return;}
            Walk(input.Sprint,input.Jump,motion,dt);
            var paths=data.facilities.paths;
            if(paths.recording!=null)
            {
                int result=paths.Sample(actor.position);
                if(result!=0)
                {
                    Toast(result>0?words.desk.recorded:words.desk.failedRoute);
                    if(result>0)Save();
                }
                if(diving)paths.Cancel();
            }
            if(diving)return;
            CameraPose();
            TickFishing(dt);
            FindNearby();
            if(!Leading && HandPlanting && input.Primary && Looking){PlantFromHand();return;}
        }

        void Walk(bool sprint,bool jump, Vector3 motion, float dt)
        {
            if(motion!=Vector3.zero){route?.Clear();destination=actor.position+motion;}
            else if(route!=null&&route.Count>0&&Distance(actor.position,destination)<.09f)destination=route.Pop();
            var before=actor.position;
            var dir=destination-before;
            dir.y=0;
            var step=Vector3.zero;
            if(dir.magnitude>.08f)
            {
                var pos=before+Vector3.ClampMagnitude(dir,Mathf.Min(dt*(sprint?5.5f:3.2f),.24f));
                foreach(var plot in data.plots)
                    if(plot.cabin!=null)pos=plot.cabin.Slide(before,pos);
                if(Ground(pos)>-99 && !Blocked(pos))
                {
                    step=pos-before;
                    step.y=0;
                    actor.rotation=Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(dir),dt*900);
                }
                else destination=actor.position;
            }
            var ground=Ground(before+step);
            float legacy=ground;
            foreach(var plot in data.plots)
                if(plot.Structure && !plot.service && Contains(plot,before+step))
                    legacy=Mathf.Max(legacy,plot.position.y+.14f);
            bool supported=PearlTide.Presentation.WalkGroundMovement.MoveStep(walker,step,
                jump&&interiorWeight<.1f,6.3f,22f,dt,ref verticalSpeed,
                legacy>ground?legacy:float.NegativeInfinity);
            if(supported)jumpHeight=0;
            else jumpHeight=Mathf.Max(.001f,jumpHeight+actor.position.y-before.y);
            if(actor.position.y<=-SwimEntry && Ground(actor.position)<=-SwimEntry)
            {
                var entry=actor.position;
                EnterWater(entry);SwimView();return;
            }
            if(motion!=Vector3.zero)destination=actor.position;
            else if(step.sqrMagnitude>.00001f && Distance(actor.position,before)<.0002f)
            {route?.Clear();destination=actor.position;}
            if(jumpHeight>0)
            {
                    string clip=verticalSpeed>0?"jumpClip":"fallClip";
                    var state=playerRig.IsInTransition(0)?playerRig.GetNextAnimatorStateInfo(0):playerRig.GetCurrentAnimatorStateInfo(0);
                    playerRig.speed=1;
                    if(!state.IsName(clip))playerRig.CrossFadeInFixedTime(clip,.1f);
                    return;
            }
            Animate(playerRig,Distance(actor.position,before)/Mathf.Max(.001f,dt));
        }

        void TickFishing(float dt)
        {
            if(fishing>0)
            {
                fishing-=dt;
                if(Distance(actor.position,floatBob.transform.position)>11)
                {fishing=0;Toast("已收竿");}
                else if(fishing<=0)
                {

                    data.Gather(false);
                    Receive(Gain.Fish);
                    RollEcho();
                    Save();
                }
                if(fishing<=0)floatBob.transform.SetParent(transform);floatBob.SetActive(false);
            }
        }
        bool Blocked(Vector3 at)
        {
            foreach(var p in data.plots)
            {
                if(p.cabin!=null && p.cabin.Blocks(at))return true;
            }
            return false;
        }
        void Fish()
        {
            if(fishing>0)return;
            for(int reach=6;reach<=10;reach+=2)
            for(int i=0;i<24;i++)
            {
                var point=actor.position+Quaternion.Euler(0,yaw+15*i,0)*Vector3.forward*reach;
                if(Ground(point)>-.13f)continue;
                point.y=.17f;
                route?.Clear();destination=actor.position;
                actor.LookAt(new Vector3(point.x,actor.position.y,point.z));
                floatBob.transform.position=point;
                floatBob.SetActive(true);
                fishing=3;
                Toast("等鱼上钩…");
                return;
            }
            Toast("再靠近海边一点");
        }
        internal void FindNearby()
        {
            nearby=null;
            float nearest=float.MaxValue;
            foreach(var p in data.plots)
            {
                if(!p.Plant&&p.kind!=Kind.Lobby&&!data.facilities.IsFurniture(p))continue;
                if(data.facilities.rules.Get(p.kind)?.Has("Decoration")==true)continue;
                var d=Distance(actor.position,p.position);
                if(d>=Reach(p))continue;
                if(p.Plant && (p.Mature||held!=Item.Can||p.Watered(data.weather==2)))continue;
                if(held==Item.Can&&(!p.Plant||p.Mature))continue;
                if(d>nearest)continue;
                nearest=d;nearby=p;
            }
        }

        void Interact()
        {
            if(Leading||building||modal)return;
            if(HandPlanting){PlantFromHand();return;}
            if(held==Item.Rod){Fish();return;}
            if(nearby!=null)UsePlot(nearby);
        }

        void UsePlot(Plot p)
        {
            nearby=null;
            if(data.facilities.IsFurniture(p))
            {
                if(data.facilities.Interaction(p)==Kind.Dinner)Toast("请先和客人交谈，带他来用餐");
                else if(data.facilities.Interaction(p)==Kind.Lobby)Panel(2);
                else if(p.kind==Kind.Candle)
                {
                    p.wet=!p.wet;p.model.transform.GetChild(0).GetChild(2).gameObject.SetActive(!p.wet);Save();
                }
                else Toast(designs[(int)p.kind].label);
                return;
            }
            if(p.kind==Kind.Shell)
            {
                PlayGather(p,"pickup");
                if(!data.plots.Remove(p))return;
                Destroy(p.model);
                if(p.conch>0)
                {
                    data.conches+=p.conch;
                    ShowGain(Gain.Conch,p.conch,Item.Empty);
                    Save();return;
                }
                bool souvenir=data.shellErrand && !data.opening.Completed;
                data.Gather(true);
                bool seed=UnityEngine.Random.value<.3f;
                if(seed)data.seeds++;
                Receive(Gain.Shell);
                if(seed)Receive(Gain.Seed);
                if(souvenir)
                {
                    data.shellErrand=false;
                    data.familyAlbum=StartingBeach;
                    data.echoes++;
                    ShowGain(Gain.Echo,1,Item.Empty);
                    Toast("妈收到了照片，问你码头打算建在哪儿。");
                }
                else RollEcho();

            }
            if(p.Plant)
            {
                if(p.Mature&&!p.harvested){PlayGather(p,"pickup");p.harvested=true;RollEcho();if(p.kind==Kind.Palm){data.coconuts++;Receive(Gain.Coconut);}else{data.seeds++;Receive(Gain.Seed);}}
                else if(!p.Mature&&!p.Watered(data.weather==2))
                {
                    if(held!=Item.Can)return;
                    PlayGather(p,"water");
                    p.wet=true;RollEcho();Destroy(p.model);p.model=Make(p);
                    Toast("浇好了    ·    今晚加速生长");
                }
            }
            if(p.kind==Kind.Lobby)Panel(1);
            Save();
        }
        void Accept(string name)
        {
            int room=data.FreeRoom();
            if(!data.CanReceiveGuests||room<0||data.bookings.Exists(b=>b.name==name))return;
            var pier=data.Find(Kind.Pier);
            Vector3 seaDir=Vector3.zero;float lowest=0;
            for(int i=0;i<16;i++)
            {
                var dir=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward;
                float h=Ground(pier.position+dir*18);
                if(h<lowest){seaDir=dir;lowest=h;}
            }
            var booking=new Booking{id=Facilities.Id(),roomId=data.facilities.RoomAt(room).id,name=name,room=room,phase=Stay.Sailing,
                position=pier.position+seaDir*(25+room*5)};
            booking.position.y=.4f;booking.seaStart=booking.position;
            booking.arrival=data.day+1;booking.departure=booking.arrival+2;
            data.bookings.Add(booking);
            data.nextGuest++;RollEcho();
            GetComponent<GuestController>().Spawn(booking);
            Save();Close();Toast("预约已确认    ·    明天 14:00 乘船抵达");
        }
        internal bool CancelGuide()
        {
            if(data.facilities.paths.recording==null)return false;
            data.facilities.paths.Cancel();route?.Clear();destination=actor.position;
            return true;
        }
        string guestNotice;
        internal void GuestServiceNotice(Booking b)
        {
            string message=b.name+"   ·   "+(b.phase==Stay.Empty?words.desk.departed:words.desk.helpDesk);
            if(building)guestNotice=message;
            else Toast(message);
        }
        void GuestChanged(Stay phase)
        {
            if(phase==Stay.InRoom)
            {
                if(data.familyRead && !data.firstCheckIn)
                    Toast("爸：第一位客人真住下了？行，明天不用回公司报到了。");
                else Toast("入住成功    ·    任务里有新心愿");
                data.firstCheckIn=true;
            }
            if(phase==Stay.Leaving)Receive(Gain.Money,900);
            if(phase==Stay.Finished)
            {

                RollEcho();
                Toast(words.desk.dinnerDone);
            }
            Save();
        }

    }
}
